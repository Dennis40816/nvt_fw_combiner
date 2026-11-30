// Copyright (c) 2026. All rights reserved.

using System.Collections;
using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

internal sealed record IcContractProjectionComparisonResult(
    ImmutableArray<PlanDifference> Differences, ImmutableArray<IcFileError> Blockers)
{
    internal IcNamingConsumerCase? NamingConsumer { get; init; }
    internal ImmutableArray<string> UsedAliases { get; init; } = [];
}

// Compares complete public values, including concrete discriminators and every
// sequence element. Collection implementation types do not change a contract.
internal static class IcContractStructuralComparer
{
    // Preserve the same concrete discriminators, dictionary order and public leaves
    // used by FirstDifference. No firmware fact is derived by this storage codec.
    internal static JsonElement Freeze(object? value)
    {
        return JsonSerializer.SerializeToElement(FreezeValue(value));
    }

    private static object? FreezeValue(object? value)
    {
        if (value is null || value is string || value.GetType().IsPrimitive || value is decimal)
        {
            return value;
        }
        if (value.GetType().IsEnum)
        {
            return value.ToString();
        }
        if (value is JsonElement element)
        {
            return element;
        }
        if (value is ReadOnlyMemory<byte> memory)
        {
            return Convert.ToHexString(memory.Span);
        }
        if (value is IDictionary dictionary)
        {
            SortedDictionary<string, object?> entries = new(StringComparer.Ordinal);
            foreach (DictionaryEntry entry in dictionary)
            {
                entries.Add(Convert.ToString(entry.Key, CultureInfo.InvariantCulture) ??
                    throw new InvalidDataException("Null oracle dictionary key."), FreezeValue(entry.Value));
            }
            return entries;
        }
        if (value is IEnumerable sequence)
        {
            return sequence.Cast<object?>().Select(FreezeValue).ToArray();
        }
        SortedDictionary<string, object?> properties = new(StringComparer.Ordinal);
        if (!value.GetType().Name.Contains("AnonymousType", StringComparison.Ordinal))
        {
            properties.Add("$type", value.GetType().FullName);
        }
        foreach (PropertyInfo property in value.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(static property => property.GetMethod is { } getter && (getter.IsPublic || getter.IsAssembly) &&
                property.GetIndexParameters().Length == 0))
        {
            properties.Add(property.Name, FreezeValue(property.GetValue(value)));
        }
        return properties;
    }

    internal static PlanDifference? FirstDifference(object? expected, object? actual, string path)
    {
        if (expected is null || actual is null)
        {
            return expected is null && actual is null ? null : Difference(path, expected, actual);
        }
        Type expectedType = expected.GetType();
        if (expected is string || expectedType.IsPrimitive || expectedType.IsEnum ||
            expected is decimal or DateTime or DateTimeOffset or TimeSpan or Guid)
        {
            return expectedType == actual.GetType() && expected.Equals(actual) ? null : Difference(path, expected, actual);
        }
        if (expected is IDictionary expectedDictionary && actual is IDictionary actualDictionary)
        {
            return CompareDictionaries(expectedDictionary, actualDictionary, path);
        }
        if (expected is IEnumerable expectedSequence && actual is IEnumerable actualSequence)
        {
            object?[] expectedItems = [.. expectedSequence.Cast<object?>()];
            object?[] actualItems = [.. actualSequence.Cast<object?>()];
            if (expectedItems.Length != actualItems.Length)
            {
                return Difference(path + ".Count", expectedItems.Length, actualItems.Length);
            }
            for (int index = 0; index < expectedItems.Length; index++)
            {
                PlanDifference? difference = FirstDifference(expectedItems[index], actualItems[index],
                    path + "[" + index.ToString(CultureInfo.InvariantCulture) + "]");
                if (difference is not null)
                {
                    return difference;
                }
            }
            return null;
        }
        if (expectedType != actual.GetType())
        {
            return Difference(path + ".$type", expectedType.Name, actual.GetType().Name);
        }
        foreach (PropertyInfo property in expectedType.GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(static property => property.GetIndexParameters().Length == 0 && property.CanRead)
            .OrderBy(static property => property.Name, StringComparer.Ordinal))
        {
            PlanDifference? difference = FirstDifference(Read(property, expected), Read(property, actual), path + "." + property.Name);
            if (difference is not null)
            {
                return difference;
            }
        }
        return null;
    }

