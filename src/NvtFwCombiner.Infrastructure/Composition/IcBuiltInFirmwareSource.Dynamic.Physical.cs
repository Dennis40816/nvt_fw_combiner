// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareRouteCompilation
{
    private static CompositionIssue[] MapBoundUnknownInputIssues(CanonicalDynamicRoute? publication, IcRuleSelection selection,
        IReadOnlyCollection<string>? slots)
    {
        return publication is null || slots is null ? [] : V2CompositionPlanCompiler.UnknownInputSelectionIssues(
            publication.CompilationContract.OfferedSelectionGroupMemberSlotIds
                .Concat(selection.Contract!.Inputs.Select(static input => input.SlotId)
                    .Except(publication.CompilationContract.SemanticBindingIds, StringComparer.Ordinal))
                .ToHashSet(StringComparer.Ordinal),
            slots.ToHashSet(StringComparer.Ordinal));
    }

    private static IcRuleCompileRequest AdmitMapBoundSourceCapacity(IcPublishedRoute row, IcRuleSelection selection,
        IcRuleCompileRequest request, long? requestedCapacity)
    {
        if (selection.Plan.Kind != ExperienceIds.AbMerge || selection.Layout.SourceEnvelope is not { } envelope ||
            selection.Plan.Initial.Length is { FurthestPlacementEnd: true })
        {
            return request;
        }
        long capacity = selection.Layout.Size.Length!.Value;
        long resolutionCapacity = requestedCapacity ?? capacity;
        IcResolvedInput? source = request.Inputs.SingleOrDefault(input => input.SlotId == envelope.Binding.SourceSlotId);
        bool hasExactProfileMap = row.Publication.Selections.Any(declaration =>
            selection.Ic.Layouts[declaration.LayoutId].Size.Length == resolutionCapacity);
        return V2CompositionPreparationService.HasNonstandardBoundSource(envelope.Binding, source?.Length,
            resolutionCapacity, hasExactProfileMap) ? request : request with
            {
                Inputs = [.. request.Inputs.Select(input => input == source ? input with { Length = capacity } : input)],
            };
    }

    internal BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap> ReadDynamicPhysicalFacts(
        CapabilityRouteIdentity identity, IcRuleSelection selection, IReadOnlyList<FirmwareArtifactPayload> artifacts,
        TopologySelection? topology, bool declarationOnly = false, bool exactMapSelection = false, IcMetadataViewSource? declaredSource = null)
    {
        return ReadDynamicPhysicalFacts(identity, selection, artifacts, topology, out _, declarationOnly, exactMapSelection, declaredSource);
    }

    internal BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap> ReadDynamicPhysicalFacts(
        CapabilityRouteIdentity identity, IcRuleSelection selection, IReadOnlyList<FirmwareArtifactPayload> artifacts,
        TopologySelection? topology, out FirmwareMapResolutionResult? mapResolution, bool declarationOnly = false,
        bool exactMapSelection = false, IcMetadataViewSource? declaredSource = null)
    {
        mapResolution = null;
        BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>> projected = _source.ReadMetadataFamilies();
        if (projected is BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>.Refused(refused.Refusal);
        }
        FirmwareFamilyResolutionDefinition[] owners = [.. projected.Require().Where(item =>
                item.Family.ImageMaps.Any(map => map.MapId == identity.MapVariant) &&
                (declaredSource is null || (item.Family.FamilyId == declaredSource.FamilyId &&
                    item.Family.FamilyVersion == declaredSource.FamilyVersion && item.Declaration.SourceContentHash == declaredSource.ContentHash)))
            .Select(static item => item.Family)
            .DistinctBy(static family => (family.FamilyId, family.FamilyVersion, family.FamilyContentHash))];
        if (owners is not [FirmwareFamilyResolutionDefinition owner] || selection.Layout.Size.Length is not { } capacity)
        {
            return _source.Missing<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>("Dynamic.Physical.DeclaredMapOwnerAndCapture");
        }
        if (!declarationOnly && identity.WorkflowId == ExperienceIds.StandardMerge && selection.Layout.SourceEnvelope is not null &&
            owner.CommonFirmwareVersionArtifactBindingId is not null)
        {
            return DynamicFailure<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>("profile.v2.compile.version-source-envelope-not-admitted");
        }
        IcMetadataProjection metadata = IcMetadataProjector.Project(selection.Layout);
        // This reads declaration requirements only. Execution still needs its
        // admitted current plan; unknown integrity is never reclassified here.
        IcFileError? error = metadata.Errors.FirstOrDefault(candidate => !(candidate.Code == IcFileErrorCode.MissingFact &&
            selection.Layout.Integrity.Any(integrity => integrity.Kind == "unknown" && candidate.Subject == "integrity." + integrity.Id)));
        if (error is not null)
        {
            return DynamicFailure<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>(error);
        }
        HashSet<string> required = declarationOnly ? [] : V2CompositionPreparationService.RequiredResolutionStructures(
            metadata.RequiredStructureIds, metadata.Bindings.Select(static binding => binding.StructureId));
        if (declarationOnly)
        {
            FirmwareImageMap map = owner.ImageMaps.First(candidate => candidate.MapId == identity.MapVariant);
            topology ??= HeadlessRouteSelection.CreateTopologySelection(map.Applicability.TopologyRequirement, map.MapId);
        }
        if (identity.WorkflowId is ExperienceIds.StandardMerge or ExperienceIds.AbMerge &&
            TrustedProfileBundleCatalog.MapTopologyAdmissionIssue(
            [owner.ImageMaps.First(map => map.MapId == identity.MapVariant)], topology) is { } topologyIssue)
        {
            return DynamicFailure<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>([topologyIssue]);
        }
        ImmutableHashSet<string> candidates = ImmutableHashSet.Create(StringComparer.Ordinal, identity.MapVariant);
        FirmwareMapResolutionInputs inputs = new(identity.IcId, identity.WorkflowId, capacity, topology, artifacts);
        FirmwareArtifactPayload[] envelopeSources = selection.Layout.SourceEnvelope is { } envelope
            ? [.. artifacts.Where(artifact => artifact.ArtifactId == envelope.Binding.SourceSlotId)] : [];
        if (envelopeSources.Length > 1)
        {
            return DynamicFailure<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>("profile.v2.runtime-reference-replace.resolution-artifact-invalid");
        }
        FirmwareMapResolutionResult result = declarationOnly || exactMapSelection || (envelopeSources is [FirmwareArtifactPayload source] && source.LengthBytes != capacity)
            ? owner.ResolveLayoutTemplateWithinForProfile(inputs, identity.MapVariant, candidates, required)
            : owner.ResolveMapWithinForProfile(inputs, candidates, required);
        mapResolution = result;
        return result.ResolvedMap is { } facts
            ? new BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>.Available(facts)
            : RejectPhysicalMapResolution(identity, result);
    }
}
