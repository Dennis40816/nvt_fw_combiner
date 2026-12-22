// Copyright (c) 2026. All rights reserved.

using System.Collections;
using System.Globalization;
using System.Reflection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

// Compares complete public values, including concrete types and every sequence
// element in order. Collection implementation types do not change a contract.
internal static partial class IcContractStructuralComparer
{
    internal static List<PlanDifference> AllDifferences(object? expected, object? actual, string path)
    {
        List<PlanDifference> differences = [];
        CollectDifferences(expected, actual, path, differences);
        return differences;
    }

    private static void CollectDifferences(object? expected, object? actual, string path, List<PlanDifference> differences)
    {
        if (expected is null || actual is null)
        {
            if (expected is not null || actual is not null)
            {
                differences.Add(Difference(path, expected, actual));
            }
            return;
        }
        Type type = expected.GetType();
        if (expected is FirmwareMetadataBytes expectedBytes)
        {
            if (actual is not FirmwareMetadataBytes actualBytes || !expectedBytes.Equals(actualBytes))
            {
                differences.Add(Difference(path, expected, actual));
            }
            return;
        }
        if (expected is string || type.IsPrimitive || type.IsEnum || expected is decimal or DateTime or DateTimeOffset or TimeSpan or Guid)
        {
            if (type != actual.GetType() || !expected.Equals(actual))
            {
                differences.Add(Difference(path, expected, actual));
            }
            return;
        }
        if (expected is IDictionary leftDictionary && actual is IDictionary rightDictionary)
        {
            foreach (object key in leftDictionary.Keys)
            {
                if (rightDictionary.Contains(key))
                {
                    CollectDifferences(leftDictionary[key], rightDictionary[key], path + "[" + key + "]", differences);
                }
                else
                {
                    differences.Add(Difference(path + "[" + key + "]", "present", "missing"));
                }
            }
            foreach (object key in rightDictionary.Keys)
            {
                if (!leftDictionary.Contains(key))
                {
                    differences.Add(Difference(path + "[" + key + "]", "missing", "present"));
                }
            }
            return;
        }
        if (expected is IEnumerable leftSequence && actual is IEnumerable rightSequence)
        {
            object?[] left = [.. leftSequence.Cast<object?>()];
            object?[] right = [.. rightSequence.Cast<object?>()];
            if (left.Length != right.Length)
            {
                differences.Add(Difference(path + ".Count", left.Length, right.Length));
            }
            for (int index = 0; index < Math.Min(left.Length, right.Length); index++)
            {
                CollectDifferences(left[index], right[index], FormattableString.Invariant($"{path}[{index}]"), differences);
            }
            return;
        }
        if (type != actual.GetType())
        {
            differences.Add(Difference(path + ".$type", type.Name, actual.GetType().Name));
            return;
        }
        foreach (PropertyInfo property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(static property => property.GetIndexParameters().Length == 0 && property.CanRead)
            .OrderBy(static property => property.Name, StringComparer.Ordinal))
        {
            CollectDifferences(Read(property, expected), Read(property, actual), path + "." + property.Name, differences);
        }
    }

    // A property that refuses its value must refuse on both sides for the same reason.
    private static object? Read(PropertyInfo property, object owner)
    {
        // Reflection cannot box a span. Read it through its memory owner and keep every byte.
        if (property.Name == nameof(ReadOnlyMemory<>.Span) &&
            property.PropertyType == typeof(ReadOnlySpan<byte>) && owner is ReadOnlyMemory<byte> memory)
        {
            return memory.Span.ToArray();
        }
        try
        {
            return property.GetValue(owner);
        }
        catch (TargetInvocationException error) when (error.InnerException is InvalidOperationException refusal)
        {
            return new RefusedValue(refusal.Message);
        }
        catch (TargetInvocationException error) when (error.InnerException is CompilationContextRefusalException refusal)
        {
            return new RefusedValue(refusal.Message, refusal.Code, refusal.ParamName);
        }
    }

    private sealed record RefusedValue(string Message, string? Code = null, string? ParameterName = null);

    private static PlanDifference Difference(string path, object? expected, object? actual)
    {
        return new PlanDifference(path, Convert.ToString(expected, CultureInfo.InvariantCulture),
            Convert.ToString(actual, CultureInfo.InvariantCulture));
    }
}