    // A property that refuses its value must refuse on both sides for the same reason.
    private static object? Read(PropertyInfo property, object owner)
    {
        try
        {
            return property.GetValue(owner);
        }
        catch (TargetInvocationException error) when (error.InnerException is InvalidOperationException refusal)
        {
            return new RefusedValue(refusal.Message);
        }
    }

    private sealed record RefusedValue(string Message);

    private static PlanDifference? CompareDictionaries(IDictionary expected, IDictionary actual, string path)
    {
        object[] expectedKeys = [.. expected.Keys.Cast<object>()
            .OrderBy(static key => Convert.ToString(key, CultureInfo.InvariantCulture), StringComparer.Ordinal)];
        object[] actualKeys = [.. actual.Keys.Cast<object>()
            .OrderBy(static key => Convert.ToString(key, CultureInfo.InvariantCulture), StringComparer.Ordinal)];
        PlanDifference? keyDifference = FirstDifference(expectedKeys, actualKeys, path + ".Keys");
        if (keyDifference is not null)
        {
            return keyDifference;
        }
        foreach (object key in expectedKeys)
        {
            PlanDifference? difference = FirstDifference(expected[key], actual[key],
                path + "[" + Convert.ToString(key, CultureInfo.InvariantCulture) + "]");
            if (difference is not null)
            {
                return difference;
            }
        }
        return null;
    }

    private static PlanDifference Difference(string path, object? expected, object? actual)
    {
        return new PlanDifference(path, Convert.ToString(expected, CultureInfo.InvariantCulture),
            Convert.ToString(actual, CultureInfo.InvariantCulture));
    }
}

/// <summary>Compares all public contract values without feeding product contracts to the projector.</summary>
public sealed partial class IcV2RouteCaptureTests
{
    private static IcContractProjectionComparisonResult CompareContractProjection(
        CompiledComposition existing, IcRuleSelection selection, IcCompiledRulePlan compiled,
        ImmutableArray<IcResolvedInput> inputs)
    {
        // The product result is exclusively the expected side of comparison.
        IcProjectionIdentityMap identities = new(selection.Ic.IdentityAliases);
        IcContractProjection projection = identities.Translate(IcContractProjector.Project(selection, compiled, inputs));
        List<PlanDifference> differences = [];
        CompareProjected("InputContract", existing.V2Details.InputContract, projection.InputContract, differences);
        CompareProjected("RegionAccessContract", existing.V2Details.RegionAccessContract, projection.RegionAccessContract, differences);
        CompareNamingProjection(existing.V2Details.OutputNamingRequirement, selection, projection.OutputNamingRequirement, differences, identities);
        CompareProjected("Context", existing.V2Details.Provenance.Context.ContractFacts, projection.Context, differences);
        FirmwareMapGeometry? expectedMemory =
            (existing.V2Details.Provenance.Context as MapBoundV2CompilationContext)?.ResolvedMap.ImageMap.Geometry;
        CompareProjected("MemoryGeometry", expectedMemory, projection.MemoryGeometry, differences);
        return new IcContractProjectionComparisonResult([.. differences], projection.MissingFacts)
        {
            NamingConsumer = new IcNamingConsumerCase(existing, selection, compiled),
            UsedAliases = identities.Used,
        };
    }

    private static void CompareProjected<T>(string path, T expected, IcFileResult<T> projected, List<PlanDifference> differences)
    {
        if (projected is IcFileResult<T>.Success success &&
            IcContractStructuralComparer.FirstDifference(expected, success.Value, path) is { } difference)
        {
            differences.Add(difference);
        }
    }
}
