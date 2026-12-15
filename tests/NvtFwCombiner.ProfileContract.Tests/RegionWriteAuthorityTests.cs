using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.ProfileContract.Tests;

/// <summary>Physical access restrictions apply to each target within a writable CtrlRAM range.</summary>
public sealed class RegionWriteAuthorityTests
{
    /// <summary>A hidden child stays protected while an adjacent mapping remains writable.</summary>
    [Fact]
    public void CtrlRamTargetWriteRespectsHiddenChild()
    {
        FirmwareRegion parent = new("ctrlram", null, FirmwareRegionOwner.Tp, FirmwareRegionKind.CtrlRam,
            new ByteRange(0, 4), FirmwareWriteConstraint.ExplicitRange);
        FirmwareRegion hidden = new("protected", parent.RegionId, FirmwareRegionOwner.Tp, FirmwareRegionKind.Data,
            new ByteRange(0, 2), FirmwareWriteConstraint.ExplicitRange);
        FirmwareRegion writable = new("data", parent.RegionId, FirmwareRegionOwner.Tp, FirmwareRegionKind.Data,
            new ByteRange(2, 2), FirmwareWriteConstraint.ExplicitRange);
        CompiledRegionAccessRequirement rootRule = new(parent.RegionId, RegionAccessKind.ExplicitRange,
            "Writable CtrlRAM", [], [parent]);
        CompiledRegionAccessRequirement childRule = new(hidden.RegionId, RegionAccessKind.Hidden,
            "Protected prefix", [], [parent, hidden]);
        FirmwareRegion[] regions = [parent, hidden, writable];
        ResolvedRegionAccessRule[] rules = [new(parent, rootRule), new(hidden, childRule)];
        LoweredRegionAccess access = new(new CompiledRegionAccessContract([rootRule, childRule], []),
            rules.ToDictionary(static rule => rule.Region.RegionId, StringComparer.Ordinal),
            regions.ToDictionary(static region => region.RegionId, StringComparer.Ordinal));
        List<CompositionIssue> issues = [];

        Assert.True(RegionWriteAuthority.TryAuthorizeTargetWrite("write", writable.RegionId,
            new ResolvedView("flash", writable.Range, [parent, writable], false), access, issues));
        Assert.Empty(issues);
        Assert.False(RegionWriteAuthority.TryAuthorizeTargetWrite("blocked", hidden.RegionId,
            new ResolvedView("flash", new ByteRange(1, 1), [parent, hidden], false), access, issues));
        CompositionIssue issue = Assert.Single(issues);
        Assert.Equal("profile.v2.plan.region-access-denied", issue.Code);
        Assert.Equal("blocked", issue.OperationId);
    }
}
