// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.ProfileContract.Tests.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Preserves the Standard Merge report map selected by each CtrlRAM profile.</summary>
public sealed class CtrlRamReportMapBaselineTests(IcRuleComparisonProducts products)
{
    /// <summary>The V2 and IC declarations project the same single header onto the reference base.</summary>
    [Theory]
    [InlineData("NT51923", "nfc.nt51923.ctrlram-postbuild-v1", LegacyCombinerPostbuildBranch.SingleChip,
        "nt51923-ctrlram-replace-fw141-single")]
    [InlineData("NT51923", "nfc.nt51923.ctrlram-postbuild-v1", LegacyCombinerPostbuildBranch.Cascade,
        "nt51923-ctrlram-replace-fw141-cascade3")]
    [InlineData("NT51926", "nfc.nt51926.ctrlram-postbuild-fw1.4.1", LegacyCombinerPostbuildBranch.SingleChip,
        "nt51926-ctrlram-replace-fw141-runtime-single")]
    [InlineData("NT51926", "nfc.nt51926.ctrlram-postbuild-fw1.4.1", LegacyCombinerPostbuildBranch.Cascade,
        "nt51926-ctrlram-replace-fw141-runtime-cascade")]
    [InlineData("NT51926", "nfc.nt51926.ctrlram-postbuild-v1", LegacyCombinerPostbuildBranch.SingleChip,
        "nt51926-ctrlram-replace-fw200-runtime-single")]
    [InlineData("NT51926", "nfc.nt51926.ctrlram-postbuild-v1", LegacyCombinerPostbuildBranch.Cascade,
        "nt51926-ctrlram-replace-fw200-runtime-cascade")]
    public void EachProfileRetainsItsExactStandardReportMap(
        string icId, string processorId, LegacyCombinerPostbuildBranch branch, string profileId)
    {
        CtrlRamV2RouteKey key = new(icId, processorId, branch);
        CtrlRamV2Route route = Assert.Single(CtrlRamV2RouteRegistry.All, candidate => candidate.Key == key);
        string chip = key.IcId.ToLowerInvariant();
        string mapId = icId == "NT51923" ? "nt51923-standard-merge-256k" : "nt51926-standard-merge-256k";
        Assert.Equal((profileId, "0.4.0", mapId), (route.ProfileId, route.ProfileVersion, route.ReportMetadataMapId));
        MetadataPlanDefinition legacy = BuiltInCtrlRamAuthoringAdapter.CreateCtrlRamReportMetadataPlan(route);

        CapabilityRouteIdentity standard = new(icId, ExperienceIds.StandardMerge, "selector-free", mapId);
        IcDynamicCounterpart counterpart = Assert.Single(products.DynamicSource.Catalog.Require().PublishedRoutes
            .Where(row => row.Publication.Axes.IcId == icId &&
                row.Publication.Axes.WorkflowId == ExperienceIds.CtrlRamReplace &&
                row.Profiles is [IcPublishedProfile profile] &&
                profile.ProfileId == profileId && profile.ProfileVersion == route.ProfileVersion)
            .Select(static row => Assert.Single(row.DynamicPublication!.ReportMetadataRoutes)).Distinct());
        Assert.Equal(new IcDynamicCounterpart(standard.RouteId, mapId), counterpart);
        CanonicalCompiledRoute compiled = new IcBuiltInFirmwareRouteCompilation(products.DynamicSource)
            .CompileMapBoundPublication(standard, null, [], null, counterpart.MapId, null, declarationOnly: true).Require();
        MetadataPlanDefinition report = BuiltInCtrlRamRoute.ProjectReportMetadata(compiled.MetadataPlan, counterpart.MapId);

        // The V2 bundle and the IC compilation own distinct source identities.
        string standardProfile = chip + "-standard-merge-gen-flash";
        Assert.Equal(new MetadataPlanSourceIdentity(standardProfile, "0.6.0",
            "26707141ccf58dc3da87e755f41b9851af44914c6a5b14e1dc81f7cd099dbbcd"), legacy.SourceIdentity);
        IcCompilationIdentity source = Assert.IsType<IcCompilationIdentity>(compiled.Composition.V2Details.Provenance.IcIdentity);
        Assert.Equal((icId, mapId, products.LoadIcUnitHash(icId)), (source.MemberId, source.LayoutId, source.UnitH3));
        Assert.Equal(MetadataPlanSourceIdentity.ForIcSource(standardProfile, "0.6.0", source), report.SourceIdentity);

        string header = chip + "-normal-tp-flash-header";
        string[] evidence = icId == "NT51923"
            ? ["gen-flash-bin-v2-51923-golden", "tddi-flash-header-workbook-920-923"]
            : ["gen-flash-bin-v2-51926-golden", "tddi-flash-header-workbook-925-926"];
        Assert.All<MetadataPlanDefinition>([legacy, report], plan =>
        {
            Assert.Null(plan.FullImageContext);
            MetadataPlanEntry entry = Assert.Single(plan.Entries);
            Assert.Equal((header + "-read-model", icId, "tp-input", CompositionAddressSpaceIds.ReferenceBase),
                (entry.BindingId, entry.MemberId, entry.SpaceId, entry.SlotId));
            Assert.Equal(new MetadataPlanReportProjection(entry.SpaceId, entry.SlotId), Assert.Single(plan.ReportProjections));
            FirmwareImageMap map = entry.ImageMap;
            Assert.Equal((mapId, "flash", 0x40000L), (map.MapId, map.AddressSpaceId, map.CapacityBytes));
            Assert.Equal(evidence[0], Assert.Single(map.EvidenceRefs));
            Assert.Equal([("flash-image", 0L, 0x40000L), ("tp-code", 0L, 0x3C000L),
                ("unmapped-gap", 0x3C000L, 0x3E000L), ("dp-code", 0x3E000L, 0x40000L)],
                map.Regions.Select(static region => (region.RegionId, region.Range.Start, region.Range.EndExclusive)));

            FirmwareMapFactKey set = new(icId, mapId, FirmwareFactKind.MetadataSet, header + "-metadata");
            Assert.Equal(set, entry.MetadataSetBinding.EffectiveKey);
            Assert.Equal(set, entry.MetadataSetBinding.DirectSourceKey);
            Assert.Equal(set.FactId, entry.MetadataSetBinding.Value.MetadataSetId);
            Assert.Equal(evidence, entry.MetadataSetBinding.Value.EvidenceRefs);
            FirmwareMetadataStructure structure = entry.StructureDefinition;
            Assert.Equal((header, FirmwareMetadataStructureKind.TpFlashHeader, 0x100L),
                (structure.StructureId, structure.Definition.StructureKind, structure.LengthBytes));
            Assert.Equal(new FirmwareRegionRelativeLocator("tp-code", 0, "tp-code"), structure.Locator);
            Assert.Equal([(FirmwareMetadataReferenceTargetKind.Span, "complete-header"),
                (FirmwareMetadataReferenceTargetKind.Group, "header-integrity-values"),
                (FirmwareMetadataReferenceTargetKind.Group, "tp-bin-start-addresses")],
                entry.TargetReferences.Select(static target => (target.Kind, target.TargetId)));
            Assert.Empty(entry.FieldIds);
            Assert.Equal([MetadataReferencePurpose.Inspection, MetadataReferencePurpose.Formatting,
                MetadataReferencePurpose.MemoryProjection, MetadataReferencePurpose.ReportClassification], entry.Purposes);
            Assert.Equal(evidence, entry.EvidenceRefs);
        });
        Assert.Empty(IcMetadataStructuralComparer.Differences(
            legacy.Entries[0].StructureDefinition, report.Entries[0].StructureDefinition));
    }
}
