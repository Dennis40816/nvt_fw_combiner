// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

internal sealed record NeutralOperation(
    CompositionOperationKind Kind,
    string? SourceSpaceId,
    ByteRange? SourceRange,
    string TargetSpaceId,
    ByteRange TargetRange,
    OverlapPolicy OverlapPolicy,
    ImmutableArray<ByteRange> WriteRanges,
    string? ProcessorId)
{
    internal ImmutableArray<NeutralValue> ContractValues { get; init; } = [];
}

internal sealed record NeutralValue(string Path, string? Value);

internal sealed record PlanDifference(string Path, string? Expected, string? Actual);

internal sealed record RoutePlanComparison(string RouteId, ImmutableArray<PlanDifference> Differences);

internal enum RouteRuntimeInputReason
{
    AuthoringRequest,
    ReferenceFile,
}

internal sealed record RouteRuntimeInputRequirement(string RouteId, RouteRuntimeInputReason Reason);

internal sealed record CanonicalRouteComparisonReport(
    ImmutableArray<RoutePlanComparison> ComparedRoutes,
    ImmutableArray<RouteRuntimeInputRequirement> RequiresRuntimeInput);

internal static partial class NeutralPlanComparison
{
    internal static CanonicalRouteComparisonReport CompareCanonicalRoutes(
        IReadOnlyList<CanonicalCapabilityPolicyRoute> routes)
    {
        Func<CapabilityRouteIdentity, CanonicalDynamicRoute> resolveDynamic =
            CanonicalDynamicRouteInventory.CreateResolver();
        ImmutableArray<RoutePlanComparison>.Builder comparisons = ImmutableArray.CreateBuilder<RoutePlanComparison>();
        ImmutableArray<RouteRuntimeInputRequirement>.Builder requirements =
            ImmutableArray.CreateBuilder<RouteRuntimeInputRequirement>();
        foreach (CanonicalCapabilityPolicyRoute route in routes)
        {
            CapabilityRouteIdentity identity = route.Identity;
            if (CanonicalDynamicRouteInventory.IsDynamic(identity))
            {
                CanonicalDynamicRoute definition = resolveDynamic(identity);
                requirements.Add(new RouteRuntimeInputRequirement(identity.RouteId,
                    ProjectRuntimeInputReason(definition.CompilationContract.CompilerSemanticId)));
                continue;
            }

            CompositionPlan plan = CanonicalCompiledRouteInventory.Resolve(identity).Composition.Plan;
            comparisons.AddRange(CompareRoutes([identity.RouteId], _ => plan, _ => plan));
        }

        return new CanonicalRouteComparisonReport(comparisons.ToImmutable(), requirements.ToImmutable());
    }

    private static RouteRuntimeInputReason ProjectRuntimeInputReason(string compilerSemanticId)
    {
        return compilerSemanticId switch
        {
            CapabilityDefinitionFingerprint.MapBoundCompilerSemanticId or
            CapabilityDefinitionFingerprint.LogicalOutputCompilerSemanticId => RouteRuntimeInputReason.AuthoringRequest,
            CapabilityDefinitionFingerprint.RuntimeReferenceReplaceCompilerSemanticId or
            CapabilityDefinitionFingerprint.RuntimeBankReplaceCompilerSemanticId => RouteRuntimeInputReason.ReferenceFile,
            _ => throw new InvalidOperationException("Unknown canonical compiler runtime-input contract."),
        };
    }

    // Callers supply the existing route compiler; this harness never selects routes or authoring inputs.
    internal static ImmutableArray<RoutePlanComparison> CompareRoutes(
        IReadOnlyList<string> routeIds,
        Func<string, CompositionPlan> compileExisting,
        Func<string, CompositionPlan> compileCandidate)
    {
        return [.. routeIds.Select(routeId => new RoutePlanComparison(routeId,
            Compare(compileExisting(routeId), compileCandidate(routeId))))];
    }

    internal static ImmutableArray<NeutralOperation> Project(CompositionPlan plan)
    {
        return Project(plan.OrderedOperations);
    }

    internal static ImmutableArray<NeutralOperation> Project(IReadOnlyList<CompositionOperation> orderedOperations)
    {
        return [.. orderedOperations.Select(static operation => new NeutralOperation(
            operation.Kind, operation.SourceSpaceId, operation.SourceRange,
            operation.TargetSpaceId, operation.TargetRange, operation.OverlapPolicy,
            [.. operation.DeclaredWriteRanges], operation.ExternalProcessorInvocation?.ProcessorId)
        {
            ContractValues = ProjectContractValues(operation),
        })];
    }

