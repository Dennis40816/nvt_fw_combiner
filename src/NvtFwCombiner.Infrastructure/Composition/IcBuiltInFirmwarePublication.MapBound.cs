// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwarePublication
{
    /// <summary>Projects the complete declared map-bound capability.</summary>
    internal BuiltInFirmwareSourceResult<CanonicalDynamicRoute> ReadMapBoundDynamicPublication(
        CapabilityRouteIdentity identity, (IcPublishedRoute Route, IcCatalogRouteFacts Facts) published)
    {
        IcPublishedRoute row = published.Route;
        BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition> family = ReadMapBoundFamily(row);
        if (family is BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(refused.Refusal);
        }
        IcRuleSelection[] selections = [.. published.Facts.Selections.Select(static facts => facts.Selection)];
        BuiltInFirmwareSourceResult<IcCompilationIdentity> source = ProjectDynamicPublicationIdentity(identity, selections[0]);
        return source is BuiltInFirmwareSourceResult<IcCompilationIdentity>.Refused sourceRefused
            ? new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(sourceRefused.Refusal)
            : ProjectMapBoundPublication(identity, row.Profiles[0], selections, family.Require(),
                source.Require().Receipt.UnitH3);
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
    /// <summary>Projects the closed map set and its shared input and topology contract.</summary>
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
        if (selections.Any(selection => selection.Plan.Kind != identity.WorkflowId ||
            selection.Ic.SourcePath != selections[0].Ic.SourcePath || selection.Contract is null ||
            !selection.Ic.IcIds.Contains(identity.IcId, StringComparer.Ordinal) ||
            !selection.Binding.IcRefs.Contains(identity.IcId, StringComparer.Ordinal) ||
            !MatchesMapBoundDeclaration(identity, selection, profile, maps)) ||
            selections.Any(selection => selections.Any(other => !SameMapBoundGroups(selection, other))))
        {
            return Missing<CanonicalDynamicRoute>("Dynamic.MapBound.SelectionBindings");
        }
        TopologyRequirement[] requirements = [.. maps.Select(static map => map.Applicability.TopologyRequirement).Distinct()];
        if (requirements.Length != 1)
        {
            return Missing<CanonicalDynamicRoute>("Dynamic.MapBound.MixedTopology");
        }
        TopologySelection? topology = HeadlessRouteSelection.CreateTopologySelection(requirements[0], maps[0].MapId);
        if (FindCoveringMapBoundSelection(selections)?.Contract is not { } fullest)
        {
            return Missing<CanonicalDynamicRoute>("Dynamic.MapBound.SelectionBindings");
        }
        CanonicalCapabilityCompilationContract compilation = new(profile.ProfileId, profile.ProfileVersion, unitHash,
            selectedMaps, CapabilityDefinitionFingerprint.MapBoundCompilerSemanticId,
            fullest.Groups.SelectMany(static group => group.Definition.MemberSlotIds),
            unofferedSelectionGroupMemberSlotIds: UnofferedGroupMembers(fullest, selections));
        return PublishDynamicContract(identity, compilation, topology: identity.WorkflowId == ExperienceIds.AbMerge && topology is not null
            ? AbMergeTopologyChoiceProjection.FromSelection(topology) : null);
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

    private static IcRuleSelection? FindCoveringMapBoundSelection(IReadOnlyList<IcRuleSelection> selections)
    {
        return selections.Where(candidate => candidate.Contract is { } contract && selections.All(selection =>
                selection.Contract is { } other &&
                other.Inputs.All(input => contract.Inputs.Any(member => member.SlotId == input.SlotId &&
                    member.Role == input.Role && member.ArtifactClass == input.ArtifactClass)) &&
                other.Bindings.All(binding => contract.Bindings.Any(member => member.SourceInput == binding.SourceInput &&
                    member.Definition.SlotId == binding.Definition.SlotId &&
                    member.Definition.AddressSpaceId == binding.Definition.AddressSpaceId &&
                    member.Definition.InstancePolicy == binding.Definition.InstancePolicy)) &&
                other.Groups.All(group => contract.Groups.Any(member => member.Definition.GroupId == group.Definition.GroupId))))
            .OrderBy(static selection => selection.Contract!.Id, StringComparer.Ordinal).FirstOrDefault();
    }

    // The caller compares every ordered pair, so neither missing groups nor shared definitions depend on route order.
    private static bool SameMapBoundGroups(IcRuleSelection first, IcRuleSelection next)
    {
        return first.Contract!.Groups.All(group =>
            next.Contract!.Groups.FirstOrDefault(item => item.Definition.GroupId == group.Definition.GroupId) is { } candidate
                ? candidate.Definition.MinimumSelected == group.Definition.MinimumSelected &&
                    candidate.Definition.MaximumSelected == group.Definition.MaximumSelected &&
                    candidate.Definition.MemberSlotIds.SequenceEqual(group.Definition.MemberSlotIds, StringComparer.Ordinal)
                : group.Definition.MinimumSelected == 0 &&
                    group.Definition.MemberSlotIds.All(id => IcContractProjector.IsNotAnInput(next, id)));
    }

    /// <summary>Projects AB authoring bindings from an already published declaration.</summary>
    internal BuiltInFirmwareSourceResult<CanonicalAbAuthoringDefinition> ReadAbAuthoringDefinition(
        CapabilityRouteIdentity identity, CanonicalDynamicRoute publication)
    {
        if (identity.WorkflowId != ExperienceIds.AbMerge || FindDynamicPublication(identity) is not { } published)
        {
            return Missing<CanonicalAbAuthoringDefinition>("Dynamic.AbAuthoring.ExactRoute");
        }
        IcPublishedRoute row = published.Route;
        BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition> family = ReadMapBoundFamily(row);
        if (family is BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition>.Refused familyRefused)
        {
            return new BuiltInFirmwareSourceResult<CanonicalAbAuthoringDefinition>.Refused(familyRefused.Refusal);
        }
        IcRuleSelection[] selections = [.. published.Facts.Selections.Select(static facts => facts.Selection)];
        IcRuleSelection covering = FindCoveringMapBoundSelection(selections) ??
            throw new InvalidOperationException("Published map-bound inputs are required.");
        IcViewContract contract = covering.Contract!;
        IcFileResult<CompiledOutputNamingRequirement> naming = IcContractProjector.ProjectAbTpFirmwareNaming(_catalog, covering);
        if (naming is not IcFileResult<CompiledOutputNamingRequirement>.Success tpFirmwareNaming)
        {
            return Missing<CanonicalAbAuthoringDefinition>("Dynamic.AbAuthoring.TpFirmwareNaming");
        }
        if (contract.Bindings.Length != contract.Inputs.Length || contract.Bindings.Any(static binding =>
            binding.Definition.InstancePolicy != CompiledInputInstancePolicy.Singleton))
        {
            return Missing<CanonicalAbAuthoringDefinition>("Dynamic.AbAuthoring.SingletonBindings");
        }
        CanonicalCapabilityCompilationContract compiled = publication.CompilationContract;
        string[] unofferedMembers = UnofferedGroupMembers(contract, selections);
        List<CompiledAuthoringInputBinding> bindings = [];
        foreach (CompositionInputSlotDefinition input in contract.Inputs.Where(input => !unofferedMembers.Contains(input.SlotId, StringComparer.Ordinal)))
        {
            IcInputBinding[] spaces = [.. contract.Bindings.Where(binding => binding.Definition.SlotId == input.SlotId)];
            if (spaces is not [IcInputBinding space])
            {
                return Missing<CanonicalAbAuthoringDefinition>("Dynamic.AbAuthoring.SingletonBindings");
            }
            bindings.Add(new CompiledAuthoringInputBinding(input.SlotId, space.Definition.AddressSpaceId, input.Role));
        }
        FirmwareFamilyResolutionDefinition owner = family.Require();
        CompiledAuthoringInputBinding? tpA = null;
        CompiledAuthoringInputBinding? tpB = null;
        if (owner.AbFormatPolicy is { } format)
        {
            tpA = ResolveAbPrimary(format.PrimaryBindings.TpAStructureId, row.Profiles[0], bindings);
            tpB = ResolveAbPrimary(format.PrimaryBindings.TpBStructureId, row.Profiles[0], bindings);
        }
        try
        {
            return new BuiltInFirmwareSourceResult<CanonicalAbAuthoringDefinition>.Available(new(compiled.ProfileId,
                compiled.ProfileVersion, compiled.TrustedDefinitionSha256, owner, bindings, tpA, tpB,
                compiled.SemanticBindingIds.Except(unofferedMembers, StringComparer.Ordinal), unofferedMembers,
                tpFirmwareNaming.Value)
            {
                EventBufferFormatEnabled = Features.IsEnabled(identity.IcId, FeatureScope.Plan, "NfcEventBufferFormat"),
            });
        }
        catch (ArgumentException)
        {
            return Missing<CanonicalAbAuthoringDefinition>("Dynamic.AbAuthoring.Declaration");
        }
    }

    // Public selections declare the offered combinations; a contract slot alone does not offer an input.
    private static string[] UnofferedGroupMembers(IcViewContract contract, IReadOnlyList<IcRuleSelection> selections)
    {
        return [.. contract.Groups.SelectMany(static group => group.Definition.MemberSlotIds)
            .Except(selections.SelectMany(static selection =>
                IcContractProjector.ProjectActiveInputSlotIds(selection, selection.Contract!)), StringComparer.Ordinal)];
    }

    private static CompiledAuthoringInputBinding? ResolveAbPrimary(string structureId, IcPublishedProfile profile,
        List<CompiledAuthoringInputBinding> bindings)
    {
        string[] spaces = [.. profile.MetadataPlan.Where(entry => entry.StructureId == structureId)
            .Select(static entry => entry.SpaceId).OfType<string>().Distinct(StringComparer.Ordinal)];
        CompiledAuthoringInputBinding[] matches = [.. bindings.Where(binding => spaces.Contains(binding.AddressSpaceId, StringComparer.Ordinal))];
        return matches is [CompiledAuthoringInputBinding match] ? match : null;
    }
}
