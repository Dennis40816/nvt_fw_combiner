// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Tests.MemoryLayout;

/// <summary>Checks bank-local display prefixes against their original canonical declarations.</summary>
[Collection(nameof(MemoryLayoutProjectorSerialGroup))]
public sealed class MemoryLayoutBankDisplayTests
{
    /// <summary>A local Replace prefix fits either a complete bank or a larger bank with a preserved tail.</summary>
    [Theory]
    [InlineData(16)]
    [InlineData(32)]
    public void BankPlacementRetainsLocalMapInsideLargerBank(long bankLength)
    {
        ProjectionFixture fixture = CreateFixture(CompositionKind.Replace, ctrlRamMap: true);
        MemoryLayoutBankLocator bank = new("b-bank", "flash", new ByteRange(32, bankLength));

        MemoryLayoutBankRegion placed = new(bank, fixture.ResolvedMap, fixture.TpRegion);

        Assert.Same(bank, placed.Bank);
        Assert.Same(fixture.ResolvedMap, placed.LocalMap);
        Assert.Same(fixture.ResolvedMap.ImageMap.Geometry, placed.LocalGeometry);
        Assert.Same(fixture.TpRegion, placed.LocalRegion);
        Assert.Equal(new ByteRange(44, 4), placed.Range);
        Assert.True(bank.Range.Contains(placed.Range));
    }

    /// <summary>Foreign declarations, non-CtrlRAM regions and an oversized local map remain invalid.</summary>
    [Fact]
    public void BankPlacementRejectsInvalidLocalDeclarations()
    {
        ProjectionFixture fixture = CreateFixture(CompositionKind.Replace, ctrlRamMap: true);
        ProjectionFixture foreign = CreateFixture(CompositionKind.Replace, ctrlRamMap: true);
        MemoryLayoutBankLocator bank = new("a-bank", "flash", new ByteRange(0, 32));
        MemoryLayoutBankLocator tooSmall = new("a-bank", "flash", new ByteRange(0, 8));

        _ = Assert.Throws<MemoryLayoutDisplayProjectionException>(() =>
            new MemoryLayoutBankRegion(bank, fixture.ResolvedMap, foreign.TpRegion));
        _ = Assert.Throws<MemoryLayoutDisplayProjectionException>(() =>
            new MemoryLayoutBankRegion(bank, fixture.ResolvedMap, fixture.DpRegion));
        _ = Assert.Throws<MemoryLayoutDisplayProjectionException>(() =>
            new MemoryLayoutBankRegion(tooSmall, fixture.ResolvedMap, fixture.TpRegion));
    }

    /// <summary>A fitting CtrlRAM region cannot hide a local map whose retained tail exceeds the bank.</summary>
    [Fact]
    public void BankPlacementRejectsOversizedMapEvenWhenItsCtrlRamFits()
    {
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap local = CreateResolvedMap(
            ExperienceIds.CtrlRamReplace, ctrlRamMap: true,
            [
                new("flash-image", null, FirmwareRegionOwner.System, FirmwareRegionKind.Image,
                    new ByteRange(0, Capacity), FirmwareWriteConstraint.Forbidden),
                new("ctrlram", "flash-image", FirmwareRegionOwner.Tp, FirmwareRegionKind.CtrlRam,
                    new ByteRange(0, 4), FirmwareWriteConstraint.WholeRegion),
                new("retained-tail", "flash-image", FirmwareRegionOwner.Reserved, FirmwareRegionKind.Reserved,
                    new ByteRange(4, 12), FirmwareWriteConstraint.Forbidden),
            ]);
        FirmwareRegion ctrlRam = Assert.Single(local.ImageMap.Regions,
            static region => region.Kind == FirmwareRegionKind.CtrlRam);
        MemoryLayoutBankLocator bank = new("a-bank", "flash", new ByteRange(0, 8));
        Assert.True(bank.Range.Contains(ctrlRam.Range));

        _ = Assert.Throws<MemoryLayoutDisplayProjectionException>(() =>
            new MemoryLayoutBankRegion(bank, local, ctrlRam));
    }

    /// <summary>DiffDLM active-prefix annotations retain the complete canonical allocation and original region.</summary>
    [Fact]
    public void DiffDlmActivePrefixRetainsCanonicalDisplayAllocation()
    {
        ProjectionFixture fixture = CreateFixture(CompositionKind.Replace, ctrlRamMap: true);
        ActiveSessionSnapshot session = CreateSession(fixture,
            Slot("reference-base", AuthoringSlotLifecycle.Verified, Capacity),
            Slot("dp-replacement", AuthoringSlotLifecycle.Verified, Capacity));
        CtrlRamRegion display = new("diff-display", "DiffDLM", 12, 2, true,
            ReplaceRegionGroup.Cascade, CtrlRamRegionRole.DiffDlm);

        MemoryLayoutSnapshot snapshot = MemoryLayoutProjector.Project(
            fixture.Capability, session, fixture.Composition, [display]);

        MemoryLayoutSegment segment = Assert.Single(snapshot.AfterSegments,
            candidate => ReferenceEquals(candidate.CanonicalRegion, fixture.TpRegion));
        Assert.Equal(fixture.TpRegion.RegionId, segment.RegionId);
        Assert.Equal(fixture.TpRegion.Range, segment.Range);
        Assert.Equal(ReplaceRegionGroup.Cascade, segment.RegionGroup);
        Assert.Equal(CtrlRamRegionRole.DiffDlm, segment.CtrlRamRegionRole);
    }

    /// <summary>Only nonempty anchored DiffDLM prefixes fit within the canonical allocation.</summary>
    [Theory]
    [InlineData("tp-code", 12, 2, CtrlRamRegionRole.Normal)]
    [InlineData("tp-code", 13, 2, CtrlRamRegionRole.DiffDlm)]
    [InlineData("tp-code", 12, 0, CtrlRamRegionRole.DiffDlm)]
    [InlineData("tp-code", 12, 5, CtrlRamRegionRole.DiffDlm)]
    public void DisplayRejectsUnboundPrefixes(string regionId, long start, long length, CtrlRamRegionRole role)
    {
        ArgumentNullException.ThrowIfNull(regionId);
        ProjectionFixture fixture = CreateFixture(CompositionKind.Replace, ctrlRamMap: true);
        ActiveSessionSnapshot session = CreateSession(fixture,
            Slot("reference-base", AuthoringSlotLifecycle.Verified, Capacity),
            Slot("dp-replacement", AuthoringSlotLifecycle.Verified, Capacity));
        CtrlRamRegion display = new(regionId, "DiffDLM", start, length, true, ReplaceRegionGroup.Cascade, role);

        _ = Assert.Throws<MemoryLayoutDisplayProjectionException>(() => MemoryLayoutProjector.Project(
            fixture.Capability, session, fixture.Composition, [display]));
    }
}