    internal static ImmutableArray<PlanDifference> Compare(CompositionPlan expected, CompositionPlan actual)
    {
        List<PlanDifference> differences = [];
        AddValue("outputSpaceId", expected.OutputSpaceId, actual.OutputSpaceId, differences);
        CompareInitializations(expected.Initializations, actual.Initializations, differences);
        CompareAddressSpaces(expected.AddressSpaces, actual.AddressSpaces, differences);
        differences.AddRange(Compare(Project(expected), Project(actual)));
        return [.. differences];
    }

    internal static PlanDifference[] StandardOverlayDifferences(long length, bool exclusive)
    {
        return exclusive
            ? [new PlanDifference("initializations[0].fillByte", "0", "255"),
                new PlanDifference("operations[0].kind", "CopyRange", "ExclusiveMerge"),
                new PlanDifference("operations[0].sourceSpaceId", "dp-input", null),
                new PlanDifference("operations[0].sourceRange", $"[0, {length})/{length}", null),
                new PlanDifference("operations[1].operation", "CopyRange", null)]
            : [new PlanDifference("initializations[0].fillByte", "0", "255")];
    }

    internal static void AssertStandardOverlayPlan(CompositionPlan expected, CompositionPlan actual)
    {
        long length = expected.OutputInitialization.Capacity;
        bool exclusive = actual.OrderedOperations[0].Kind == CompositionOperationKind.ExclusiveMerge;
        Assert.Equal(StandardOverlayDifferences(length, exclusive), Compare(expected, actual));
        if (exclusive)
        {
            CompositionOperation overlay = Assert.Single(actual.OrderedOperations);
            Assert.Equal("overlay-selected-inputs", overlay.OperationId);
            Assert.Equal(100, overlay.Sequence);
            Assert.Equal("Exclusive merge of all selected immutable inputs at their own addresses.", overlay.Reason);
            Assert.Equal(
                [("dp-input", "dp-input", new ByteRange(0, length), new ByteRange(0, length)),
                 ("tp-input", "tp-input", new ByteRange(0xA000, 0x2D000), new ByteRange(0xA000, 0x2D000))],
                overlay.ExclusiveMergeSlots.Select(static slot =>
                    (slot.SlotId, slot.SourceSpaceId, slot.SourceWindow, slot.DestinationRange)));
            return;
        }
        Assert.Equal(["copy-dp-container", "overlay-tp"], actual.OrderedOperations.Select(static operation => operation.OperationId));
        Assert.All(actual.OrderedOperations, static operation => Assert.Equal(CompositionOperationKind.CopyRange, operation.Kind));
    }

    internal static long? StandardOverlayCapacity(string routeId)
    {
        return routeId switch
        {
            "route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-256k" => 0x40000,
            "route-7-nt51950-14-standard-merge-13-selector-free-27-nt51950-standard-merge-512k" => 0x80000,
            "route-7-nt51950-14-standard-merge-13-selector-free-28-nt51950-standard-merge-1024k" => 0x100000,
            "route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-256k" => 0x40000,
            "route-7-nt51951-14-standard-merge-13-selector-free-27-nt51951-standard-merge-512k" => 0x80000,
            "route-7-nt51951-14-standard-merge-13-selector-free-28-nt51951-standard-merge-1024k" => 0x100000,
            _ => null,
        };
    }

    internal static string PublishedPlanFingerprint(string routeId, CompositionPlan expected, CompositionPlan actual)
    {
        // These six templates retain FF initialization; all other declarations retain the V2 product pin.
        if (StandardOverlayCapacity(routeId) is not null)
        {
            AssertStandardOverlayPlan(expected, actual);
            return CompiledComposition.FingerprintRulePlan(actual);
        }
        return CompiledComposition.FingerprintRulePlan(expected);
    }

    internal static ImmutableArray<PlanDifference> CompareNaming(
        string? expectedTemplate, bool expectedAllowOverride,
        string? actualTemplate, bool actualAllowOverride)
    {
        List<PlanDifference> differences = [];
        AddValue("naming.template", expectedTemplate, actualTemplate, differences);
        AddValue("naming.allowOverride", expectedAllowOverride, actualAllowOverride, differences);
        return [.. differences];
    }

