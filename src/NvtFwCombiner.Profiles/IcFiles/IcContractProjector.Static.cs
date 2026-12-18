// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcContractProjector
{
    internal static IcFileResult<IcPhysicalMapCompilationContext> ProjectStaticPhysicalContext(
        IcRuleSelection selection, IcCompilationIdentity identity,
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap facts,
        IEnumerable<string> metadataStructureIds)
    {
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(facts);
        return Capture<IcPhysicalMapCompilationContext>(selection, () =>
        {
            IcFileResult<FirmwareMapGeometry?> memory = ProjectMemory(selection);
            if (memory is IcFileResult<FirmwareMapGeometry?>.Failure failure)
            {
                return new IcFileResult<IcPhysicalMapCompilationContext>.Failure(failure.Error);
            }
            FirmwareMapGeometry? geometry = ((IcFileResult<FirmwareMapGeometry?>.Success)memory).Value;
            return geometry is null ||
                identity.SourcePath != selection.Ic.SourcePath || identity.BindingId != selection.Binding.Id ||
                identity.LayoutId != selection.Layout.Id || identity.PlanId != selection.Plan.Id ||
                identity.RuleId != selection.Binding.RuleId || identity.NamingId != selection.Naming.Id ||
                identity.MemberId != facts.MemberId || facts.ModeId != selection.Plan.Kind ||
                !SameDynamicGeometry(geometry, facts.ImageMap.Geometry) || facts.ArtifactIdentities.Count != 0
                ? Missing<IcPhysicalMapCompilationContext>(selection, "Context.StaticMap.ExactSource",
                    "static facts must match the exact IC selection and canonical geometry")
                : new IcFileResult<IcPhysicalMapCompilationContext>.Success(new IcPhysicalMapCompilationContext(
                    identity, selection.Plan.Kind, facts.ImageMap.MapId, geometry, [], facts.TopologySelection,
                    topologyRequirement: facts.ImageMap.Applicability.TopologyRequirement,
                    nvtEndFlagResolution: ResolveLayoutNvtEndFlag(selection, facts),
                    resolvedMetadataStructures: facts.ResolvedMetadataStructures,
                    displayName: facts.DisplayName, metadataMap: ExtendDeclaredMetadataMap(
                        selection, facts.ImageMap, identity.MemberId, metadataStructureIds),
                    declaredChipCount: selection.Facts.TryGetValue("ic-count", out IcFactValue? count)
                        ? checked((int)IcRuleSelector.ParseInteger(count)) : null));
        });
    }

    /// <summary>
    /// A declaration in the family map decides, and one that does not resolve stays refused. Without one, only a
    /// search area declared by the IC layout opens the Backup readers.
    /// </summary>
    private static FirmwareNvtEndFlagResolution? ResolveLayoutNvtEndFlag(
        IcRuleSelection selection, FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap facts)
    {
        if (facts.NvtEndFlagResolution.Succeeded || FirmwareNvtEndFlag.IsDeclaredBy(facts.ImageMap))
        {
            return facts.NvtEndFlagResolution;
        }

        FirmwareAddressedRange? area = FirmwareNvtEndFlag.SearchAreaFromStructures(
            IcMetadataProjector.Project(selection.Layout).Structures);
        return area is null ? null : FirmwareNvtEndFlagResolution.Search(area);
    }

    private static FirmwareImageMap ExtendDeclaredMetadataMap(IcRuleSelection selection,
        FirmwareImageMap map, string memberId, IEnumerable<string> declaredIds)
    {
        HashSet<string> existing = [.. map.MetadataSetBindings.SelectMany(static binding => binding.Value.Structures)
            .Select(static structure => structure.StructureId)];
        string[] addedIds = [.. declaredIds.Where(id => !existing.Contains(id)).Distinct(StringComparer.Ordinal)];
        if (addedIds.Length == 0)
        {
            return map;
        }

        IcMetadataProjection projection = IcMetadataProjector.Project(selection.Layout);
        FirmwareMetadataStructure[] structures = [.. addedIds.Select(id =>
            projection.Structures.First(structure => structure.StructureId == id))];
        FirmwareMetadataSet set = new("profile-metadata", structures, map.EvidenceRefs);
        FirmwareMapFactKey key = new(memberId, map.MapId, FirmwareFactKind.MetadataSet, set.MetadataSetId);
        FirmwareMapFactBinding<FirmwareMetadataSet> binding = new(
            FirmwareFactApplicability.FromMap(map.Applicability), new FirmwareFactProvenance(key, set, []));
        return new FirmwareImageMap(map.MapId, map.AddressSpaceId, map.Applicability, map.CoveragePolicy,
            map.RegionSetBindings, [.. map.MetadataSetBindings, binding], map.EvidenceRefs, map.TpReadArea, map.NvtEndFlagRule);
    }
}
