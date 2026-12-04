// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Preserves request refusals after a map resolves among multiple declarations.</summary>
public sealed class IcMapBoundRefusalPrecedenceTests(IcRuleComparisonProducts products)
    : IClassFixture<IcRuleComparisonProducts>
{
    /// <summary>A version-excluded declaration cannot hide the selected map's complete unknown-slot issue.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void VersionSelectedStandardMapUnknownSlotMatchesV2(byte major)
    {
        CapabilityRouteIdentity identity = new("NT51925", ExperienceIds.StandardMerge, "selector-free", "nt51925-common-fw-256k");
        FirmwareArtifactPayload[] artifacts =
        [
            new FirmwareArtifactPayload("tp-input", Nt51925MapClassificationTests.CreateReference(major, 0x30000)),
            new FirmwareArtifactPayload("dp-input", new byte[0x40000]),
        ];
        string[] slots = ["tp-input", "dp-input", "unrelated-input", "unrelated-input"];
        BuiltInV2DynamicCompilationAdapter v2 = new();

        v2.Compile(identity, 0x40000, artifacts, slots, out CompiledComposition? expected, out _,
            out IReadOnlyList<CompositionIssue> expectedIssues);
        BuiltInFirmwareSourceRefusal actual = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused>(
            new IcBuiltInFirmwareRouteCompilation(products.DynamicSource)
                .CompileMapBoundPublication(identity, 0x40000, artifacts, slots, null, null)).Refusal;

        Assert.Null(expected);
        CompositionIssue issue = Assert.Single(expectedIssues);
        Assert.Equal("profile.v2.plan.input-selection-invalid", issue.Code);
        Assert.Equal("Input selection names unknown slot 'unrelated-input'.", issue.Message);
        Assert.Equal("unrelated-input", issue.OperationId);
        Assert.Equal(BuiltInFirmwareSourceRefusalKind.CompilationRejected, actual.Kind);
        Assert.Equal(issue.Code, actual.Fact);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expectedIssues, actual.CompilationIssues, "Compile.Issues"));
    }

    /// <summary>AB declarations for capacity and optional DP states preserve the selected map's full refusal.</summary>
    [Theory]
    [InlineData("NT51929", "selector-free", "nt51929-ab-merge-512k", 0x80000, 0)]
    [InlineData("NT51950", "1-ic", "nt51950-ab-merge-maps", 0x80000, 1)]
    [InlineData("NT51950", "1-ic", "nt51950-ab-merge-maps", 0x100000, 1)]
    [InlineData("NT51950", "2-plus-ic", "nt51950-ab-cascade-maps", 0x200000, 2)]
    [InlineData("NT51951", "selector-free", "nt51951-ab-merge-1024k", 0x100000, 0)]
    public void MultiDeclarationAbUnknownSlotMatchesV2(string icId, string count, string map, long capacity, int topologyCount)
    {
        ArgumentNullException.ThrowIfNull(icId);
        ArgumentNullException.ThrowIfNull(count);
        ArgumentNullException.ThrowIfNull(map);
        CapabilityRouteIdentity identity = new(icId, ExperienceIds.AbMerge, count, map);
        TopologySelection? topology = topologyCount == 0 ? null : IcNumberSelectionTokens.NumberSelectorTopology(topologyCount);
        string[] slots = ["tp-a-input", "tp-b-input", "dp-ab-input", "unrelated-input", "unrelated-input"];
        BuiltInV2DynamicCompilationAdapter v2 = new();

        v2.Compile(identity, capacity, [], slots, out CompiledComposition? expected, out _,
            out IReadOnlyList<CompositionIssue> expectedIssues, topology);
        BuiltInFirmwareSourceRefusal actual = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused>(
            new IcBuiltInFirmwareRouteCompilation(products.DynamicSource)
                .CompileMapBoundPublication(identity, capacity, [], slots, null, topology)).Refusal;

        Assert.Null(expected);
        CompositionIssue issue = Assert.Single(expectedIssues);
        Assert.Equal("profile.v2.plan.input-selection-invalid", issue.Code);
        Assert.Equal("unrelated-input", issue.OperationId);
        Assert.Equal(BuiltInFirmwareSourceRefusalKind.CompilationRejected, actual.Kind);
        Assert.Equal(issue.Code, actual.Fact);
        Assert.Empty(IcContractStructuralComparer.AllDifferences(expectedIssues, actual.CompilationIssues, "Compile.Issues"));
    }

    /// <summary>A different optional-input declaration may still succeed after a resolved map's slot mismatch.</summary>
    [Theory]
    [InlineData("NT51929", "selector-free", "nt51929-ab-merge-512k", 0x80000, 0)]
    [InlineData("NT51950", "1-ic", "nt51950-ab-merge-maps", 0x80000, 1)]
    [InlineData("NT51951", "selector-free", "nt51951-ab-merge-1024k", 0x100000, 0)]
    public void LaterOptionalInputDeclarationStillMatchesV2(string icId, string count, string map, long capacity, int topologyCount)
    {
        ArgumentNullException.ThrowIfNull(icId);
        ArgumentNullException.ThrowIfNull(count);
        ArgumentNullException.ThrowIfNull(map);
        CapabilityRouteIdentity identity = new(icId, ExperienceIds.AbMerge, count, map);
        TopologySelection? topology = topologyCount == 0 ? null : IcNumberSelectionTokens.NumberSelectorTopology(topologyCount);
        string[] slots = ["tp-a-input", "tp-b-input"];
        BuiltInV2DynamicCompilationAdapter v2 = new();

        v2.Compile(identity, capacity, [], slots, out CompiledComposition? expected, out _,
            out IReadOnlyList<CompositionIssue> expectedIssues, topology);
        CanonicalCompiledRoute actual = new IcBuiltInFirmwareRouteCompilation(products.DynamicSource)
            .CompileMapBoundPublication(identity, capacity, [], slots, null, topology).Require();

        Assert.Empty(expectedIssues);
        Assert.NotNull(expected);
        Assert.Empty(NeutralPlanComparison.Compare(expected.Plan, actual.Composition.Plan));
    }
}