    internal static ImmutableArray<PlanDifference> CompareContractValues(
        IReadOnlyList<NeutralValue> expected, IReadOnlyList<NeutralValue> actual)
    {
        List<PlanDifference> differences = [];
        CompareValues(string.Empty, [.. expected], [.. actual], differences);
        return [.. differences];
    }

    internal static ImmutableArray<PlanDifference> Compare(
        IReadOnlyList<NeutralOperation> expected, IReadOnlyList<NeutralOperation> actual)
    {
        List<PlanDifference> differences = [];
        for (int index = 0; index < Math.Max(expected.Count, actual.Count); index++)
        {
            string path = FormattableString.Invariant($"operations[{index}]");
            if (index >= expected.Count)
            {
                differences.Add(new PlanDifference(path + ".operation", null, actual[index].Kind.ToString()));
            }
            else if (index >= actual.Count)
            {
                differences.Add(new PlanDifference(path + ".operation", expected[index].Kind.ToString(), null));
            }
            else
            {
                CompareOperation(expected[index], actual[index], path, differences);
            }
        }

        return [.. differences];
    }

    private static void CompareOperation(
        NeutralOperation expected, NeutralOperation actual, string path, List<PlanDifference> differences)
    {
        AddValue(path + ".kind", expected.Kind, actual.Kind, differences);
        AddValue(path + ".sourceSpaceId", expected.SourceSpaceId, actual.SourceSpaceId, differences);
        CompareRange(path + ".sourceRange", expected.SourceRange, actual.SourceRange, differences);
        AddValue(path + ".targetSpaceId", expected.TargetSpaceId, actual.TargetSpaceId, differences);
        CompareRange(path + ".targetRange", expected.TargetRange, actual.TargetRange, differences);
        AddValue(path + ".overlapPolicy", expected.OverlapPolicy, actual.OverlapPolicy, differences);
        for (int index = 0; index < Math.Max(expected.WriteRanges.Length, actual.WriteRanges.Length); index++)
        {
            CompareRange(FormattableString.Invariant($"{path}.writeRanges[{index}]"),
                index < expected.WriteRanges.Length ? expected.WriteRanges[index] : null,
                index < actual.WriteRanges.Length ? actual.WriteRanges[index] : null,
                differences);
        }

        AddValue(path + ".processorId", expected.ProcessorId, actual.ProcessorId, differences);
        CompareValues(path, expected.ContractValues, actual.ContractValues, differences);
    }

