// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    private BuiltInFirmwareSourceResult<CanonicalDynamicRoute> ReadMapBoundDynamicPublication(
        CapabilityRouteIdentity identity, IcPublishedRoute row)
    {
        BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition> family = ReadMapBoundFamily(row);
        if (family is BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(refused.Refusal);
        }
        List<IcRuleSelection> selections = [];
        foreach (IcCatalogSelectionDeclaration declaration in row.Publication.Selections)
        {
            BuiltInFirmwareSourceResult<IcRuleSelection> selected = _compilation.SelectDynamicDeclaration(identity, declaration, declaration.Facts);
            if (selected is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused selectionRefused)
            {
                return new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(selectionRefused.Refusal);
            }
            selections.Add(selected.Require());
        }
        BuiltInFirmwareSourceResult<IcCompilationIdentity> source = ProjectDynamicPublicationIdentity(identity, selections[0]);
        return source is BuiltInFirmwareSourceResult<IcCompilationIdentity>.Refused sourceRefused
            ? new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(sourceRefused.Refusal)
            : ProjectMapBoundPublication(identity, row.Profiles[0], selections, family.Require(), source.Require().UnitH3);
    }

    private BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition> ReadMapBoundFamily(IcPublishedRoute row)
    {
        if (row.Profiles is not [IcPublishedProfile profile] || profile.MetadataPlan.IsDefaultOrEmpty ||
            profile.MetadataPlan[0].Source is not { } source || profile.MetadataPlan.Any(entry => entry.Source != source))
        {
            return Missing<FirmwareFamilyResolutionDefinition>("Dynamic.MapBound.ExactProfileAndSource");
        }
        BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>> families = ReadMetadataFamilies();
        if (families is BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition>.Refused(refused.Refusal);
        }
        IcProjectedMetadataFamily[] owners = [.. RouteDeclaredFamilies(families.Require(), source)];
        return owners is [IcProjectedMetadataFamily owner]
            ? new BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition>.Available(owner.Family)
            : Missing<FirmwareFamilyResolutionDefinition>("Dynamic.MapBound.ExactProfileAndSource");
    }

    // Publication aggregates declarations, not a sample compiled plan. Execution retains plan-pin admission.
    internal BuiltInFirmwareSourceResult<CanonicalDynamicRoute> ProjectMapBoundPublication(CapabilityRouteIdentity identity,
        IcPublishedProfile profile, IReadOnlyList<IcRuleSelection> selections,
        FirmwareFamilyResolutionDefinition family, string unitHash)
    {
        if (selections.Count == 0)
        {
            return Missing<CanonicalDynamicRoute>("Dynamic.MapBound.Selections");
        }
        FirmwareImageMap[] maps = [.. family.ImageMaps.Where(map =>
            map.Applicability.MemberIds.Contains(identity.IcId, StringComparer.Ordinal) &&
            map.Applicability.ModeIds.Contains(identity.WorkflowId, StringComparer.Ordinal) &&
            (family.AbFormatPolicy is null || family.AbFormatPolicy.Variants.Any(variant =>
                variant.MemberId == identity.IcId && variant.MapId == map.MapId)) &&
            HeadlessRouteSelection.TryFormatIcCountVariant(map.Applicability.TopologyRequirement, profile.IcNumberInputMode) == identity.IcCountVariant)];
        // An exact physical axis admits only that map; a declared map-set axis admits the full topology subset.
        if (maps.Any(map => map.MapId == identity.MapVariant))
        {
            maps = [.. maps.Where(map => map.MapId == identity.MapVariant)];
        }
        string[] selectedMaps = [.. selections.Select(selection => IcBuiltInFirmwareRouteCompilation.DeclaredLayoutMapId(identity, selection))
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        string[] metadataMaps = profile.MetadataPlan.IsDefault ? [] : [.. profile.MetadataPlan.Select(static entry => entry.MapId)
            .OfType<string>().Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        if (maps.Length == 0 || !selectedMaps.SequenceEqual(maps.Select(static map => map.MapId).Order(StringComparer.Ordinal), StringComparer.Ordinal) ||
            !selectedMaps.SequenceEqual(metadataMaps, StringComparer.Ordinal))
        {
            return Missing<CanonicalDynamicRoute>("Dynamic.MapBound.ClosedMapSet");
        }
        IcViewContract? first = selections[0].Contract;
        if (first is null || selections.Any(selection => selection.Plan.Kind != identity.WorkflowId ||
            selection.Ic.SourcePath != selections[0].Ic.SourcePath || selection.Contract is not { } contract ||
            !SameMapBoundGroups(first, contract) || !selection.Ic.IcIds.Contains(identity.IcId, StringComparer.Ordinal) ||
            !selection.Binding.IcRefs.Contains(identity.IcId, StringComparer.Ordinal) ||
            !MatchesMapBoundDeclaration(identity, selection, profile, maps)))
        {
            return Missing<CanonicalDynamicRoute>("Dynamic.MapBound.SelectionBindings");
        }
        TopologyRequirement[] requirements = [.. maps.Select(static map => map.Applicability.TopologyRequirement).Distinct()];
        if (requirements.Length != 1)
        {
            return Missing<CanonicalDynamicRoute>("Dynamic.MapBound.MixedTopology");
        }
        TopologySelection? topology = HeadlessRouteSelection.CreateTopologySelection(requirements[0], maps[0].MapId);
        CanonicalCapabilityCompilationContract compilation = new(profile.ProfileId, profile.ProfileVersion, unitHash,
            selectedMaps, CapabilityDefinitionFingerprint.MapBoundCompilerSemanticId,
            first.Groups.SelectMany(static group => group.Definition.MemberSlotIds));
        return PublishDynamicContract(identity, compilation, topology: identity.WorkflowId == ExperienceIds.AbMerge && topology is not null
            ? AbMergeTopologyChoiceProjection.FromSelection(topology) : null);
    }

    private static bool SameMapBoundGroups(IcViewContract first, IcViewContract next)
    {
        return first.Groups.Length == next.Groups.Length && first.Groups.All(group => next.Groups.Any(candidate =>
            candidate.Definition.GroupId == group.Definition.GroupId &&
            candidate.Definition.MinimumSelected == group.Definition.MinimumSelected &&
            candidate.Definition.MaximumSelected == group.Definition.MaximumSelected &&
            candidate.Definition.MemberSlotIds.SequenceEqual(group.Definition.MemberSlotIds, StringComparer.Ordinal)));
    }

    private static bool MatchesMapBoundDeclaration(CapabilityRouteIdentity identity, IcRuleSelection selection,
        IcPublishedProfile profile, FirmwareImageMap[] maps)
    {
        string mapId = IcBuiltInFirmwareRouteCompilation.DeclaredLayoutMapId(identity, selection);
        FirmwareImageMap? map = maps.FirstOrDefault(candidate => candidate.MapId == mapId);
        IcMetadataViewSource? source = profile.MetadataPlan[0].Source;
        return map is not null && selection.Layout.Size.Length == map.CapacityBytes &&
            (selection.Layout.ReadViewId is not { } view || (selection.Ic.ReadViews.TryGetValue(view, out IcReadView? readView) &&
                readView.Source == source));
    }
}
