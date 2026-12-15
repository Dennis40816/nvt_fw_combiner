using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Application.Capabilities;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Tests the shared Standard Merge compatibility compilation boundary.</summary>
public sealed class StandardMergeCompilationTests
{
    /// <summary>A normal IC compiles to its existing atomic artifact identity and output capacity.</summary>
    [Fact]
    public void NormalProfileCompilesThroughSharedResolver()
    {
        bool succeeded = BootstrapTestHost.Canonical.Compiler.TryCompileStandardMerge(
            "NT51923",
            dpInputLength: null, selectedInputSlotIds: null,
            out CompiledComposition? composition, out _,
            out IReadOnlyList<CompositionIssue> issues);

        Assert.True(succeeded);
        Assert.Empty(issues);
        Assert.NotNull(composition);
        Assert.Equal("nt51923-standard-merge-gen-flash", composition.V2Details.ProfileId);
        Assert.Equal(0x40000, composition.Plan.OutputInitialization.Capacity);
        Assert.Equal(["dp-input", "tp-input"], composition.Plan.RequiredInputAddressSpaceIds);
    }

    /// <summary>DP Perspective specialization compiles the selected container length without changing identity.</summary>
    [Theory]
    [InlineData("NT51950", 0x40000)]
    [InlineData("NT51950", 0x80000)]
    [InlineData("NT51950", 0x100000)]
    [InlineData("NT51951", 0x40000)]
    [InlineData("NT51951", 0x80000)]
    [InlineData("NT51951", 0x100000)]
    public void DpPerspectiveProfileUsesSelectedInputLength(string icId, long dpInputLength)
    {
        bool succeeded = BootstrapTestHost.Canonical.Compiler.TryCompileStandardMerge(
            icId,
            dpInputLength, selectedInputSlotIds: null,
            out CompiledComposition? composition, out _,
            out IReadOnlyList<CompositionIssue> issues);

        Assert.True(succeeded);
        Assert.Empty(issues);
        Assert.NotNull(composition);
        Assert.Equal(icId, composition.V2Details.Provenance.Context.MemberId);
        Assert.EndsWith("-standard-merge-dp-perspective", composition.V2Details.ProfileId, StringComparison.Ordinal);
        Assert.Equal(dpInputLength, composition.Plan.OutputInitialization.Capacity);
        CapabilityProfileSummary baseline = BootstrapTestHost.Canonical.Projection.GetStandardMergeProfileSummaries()
            .Single(summary => string.Equals(summary.IcId, icId, StringComparison.Ordinal));
        Assert.Equal(baseline.ProfileId, composition.V2Details.ProfileId);
        Assert.Equal(baseline.CompositionKind, composition.V2Details.CompositionKind);
        Assert.Equal(baseline.RequiredInputAddressSpaceIds, composition.Plan.RequiredInputAddressSpaceIds);
        Assert.Equal(baseline.DefaultOutputFileName, composition.V2Details.OutputNamingRequirement.FileNameTemplate);
        Assert.Equal(baseline.IcNumberInputMode, composition.V2Details.IcNumberInputMode);
        Assert.Equal(
            new ByteRange(0x0A000, 0x2D000),
            composition.V2Details.Provenance.PhysicalContext.Geometry.Regions
                .Single(static region => region.RegionId == "tp-overlay").Range);
        Assert.Equal(
            new ByteRange(0x37000, 0x1000),
            composition.V2Details.Provenance.PhysicalContext.Geometry.Regions
                .Single(static region => region.RegionId == "customer-info").Range);
    }

    /// <summary>DP Perspective profiles wait for a selected DP length instead of selecting a maximum container.</summary>
    [Theory]
    [InlineData("NT51950")]
    [InlineData("NT51951")]
    public void DpPerspectiveProfileWithoutInputLengthRemainsPending(string icId)
    {
        bool succeeded = BootstrapTestHost.Canonical.Compiler.TryCompileStandardMerge(
            icId,
            dpInputLength: null, selectedInputSlotIds: null,
            out CompiledComposition? composition, out _,
            out IReadOnlyList<CompositionIssue> issues);

        Assert.False(succeeded);
        Assert.Null(composition);
        Assert.Empty(issues);
    }

    /// <summary>A nonstandard length alone cannot compile without the captured DP bytes.</summary>
    [Theory]
    [InlineData("NT51950")]
    [InlineData("NT51951")]
    public void NonstandardDpPerspectiveLengthWithoutCapturedBytesRemainsPending(string icId)
    {
        bool succeeded = BootstrapTestHost.Canonical.Compiler.TryCompileStandardMerge(
            icId,
            0x40001, selectedInputSlotIds: null,
            out CompiledComposition? composition, out _,
            out IReadOnlyList<CompositionIssue> issues);

        Assert.False(succeeded);
        Assert.Null(composition);
        Assert.Empty(issues);
    }

    /// <summary>An unknown IC never produces an executable artifact.</summary>
    [Fact]
    public void UnknownIcDoesNotCompile()
    {
        bool succeeded = BootstrapTestHost.Canonical.Compiler.TryCompileStandardMerge(
            "NT00000",
            dpInputLength: null, selectedInputSlotIds: null,
            out CompiledComposition? composition, out _,
            out IReadOnlyList<CompositionIssue> issues);

        Assert.False(succeeded);
        Assert.Null(composition);
        Assert.Empty(issues);
    }

    /// <summary>General Merge defaults retain representative compiled Standard Merge capacities.</summary>
    [Theory]
    [InlineData("NT51950", "0x100000")]
    [InlineData("NT51951", "0x100000")]
    public void GeneralMergeDefaultLengthUsesCompiledOutputCapacity(string icId, string expectedLength)
    {
        Assert.Equal(expectedLength, BootstrapTestHost.Services.GeneralAuthoring.GetDefaultOutputLength(icId));
    }

    /// <summary>Every selectable General Merge IC has a compiled V2 capacity source.</summary>
    [Fact]
    public void EverySelectableGeneralMergeIcHasACompiledV2CapacitySource()
    {
        foreach (string icId in BootstrapTestHost.Canonical.Projection.GetIcIds())
        {
            if (icId == "NT51925")
            {
                Assert.True(BootstrapTestHost.Services.StandardMergeAuthoring.IsSupported(icId));
                _ = Assert.Throws<InvalidOperationException>(() => BootstrapTestHost.Services.GeneralAuthoring.GetDefaultOutputLength(icId));
                continue;
            }
            Assert.True(
                BootstrapTestHost.Services.StandardMergeAuthoring.IsSupported(icId),
                $"Expected Standard Merge availability for selectable IC '{icId}'.");
            Assert.StartsWith(
                "0x",
                BootstrapTestHost.Services.GeneralAuthoring.GetDefaultOutputLength(icId),
                StringComparison.Ordinal);
        }
    }

    /// <summary>An unknown IC cannot obtain General Merge capacity from a compatibility catalog.</summary>
    [Fact]
    public void UnknownGeneralMergeIcHasNoCompatibilityCapacityFallback()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => BootstrapTestHost.Services.GeneralAuthoring.GetDefaultOutputLength("NT00000"));

        Assert.Contains("No compiled V2 Standard Merge profile", exception.Message, StringComparison.Ordinal);
    }

}