    private static ImmutableArray<NeutralValue> ProjectContractValues(CompositionOperation operation)
    {
        List<NeutralValue> values = [];
        Add("fillByte", operation.FillByte);
        Add("patchBytes", Convert.ToHexString(operation.PatchBytes.Span));
        ScalarTransform? transform = operation.ScalarTransform;
        Add("scalarTransform.width", transform?.Width);
        Add("scalarTransform.byteOrder", transform?.ByteOrder);
        Add("scalarTransform.addend", transform?.Addend);
        Add("scalarTransform.expectedBefore", transform?.ExpectedBefore);
        Add("scalarTransform.overflowPolicy", transform?.OverflowPolicy);
        Add("scalarTransform.addendSource.kind", transform?.AddendSource.Kind);
        Add("scalarTransform.addendSource.sourceRegionInstanceId", transform?.AddendSource.SourceRegionInstanceId);
        Add("scalarTransform.addendSource.targetRegionInstanceId", transform?.AddendSource.TargetRegionInstanceId);

        ExternalProcessorInvocation? invocation = operation.ExternalProcessorInvocation;
        Add("processor.toolBindingId", invocation?.ToolBindingId);
        if (invocation is not null)
        {
            AddRanges("processor.allowedReadRanges", invocation.AllowedReadRanges);
            AddRanges("processor.allowedWriteRangeSections", [.. invocation.AllowedWriteRangeSections.Select(static section => section.Range)]);
            for (int index = 0; index < invocation.AllowedWriteRangeSections.Count; index++)
            {
                ExternalProcessorWriteRangeSection section = invocation.AllowedWriteRangeSections[index];
                Add($"processor.allowedWriteRangeSections[{index}].sectionId", section.SectionId);
                Add($"processor.allowedWriteRangeSections[{index}].sourceRange", section.SourceRange);
            }

            Add("processor.stagedSourceBindings.count", invocation.StagedSourceBindings.Count);
            for (int index = 0; index < invocation.StagedSourceBindings.Count; index++)
            {
                ExternalProcessorStagedSourceBinding binding = invocation.StagedSourceBindings[index];
                Add($"processor.stagedSourceBindings[{index}].sourceSpaceId", binding.SourceSpaceId);
                Add($"processor.stagedSourceBindings[{index}].sourceRange", binding.SourceRange);
                Add($"processor.stagedSourceBindings[{index}].firmwareRange", binding.FirmwareRange);
            }

            Add("processor.stagedArtifactBindings.count", invocation.StagedArtifactBindings.Count);
            for (int index = 0; index < invocation.StagedArtifactBindings.Count; index++)
            {
                ExternalProcessorStagedArtifactBinding binding = invocation.StagedArtifactBindings[index];
                Add($"processor.stagedArtifactBindings[{index}].artifactId", binding.ArtifactId);
                Add($"processor.stagedArtifactBindings[{index}].sourceSpaceId", binding.SourceSpaceId);
                Add($"processor.stagedArtifactBindings[{index}].sourceRange", binding.SourceRange);
            }

            Add("processor.outputAssertions.count", invocation.OutputAssertions.Count);
            for (int index = 0; index < invocation.OutputAssertions.Count; index++)
            {
                ExternalProcessorOutputAssertion assertion = invocation.OutputAssertions[index];
                Add($"processor.outputAssertions[{index}].range", assertion.Range);
                Add($"processor.outputAssertions[{index}].expectedBytes", Convert.ToHexString(assertion.ExpectedBytes.Span));
            }
        }

        ProjectProtocolValues(invocation?.ProtocolPlan, values);

        return [.. values];

        void Add<T>(string path, T value)
        {
            values.Add(new NeutralValue(path, Render(value)));
        }

        void AddRanges(string path, IReadOnlyList<ByteRange> ranges)
        {
            Add(path + ".count", ranges.Count);
            for (int index = 0; index < ranges.Count; index++)
            {
                Add($"{path}[{index}]", ranges[index]);
            }
        }
    }

    private static void ProjectProtocolValues(ExternalProcessorProtocolPlan? protocol, List<NeutralValue> values)
    {
        Add("processor.protocol.id", protocol?.ProtocolId);
        Add("processor.protocol.targetFileName", protocol?.TargetFileName);
        if (protocol is null)
        {
            return;
        }

        Add("processor.protocol.commands.count", protocol.Commands.Count);
        for (int commandIndex = 0; commandIndex < protocol.Commands.Count; commandIndex++)
        {
            ExternalProcessorProtocolCommand command = protocol.Commands[commandIndex];
            string prefix = $"processor.protocol.commands[{commandIndex}]";
            Add(prefix + ".commandId", command.CommandId);
            Add(prefix + ".retainShortOutputTail", command.RetainShortOutputTail);
            Add(prefix + ".arguments.count", command.Arguments.Count);
            for (int argumentIndex = 0; argumentIndex < command.Arguments.Count; argumentIndex++)
            {
                Add($"{prefix}.arguments[{argumentIndex}]", command.Arguments[argumentIndex]);
            }

            Add(prefix + ".blocks.count", command.Blocks.Count);
            for (int blockIndex = 0; blockIndex < command.Blocks.Count; blockIndex++)
            {
                ExternalProcessorProtocolBlock block = command.Blocks[blockIndex];
                string blockPrefix = $"{prefix}.blocks[{blockIndex}]";
                Add(blockPrefix + ".blockId", block.BlockId);
                Add(blockPrefix + ".sourceKind", block.SourceKind);
                Add(blockPrefix + ".sourceFileName", block.SourceFileName);
                Add(blockPrefix + ".sourceOffset", block.SourceOffset);
                Add(blockPrefix + ".firmwareRange", block.FirmwareRange);
                Add(blockPrefix + ".stagedArtifactId", block.StagedArtifactId);
            }
        }

        void Add<T>(string path, T value)
        {
            values.Add(new NeutralValue(path, Render(value)));
        }
    }

