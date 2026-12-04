// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares request admission and complete execution results for the early switch review boundaries.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>A capture changes output capacity only when V2 admits its noncanonical resolution capacity.</summary>
    [Theory]
    [InlineData(0x80001, null)]
    [InlineData(0x80001, 0x80000L)]
    [InlineData(0x80000, null)]
    [InlineData(0x80000, 0x80000L)]
    [InlineData(0x80001, 0x80001L)]
    public void AbCaptureCapacityRequestMatchesCompleteV2Result(int length, long? requestedCapacity)
    {
        CapabilityRouteIdentity identity = new("NT51950", ExperienceIds.AbMerge, "1-ic", "nt51950-ab-merge-maps");
        FirmwareArtifactPayload[] captures = [new FirmwareArtifactPayload("dp-ab-input", new byte[length])];
        string[] slots = ["dp-ab-input", "tp-a-input", "tp-b-input"];
        TopologySelection topology = IcNumberSelectionTokens.NumberSelectorTopology(1);
        BuiltInV2DynamicCompilationAdapter v2 = new();
        ICanonicalDynamicCompilationAdapter ic = products.DynamicSource.CreateDynamicCompiler().Require();

        v2.Compile(identity, requestedCapacity, captures, slots, out CompiledComposition? expected, out _,
            out IReadOnlyList<CompositionIssue> expectedIssues, topology);
        ic.Compile(identity, requestedCapacity, captures, slots, out CompiledComposition? actual, out _,
            out IReadOnlyList<CompositionIssue> actualIssues, topology);

        Assert.Empty(expectedIssues);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expectedIssues, actualIssues, "Compile.Issues"));
        Assert.NotNull(expected);
        Assert.NotNull(actual);
        Assert.Empty(NeutralPlanComparison.Compare(expected.Plan, actual.Plan));
        Assert.Equal(expected.Plan.OrderedOperations.Select(static operation => operation.Reason),
            actual.Plan.OrderedOperations.Select(static operation => operation.Reason));
        Assert.Equal(expected.Plan.OutputInitialization.Capacity, actual.Plan.OutputInitialization.Capacity);
        Assert.Empty(CompareNeutralExecution(TransportPlan(expected.Plan), TransportPlan(actual.Plan)));
        Dictionary<string, byte[]> inputs = expected.Plan.AddressSpaces
            .Where(static space => space.Mutability == AddressSpaceMutability.Immutable)
            .ToDictionary(static space => space.AddressSpaceId, static space => new byte[checked((int)space.Length)], StringComparer.Ordinal);
        inputs["dp-ab-input"] = captures[0].Bytes.ToArray();
        CompositionExecutionInput executionInput = new(inputs);

        CompositionExecutionResult before = CompositionEngine.Execute(TransportPlan(expected.Plan), executionInput);
        CompositionExecutionResult after = CompositionEngine.Execute(TransportPlan(actual.Plan), executionInput);

        Assert.Equal(before.Status, after.Status);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(before.Issues, after.Issues, "Execution.Issues"));
        Assert.Equal(before.OutputBytes.ToArray(), after.OutputBytes.ToArray());
    }

    /// <summary>Canonical AB validation admits exactly the reference length accepted by V2.</summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public void AbReferenceLengthMatchesCompleteV2Validation(int lengthDelta)
    {
        (CapabilityRouteIdentity identity, IcRuleSelection selection) = BankProofSelection("NT51929", "1-ic");
        (V2RuntimeReferenceBankReplacePlan prepared, IcBankReplaceCompileRequest request, ImmutableArray<PlanDifference> _) =
            PrepareCanonicalBankComparison(products.Catalog, identity, selection, 0, false, out string blocker)
                ?? throw new InvalidDataException(blocker);
        BuiltInAbCtrlRamRoute route = products.DynamicSource.ReadAbCtrlRamRoute(identity, request.Reference).Require();
        byte[] bytes = new byte[checked((int)request.Reference.LengthBytes + lengthDelta)];
        request.Reference.Bytes[..Math.Min(bytes.Length, request.Reference.Bytes.Length)].CopyTo(bytes);

        AbReferenceValidation expected = new V2BuiltInFirmwareSource().ValidateAbReference(prepared.AbLayout, bytes);
        AbReferenceValidation actual = products.DynamicSource.ValidateAbReference(route.Layout, bytes);

        Assert.Equal(lengthDelta == 0, expected.HasTrustedAbStructure);
        Assert.Equal(lengthDelta == 0, expected.Issues.Count == 0);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expected, actual, "Validation"));
    }

    /// <summary>Map and topology admission precedes one ordinal-distinct unknown-slot issue.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AbUnknownSlotOrderAndDuplicatesMatchCompleteV2Issues(bool invalidTopology)
    {
        CapabilityRouteIdentity identity = new("NT51951", ExperienceIds.AbMerge, "selector-free", "nt51951-ab-merge-1024k");
        string[] slots = ["tp-a-input", "tp-b-input", "ldc-input", "ldc-input"];
        TopologySelection? topology = invalidTopology ? IcNumberSelectionTokens.NumberSelectorTopology(1) : null;
        BuiltInV2DynamicCompilationAdapter v2 = new();
        ICanonicalDynamicCompilationAdapter ic = products.DynamicSource.CreateDynamicCompiler().Require();

        v2.Compile(identity, 0x100000, [], slots, out CompiledComposition? expected, out _,
            out IReadOnlyList<CompositionIssue> expectedIssues, topology);
        ic.Compile(identity, 0x100000, [], slots, out CompiledComposition? actual, out _,
            out IReadOnlyList<CompositionIssue> actualIssues, topology);

        Assert.Null(expected);
        Assert.Null(actual);
        CompositionIssue issue = Assert.Single(expectedIssues);
        Assert.Equal(invalidTopology ? "profile.v2.compile.topology-not-declared" : "profile.v2.plan.input-selection-invalid", issue.Code);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expectedIssues, actualIssues, "Compile.Issues"));
    }
}
