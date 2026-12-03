// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Domain.Tests.Composition;

/// <summary>Validates the temporary family-owned IC end-flag compatibility seam.</summary>
public sealed partial class IcRuntimeReferenceContextTests
{
    private static readonly string[] ExpectedLegacyEndFlagFamilies =
    [
        "nt51917-nt51927-nt51928-canonical-container",
        "nt51923-nt51926",
        "nt51923-ctrlram-replace",
        "nt51926-ctrlram-replace",
        "nt51927-ctrlram-replace",
        "nt51928-ctrlram-replace",
        "nt51929-nt51932",
        "nt51929-ctrlram-replace",
        "nt51932-ctrlram-replace",
        "nt51919-nt51929-nt51932-ab-merge",
    ];

    /// <summary>Exercises every inventory family without inventing a version or workflow boundary.</summary>
    public static TheoryData<string, string, string> LegacyEndFlagCases
    {
        get
        {
            TheoryData<string, string, string> cases = [];
            string[] modeIds =
            [
                ExperienceIds.StandardMerge, ExperienceIds.AbMerge,
                ExperienceIds.GeneralReplace, ExperienceIds.CtrlRamReplace,
            ];
            foreach (string familyId in FirmwareNvtEndFlagMigration.LegacyCompatibilityFamilyIds)
            {
                foreach (string modeId in modeIds)
                {
                    cases.Add(familyId, "1.0.0", modeId);
                    cases.Add(familyId, "99.0.0", modeId);
                }
            }
            return cases;
        }
    }

    /// <summary>ADR 0088 retirement pin: adding or silently growing the temporary inventory fails this test.</summary>
    [Fact]
    public void IcLegacyEndFlagSeamPinsTheExactV2InventoryUntilRuntimeSwitchCleanup()
    {
        Assert.Equal(ExpectedLegacyEndFlagFamilies.Order(StringComparer.Ordinal),
            FirmwareNvtEndFlagMigration.LegacyCompatibilityFamilyIds.Order(StringComparer.Ordinal));
    }

    /// <summary>The IC seam preserves the successful V2 owner result and exact physical geometry.</summary>
    [Theory]
    [MemberData(nameof(LegacyEndFlagCases))]
    public void IcLegacyEndFlagSeamRetainsTheV2Resolution(string familyId, string version, string modeId)
    {
        FirmwareFamilyResolutionDefinition family = EndFlagFamily(familyId, version, modeId);
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap resolved = family.ResolveMap(
            new FirmwareMapResolutionInputs("member", modeId, 8, null, [])).ResolvedMap ??
            throw new InvalidOperationException("The synthetic map must resolve.");
        ResolvedMapV2CompilationContext baseline = new(resolved);

        IcPhysicalMapCompilationContext context = new(Identity(), modeId, resolved.ImageMap.MapId,
            resolved.ImageMap.Geometry, [], nvtEndFlagResolution: resolved.NvtEndFlagResolution);

        Assert.True(context.NvtEndFlagResolution.UsesLegacyCompatibilityRead);
        Assert.Same(baseline.NvtEndFlagResolution, context.NvtEndFlagResolution);
        Assert.Same(baseline.Geometry, context.Geometry);
        Assert.Equal(baseline.MapId, context.MapId);
    }

    /// <summary>Unknown, provider-only, differently cased and suffixed families never acquire compatibility.</summary>
    [Theory]
    [InlineData("synthetic-family")]
    [InlineData("nt51927")]
    [InlineData("NT51923-NT51926")]
    [InlineData("nt51923-nt51926-new")]
    public void IcLegacyEndFlagSeamRefusesFamiliesOutsideTheInventory(string familyId)
    {
        FirmwareFamilyResolutionDefinition family = EndFlagFamily(familyId, "1.0.0", ExperienceIds.StandardMerge);
        FirmwareNvtEndFlagResolution resolution = family.ResolveNvtEndFlag("map");

        Assert.Equal(FirmwareNvtEndFlagResolution.Unresolved, resolution);
        _ = Assert.Throws<ArgumentException>(() => new IcPhysicalMapCompilationContext(
            Identity(), ExperienceIds.StandardMerge, "map", Geometry(), [], nvtEndFlagResolution: resolution));
    }

    private static FirmwareFamilyResolutionDefinition EndFlagFamily(string familyId, string version, string modeId)
    {
        FirmwareMapGeometry geometry = Geometry();
        FirmwareImageMap map = FirmwareImageMapTestFactory.CreateDirect("map", "flash",
            new FirmwareMapApplicability(["member"], [modeId], TopologyRequirement.NoTopologyConstraint(), 8),
            FirmwareImageMapCoveragePolicy.CompleteWithExplicitGaps,
            [new FirmwareRegionSet("regions", "flash", geometry.Regions, ["synthetic-evidence"])], [], ["synthetic-evidence"]);
        return new FirmwareFamilyResolutionDefinition(familyId, version, new string('a', 64), [map], []);
    }
}