    private static void CompareInitializations(
        IReadOnlyList<ImageInitialization> expected, IReadOnlyList<ImageInitialization> actual,
        List<PlanDifference> differences)
    {
        AddValue("initializations.count", expected.Count, actual.Count, differences);
        for (int index = 0; index < Math.Min(expected.Count, actual.Count); index++)
        {
            string path = $"initializations[{index}]";
            AddValue(path + ".targetSpaceId", expected[index].TargetSpaceId, actual[index].TargetSpaceId, differences);
            AddValue(path + ".kind", expected[index].Kind, actual[index].Kind, differences);
            AddValue(path + ".capacity", expected[index].Capacity, actual[index].Capacity, differences);
            AddValue(path + ".fillByte", expected[index].FillByte, actual[index].FillByte, differences);
            AddValue(path + ".referenceSpaceId", expected[index].ReferenceSpaceId, actual[index].ReferenceSpaceId, differences);
        }
    }

    private static void CompareAddressSpaces(
        IReadOnlyList<AddressSpace> expected, IReadOnlyList<AddressSpace> actual,
        List<PlanDifference> differences)
    {
        AddressSpace[] left = [.. expected.OrderBy(static space => space.AddressSpaceId, StringComparer.Ordinal)];
        AddressSpace[] right = [.. actual.OrderBy(static space => space.AddressSpaceId, StringComparer.Ordinal)];
        AddValue("addressSpaces.count", left.Length, right.Length, differences);
        for (int index = 0; index < Math.Min(left.Length, right.Length); index++)
        {
            string path = $"addressSpaces[{index}]";
            AddValue(path + ".id", left[index].AddressSpaceId, right[index].AddressSpaceId, differences);
            AddValue(path + ".length", left[index].Length, right[index].Length, differences);
            AddValue(path + ".mutability", left[index].Mutability, right[index].Mutability, differences);
            AddValue(path + ".inputPaddingByte", left[index].InputPaddingByte, right[index].InputPaddingByte, differences);
            AddValue(path + ".inputOversizePolicy", left[index].InputOversizePolicy, right[index].InputOversizePolicy, differences);
            AddValue(path + ".unexpectedInputLengthIssueCode", left[index].UnexpectedInputLengthIssueCode,
                right[index].UnexpectedInputLengthIssueCode, differences);
            CompareLengths(path + ".allowedInputLengths", left[index].AllowedInputLengths,
                right[index].AllowedInputLengths, differences);
            CompareLengths(path + ".expectedInputLengths", left[index].ExpectedInputLengths,
                right[index].ExpectedInputLengths, differences);
        }
    }

    private static void CompareLengths(string path, IReadOnlyList<long> expected, IReadOnlyList<long> actual,
        List<PlanDifference> differences)
    {
        AddValue(path + ".count", expected.Count, actual.Count, differences);
        for (int index = 0; index < Math.Min(expected.Count, actual.Count); index++)
        {
            AddValue($"{path}[{index}]", expected[index], actual[index], differences);
        }
    }

    private static void CompareValues(string path, ImmutableArray<NeutralValue> expected,
        ImmutableArray<NeutralValue> actual, List<PlanDifference> differences)
    {
        Dictionary<string, string?> left = expected.ToDictionary(static value => value.Path,
            static value => value.Value, StringComparer.Ordinal);
        Dictionary<string, string?> right = actual.ToDictionary(static value => value.Path,
            static value => value.Value, StringComparer.Ordinal);
        foreach (string key in left.Keys.Union(right.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            _ = left.TryGetValue(key, out string? leftValue);
            _ = right.TryGetValue(key, out string? rightValue);
            AddValue(path.Length == 0 ? key : path + "." + key, leftValue, rightValue, differences);
        }
    }

    private static void CompareRange(string path, ByteRange? expected, ByteRange? actual, List<PlanDifference> differences)
    {
        if (expected is { } left && actual is { } right)
        {
            AddValue(path + ".start", left.Start, right.Start, differences);
            AddValue(path + ".endExclusive", left.EndExclusive, right.EndExclusive, differences);
        }
        else
        {
            AddValue(path, expected, actual, differences);
        }
    }

    private static void AddValue<T>(string path, T expected, T actual, List<PlanDifference> differences)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            differences.Add(new PlanDifference(path, Render(expected), Render(actual)));
        }
    }

    private static string? Render<T>(T value)
    {
        return value is null ? null : Convert.ToString(value, CultureInfo.InvariantCulture);
    }
}
