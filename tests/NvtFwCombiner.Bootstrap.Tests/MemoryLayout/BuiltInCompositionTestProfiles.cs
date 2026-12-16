// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.MemoryLayout;

/// <summary>Uses the published IC compiler and metadata owners for memory-layout fixtures.</summary>
internal static class BuiltInCompositionTestProfiles
{
    internal static (CompiledComposition Composition, MetadataPlanDefinition MetadataPlan) StandardMerge(string icId = "NT51923")
    {
        Assert.True(BootstrapTestHost.Canonical.Compiler.TryCompileStandardMerge(icId, 262144, null,
            out CompiledComposition? composition, out ResolvedCapability? capability, out IReadOnlyList<CompositionIssue> issues));
        Assert.Empty(issues);
        CompiledComposition accepted = Assert.IsType<CompiledComposition>(composition);
        CompiledComposition projection = accepted.Eligibility == CompiledCompositionEligibility.V2RuntimeExecutable
            ? CompiledComposition.CreateV2RuntimeExecutable(accepted.Plan, accepted.V2Details)
            : CompiledComposition.CreateV2(accepted.Plan, accepted.V2Details);
        return (projection, Assert.IsType<ResolvedCapability>(capability).MetadataPlan.Definition);
    }

    internal static (CompiledComposition Composition, MetadataPlanDefinition MetadataPlan) AbMerge(
        string icId, string mapVariantSetId, long capacity, int topologyCount = 0, bool dummy = false)
    {
        CanonicalCompiledRoute compiled = BootstrapTestHost.CompileAbDeclaration(icId, topologyCount, capacity, dummy);
        Assert.Contains(BootstrapTestHost.Canonical.Catalog.GetCurrentSnapshot().DynamicRoutes,
            route => route.Identity.IcId == icId && route.Identity.MapVariant == mapVariantSetId);
        Assert.Equal(capacity, compiled.Composition.Plan.OutputInitialization.Capacity);
        return (compiled.Composition, compiled.MetadataPlan);
    }

    internal static (CompiledComposition Composition, MetadataPlanDefinition MetadataPlan) CtrlRamReplace()
    {
        LegacyCombinerPostbuildProfile profile = Assert.Single(BuiltInPostbuildProfileCatalog.GetProfiles("NT51923"));
        LegacyCombinerPostbuildPlanSelector selector = Assert.Single(profile.PlanSelectors,
            static candidate => candidate.Branch == LegacyCombinerPostbuildBranch.SingleChip);
        FirmwareFamilyResolutionDefinition family = BootstrapTestHost.ReadMetadataFamily("nt51923-ctrlram-replace");
        FirmwareImageMap map = Assert.Single(family.ImageMaps,
            static candidate => candidate.MapId == "nt51923-ctrlram-fw141-single-tp-work-240k");
        FirmwareRegion target = Assert.Single(map.Regions, static region => region.RegionId == "normal-ctrlram");
        byte[] reference = new byte[checked((int)map.CapacityBytes)];
        FirmwareNvtEndFlag endFlag = Assert.IsType<FirmwareNvtEndFlag>(family.ResolveNvtEndFlag(map.MapId).EndFlag);
        int marker = checked((int)endFlag.Position.Range.Start);
        int backup = checked(marker + (int)FirmwareNvtEndFlag.BackupStartOffsetFromMarker);
        reference[backup + FirmwareConfigLayout.FirmwareVersionOffset] = 0x80;
        reference[backup + FirmwareConfigLayout.FirmwareVersionBarOffset] = 0x7F;
        reference[backup + FirmwareConfigLayout.ChipNumberOffset] = 1;
        reference[backup + FirmwareConfigLayout.CommonFwMajorVersionOffset] = 1;
        reference[backup + FirmwareConfigLayout.CommonFwMinorVersionOffset] = 4;
        reference[backup + FirmwareConfigLayout.CommonFwAdditionalVersionOffset] = 1;
        FirmwareNvtEndFlag.MarkerBytes.CopyTo(reference.AsSpan(marker));
        LegacyCombinerPostbuildCommandPlan command = profile.ResolvePlan(selector, 1);
        BuiltInCtrlRamRoute route = CompositionHostServices.CreateBuiltInFirmwareSource().ReadCtrlRamRoute(
            command, reference.Length).Require();
        CompiledComposition compiled = route.Compile(new TopologySelection(1, "single", TopologySelectionSource.Requested, "number-selector"),
            new FirmwareArtifactPayload("reference-base", reference), new V2RuntimeReferenceReplaceCompileRequest(
                [new V2ExplicitMappingInputBinding("reference-base", "reference-base", map.CapacityBytes),
                    new V2ExplicitMappingInputBinding("ctrlram-source-1", "ctrlram-source", 1)],
                [new ExplicitMapping("replace-ctrlram-byte", 1, ExplicitMappingOperationKind.ReplaceRange,
                    "ctrlram-source-1", new ByteRange(0, 1), CompositionAddressSpaceIds.OutputImage,
                    new ByteRange(target.Range.Start, 1), OverlapPolicy.Reject, 1,
                    "Synthetic memory-layout fixture mapping")], processorProtocolPlan: command.ProtocolPlan)).Require();
        return (compiled, route.ReportMetadataPlan);
    }

    internal static FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap ReadFixtureMetadataMap(CompiledComposition composition)
    {
        if (composition.V2Details.Provenance.RetainedResolvedMap is { } retained)
        {
            return retained;
        }
        IPhysicalCompilationContext physical = composition.V2Details.Provenance.PhysicalContext;
        FirmwareImageMap metadataMap = Assert.IsType<FirmwareImageMap>(
            Assert.IsType<IcPhysicalMapCompilationContext>(physical).MetadataMap);
        IcBuiltInFirmwareSource source = Assert.IsType<IcBuiltInFirmwareSource>(BootstrapTestHost.Services.FirmwareAdmissionStatus);
        FirmwareFamilyResolutionDefinition family = Assert.Single(source.ReadMetadataFamilies().Require(),
            item => item.Family.ImageMaps.Any(map => ReferenceEquals(map, metadataMap))).Family;
        FirmwareMapResolutionResult result = family.ResolveLayoutTemplateWithinForProfile(
            new FirmwareMapResolutionInputs(physical.MemberId, physical.ModeId, physical.CapacityBytes,
                physical.TopologySelection, []), physical.MapId,
            new HashSet<string>(StringComparer.Ordinal) { physical.MapId }, new HashSet<string>(StringComparer.Ordinal));
        return Assert.IsType<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>(result.ResolvedMap);
    }
}
