// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareRouteCompilation
{
    internal BuiltInFirmwareSourceResult<CanonicalCompiledRoute> CompileMapBoundPublication(CapabilityRouteIdentity identity,
        long? requestedCapacity, IReadOnlyList<FirmwareArtifactPayload> artifacts, IReadOnlyCollection<string>? slots,
        string? explicitMapId, TopologySelection? topology, bool declarationOnly = false)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(artifacts);
        if (_source.Catalog is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused(refused.Refusal);
        }
        IcPublishedRoute? row = _source.FindDynamicPublication(identity);
        if (row is null || identity.WorkflowId is not (ExperienceIds.StandardMerge or ExperienceIds.AbMerge))
        {
            return DynamicFailure<CanonicalCompiledRoute>(CapabilityCatalogIssueCodes.RouteUnavailable);
        }
        if (topology is not null && identity.WorkflowId != ExperienceIds.AbMerge)
        {
            return DynamicFailure<CanonicalCompiledRoute>("profile.v2.builtin.topology-not-admitted");
        }
        if (explicitMapId is not null && !declarationOnly)
        {
            BuiltInFirmwareSourceResult<CanonicalMapSelectionPrerequisite?> prerequisite = ReadDynamicMapPrerequisite(identity.IcId, identity.WorkflowId);
            if (prerequisite is BuiltInFirmwareSourceResult<CanonicalMapSelectionPrerequisite?>.Refused prerequisiteRefused)
            {
                return new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused(prerequisiteRefused.Refusal);
            }
            if (prerequisite.Require() is null)
            {
                return DynamicFailure<CanonicalCompiledRoute>(CapabilityCatalogIssueCodes.RouteUnavailable);
            }
        }
        CanonicalDynamicRoute? dynamicPublication = null;
        // An unpinned route is refused by the publication pin gate below, which returns a typed refusal.
        if (_source.Policy.Routes.Any(route => route.Identity == identity) && IsRuntimeDynamic(identity))
        {
            BuiltInFirmwareSourceResult<CanonicalDynamicRoute> publication = _source.ReadDynamicRoute(identity);
            if (publication is BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused publicationRefused)
            {
                return new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused(publicationRefused.Refusal);
            }
            dynamicPublication = publication.Require();
        }
        try
        {
            List<(IcCatalogSelectionDeclaration Declaration, IcRuleSelection Selection,
                FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap Physical)> candidates = SelectMapBoundCandidates(
                    identity, row, requestedCapacity, artifacts, slots, explicitMapId, topology, declarationOnly,
                    out BuiltInFirmwareSourceRefusal? firstRefusal);
            if (candidates.Count != 1)
            {
                return candidates.Count == 0 && firstRefusal is not null
                    ? new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused(firstRefusal)
                    : DynamicFailure<CanonicalCompiledRoute>(candidates.Count == 0
                        ? CompositionPlanningIssueCodes.StandardMergeDpLengthUnsupported : CapabilityCatalogIssueCodes.RouteAmbiguous);
            }
            BuiltInFirmwareSourceResult<CanonicalCompiledRoute> publication =
                MaterializeMapBoundPublication(identity, row, candidates[0], artifacts, declarationOnly, dynamicPublication);
            return publication;
        }
        catch (IcBindingException exception)
        {
            return DynamicFailure<CanonicalCompiledRoute>(exception.Error);
        }
        catch (ArgumentException)
        {
            return DynamicFailure<CanonicalCompiledRoute>("profile.v2.compile.map-selection-invalid");
        }
        catch (OverflowException)
        {
            return DynamicFailure<CanonicalCompiledRoute>("profile.v2.compile.map-selection-invalid");
        }
    }

    private List<(IcCatalogSelectionDeclaration Declaration, IcRuleSelection Selection,
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap Physical)> SelectMapBoundCandidates(CapabilityRouteIdentity identity,
        IcPublishedRoute row, long? requestedCapacity, IReadOnlyList<FirmwareArtifactPayload> artifacts,
        IReadOnlyCollection<string>? slots, string? explicitMapId, TopologySelection? topology, bool declarationOnly,
        out BuiltInFirmwareSourceRefusal? firstRefusal)
    {
        List<(IcCatalogSelectionDeclaration Declaration, IcRuleSelection Selection,
            FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap Physical)> candidates = [];
        firstRefusal = null;
        foreach (IcCatalogSelectionDeclaration declaration in row.Publication.Selections)
        {
            BuiltInFirmwareSourceResult<IcRuleSelection> selected = SelectDynamicDeclaration(identity, declaration, declaration.Facts);
            if (selected is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused selectionRefused)
            {
                firstRefusal ??= selectionRefused.Refusal;
                continue;
            }
            IcRuleSelection selection = selected.Require();
            string mapId = DeclaredLayoutMapId(identity, selection);
            if ((identity.WorkflowId == ExperienceIds.AbMerge && !IcBuiltInFirmwareSource.MatchesDeclaredCommonAbFormat(selection, mapId)) ||
                (explicitMapId is not null && explicitMapId != mapId) ||
                (requestedCapacity is not null && !SelectsMapByInputsOnly(identity, selection) &&
                 requestedCapacity != selection.Layout.Size.Length && selection.Layout.SourceEnvelope is null))
            {
                continue;
            }
            IReadOnlyCollection<string>? selectedSlots = declarationOnly && explicitMapId is not null && slots is null &&
                identity.WorkflowId == ExperienceIds.StandardMerge && selection.Contract is { } contract
                ? IcContractProjector.ProjectActiveInputSlotIds(selection, contract) : slots;
            if (!IcContractProjector.MatchesMapInputSelection(selection, selectedSlots, out string? code))
            {
                firstRefusal ??= DynamicFailure<CanonicalCompiledRoute>(code ?? "profile.v2.plan.input-selection-invalid").Refusal;
                continue;
            }
            IcMetadataViewSource[] sources = [.. row.Profiles.Where(static profile => !profile.MetadataPlan.IsDefault)
                .SelectMany(static profile => profile.MetadataPlan).Where(entry => entry.MapId == mapId)
                .Select(static entry => entry.Source).OfType<IcMetadataViewSource>().Distinct()];
            if (sources.Length > 1 || (identity.WorkflowId == ExperienceIds.StandardMerge && sources.Length == 0))
            {
                firstRefusal ??= _source.Missing<CanonicalCompiledRoute>("Dynamic.Physical.ExactDeclaredMapSource").Refusal;
                continue;
            }
            CapabilityRouteIdentity mapIdentity = new(identity.IcId, identity.WorkflowId, identity.IcCountVariant, mapId);
            BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap> physical =
                ReadDynamicPhysicalFacts(mapIdentity, selection, artifacts, topology, declarationOnly,
                    exactMapSelection: explicitMapId is not null, declaredSource: sources.FirstOrDefault());
            if (physical is BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>.Refused physicalRefused)
            {
                firstRefusal ??= physicalRefused.Refusal;
                continue;
            }
            candidates.Add((declaration, selection, physical.Require()));
        }
        if (candidates.Count > 1 &&
            candidates.All(static candidate => candidate.Selection.Contract is { Groups.IsEmpty: false }) &&
            (requestedCapacity is null || identity.WorkflowId == ExperienceIds.StandardMerge))
        {
            string smallestMap = candidates.OrderBy(static candidate => candidate.Physical.CapacityBytes)
                .ThenBy(static candidate => candidate.Physical.ImageMap.MapId, StringComparer.Ordinal)
                .First().Physical.ImageMap.MapId;
            _ = candidates.RemoveAll(candidate => candidate.Physical.ImageMap.MapId != smallestMap);
        }
        return candidates;
    }

    // V2 ignores the DP length of a Standard Merge with an optional input group.
    // The selected inputs alone choose the map, and the smallest applicable map wins.
    private static bool SelectsMapByInputsOnly(CapabilityRouteIdentity identity, IcRuleSelection selection)
    {
        return identity.WorkflowId == ExperienceIds.StandardMerge && selection.Contract is { Groups.IsEmpty: false };
    }

    private BuiltInFirmwareSourceResult<CanonicalCompiledRoute> MaterializeMapBoundPublication(CapabilityRouteIdentity identity,
        IcPublishedRoute row, (IcCatalogSelectionDeclaration Declaration, IcRuleSelection Selection,
            FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap Physical) candidate, IReadOnlyList<FirmwareArtifactPayload> artifacts,
        bool declarationOnly, CanonicalDynamicRoute? dynamicPublication)
    {
        (IcCatalogSelectionDeclaration declaration, IcRuleSelection selection,
            FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap physical) = candidate;
        IcRuleCompileRequest request = CreateMapBoundRequest(selection, artifacts, declarationOnly);
        IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)> compiled =
            IcPublishedPlanBinding.CompileMapBound(row, declaration, _source.Catalog.Require(), selection, request);
        if (compiled is IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Failure failure)
        {
            return identity.WorkflowId == ExperienceIds.AbMerge &&
                failure.Error.Subject is "profile.v2.plan.invalid-view" or CompositionIssueCodes.InputAddressSpaceLengthMismatch
                ? DynamicFailure<CanonicalCompiledRoute>(failure.Error.Subject)
                : DynamicFailure<CanonicalCompiledRoute>(failure.Error);
        }
        (IcCompiledRulePlan plan, IcPublishedPlanAdmission admission) =
            ((IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Success)compiled).Value;
        if (admission.Binding is not { } binding)
        {
            return new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused(new(
                BuiltInFirmwareSourceRefusalKind.CompilationRejected, "Dynamic.CanonicalPlanBinding")
            {
                PlanBindingRefusal = admission.Refusal,
            });
        }
        if (row.Profiles is not [IcPublishedProfile profile])
        {
            return _source.Missing<CanonicalCompiledRoute>("Dynamic.MapBound.ExactProfile");
        }
        IcCompilationIdentity sourceIdentity = _source.ProjectDynamicPublicationIdentity(identity, selection).Require();
        IcFileResult<CompiledComposition> projected = IcContractProjector.ProjectDynamicComposition(_source.Catalog.Require(),
            selection, plan, sourceIdentity, profile, physical.ImageMap.MapId, request.Inputs, physical.TopologySelection,
            [.. physical.ArtifactIdentities], physical);
        if (projected is IcFileResult<CompiledComposition>.Failure projectionFailure)
        {
            return DynamicFailure<CanonicalCompiledRoute>(projectionFailure.Error);
        }
        CompiledComposition composition = ((IcFileResult<CompiledComposition>.Success)projected).Value;
        IcPhysicalMapCompilationContext context = (IcPhysicalMapCompilationContext)composition.V2Details.Provenance.Context;
        CapabilityRouteIdentity mapIdentity = new(identity.IcId, identity.WorkflowId, identity.IcCountVariant, physical.ImageMap.MapId);
        BuiltInFirmwareSourceResult<MetadataPlanDefinition> metadata = _source.CreateStaticMetadata(mapIdentity, selection,
            profile with { MetadataPlan = [.. profile.MetadataPlan.Where(entry => entry.MapId == physical.ImageMap.MapId)] },
            context, composition.V2Details.InputContract, binding);
        CanonicalCapabilityPolicyRoute? policy = _source.Policy.Routes.FirstOrDefault(route => route.Identity == identity);
        string fingerprint = dynamicPublication?.CapabilityFingerprint ?? IcBuiltInFirmwareSource.ComputeMapBoundFingerprint(identity, composition);
        return metadata is BuiltInFirmwareSourceResult<MetadataPlanDefinition>.Refused metadataRefused
            ? new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused(metadataRefused.Refusal)
            : policy is null ? _source.Missing<CanonicalCompiledRoute>("Dynamic.Publication.PolicyPin")
            : new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Available(new(fingerprint,
                declarationOnly && identity.WorkflowId == ExperienceIds.AbMerge
                    ? composition : composition.BindCapabilityFingerprint(fingerprint), metadata.Require()));
    }

    private IcRuleCompileRequest CreateMapBoundRequest(IcRuleSelection selection, IReadOnlyList<FirmwareArtifactPayload> artifacts, bool declarationOnly)
    {
        IcViewContract contract = selection.Contract ?? throw IcBuiltInFirmwareSource.StaticMissing(selection, "InputContract.Declaration");
        IcRuleCompileRequest declared = IcBuiltInFirmwareSource.StaticCompileRequest(selection);
        HashSet<string> active = IcContractProjector.ProjectActiveInputSlotIds(selection, contract);
        return declared with
        {
            Processors = ResolveMapBoundProcessors(_source.Catalog.Require(), selection),
            Inputs = [.. declared.Inputs.Where(input => contract.Bindings.Any(binding =>
                binding.SourceInput == input.SlotId && active.Contains(binding.Definition.SlotId))).Select(input =>
            {
                IcInputBinding binding = contract.Bindings.First(item => item.SourceInput == input.SlotId);
                FirmwareArtifactPayload[] captures = [.. artifacts.Where(artifact =>
                    artifact.ArtifactId == binding.Definition.SlotId || artifact.ArtifactId == input.BindingId)];
                return captures.Length > 1 ? throw IcBuiltInFirmwareSource.StaticMissing(selection, "InputContract.DuplicateCapture")
                    : captures is [FirmwareArtifactPayload capture] ? input with { Length = capture.LengthBytes }
                    : declarationOnly && selection.Layout.SourceEnvelope is { } envelope && envelope.Binding.SourceSlotId == input.SlotId &&
                        selection.Layout.Size.Length is { } capacity ? input with { Length = capacity } : input;
            })],
        };
    }

    internal static string DeclaredLayoutMapId(CapabilityRouteIdentity identity, IcRuleSelection selection)
    {
        return selection.Layout.ReadViewId is { } view && selection.Ic.ReadViews.TryGetValue(view, out IcReadView? readView)
            ? readView.MapId : selection.Layout.SourceEnvelope?.Binding.LayoutTemplateMapId ?? identity.MapVariant;
    }

    internal BuiltInFirmwareSourceResult<CanonicalMapSelectionPrerequisite?> ReadDynamicMapPrerequisite(string icId, string workflowId)
    {
        if (workflowId != ExperienceIds.StandardMerge)
        {
            return new BuiltInFirmwareSourceResult<CanonicalMapSelectionPrerequisite?>.Available(null);
        }
        BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>> families = _source.ReadMetadataFamilies();
        if (families is BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CanonicalMapSelectionPrerequisite?>.Refused(refused.Refusal);
        }
        IcMetadataViewSource[] sources = [.. _source.Catalog.Require().PublishedRoutes
            .Where(route => route.Publication.Axes.IcId == icId && route.Publication.Axes.WorkflowId == workflowId)
            .SelectMany(static route => route.Profiles).Where(static profile => !profile.MetadataPlan.IsDefault)
            .SelectMany(static profile => profile.MetadataPlan).Select(static entry => entry.Source)
            .OfType<IcMetadataViewSource>().Distinct()];
        FirmwareFamilyResolutionDefinition[] owners = [.. families.Require().Where(item => sources.Any(source =>
                item.Family.FamilyId == source.FamilyId && item.Family.FamilyVersion == source.FamilyVersion &&
                item.Declaration.SourceContentHash == source.ContentHash))
            .Select(static item => item.Family)
            .Where(family => family.ImageMaps.Any(map => map.Applicability.MemberIds.Contains(icId, StringComparer.Ordinal) &&
                map.Applicability.ModeIds.Contains(workflowId, StringComparer.Ordinal)))
            .DistinctBy(static family => (family.FamilyId, family.FamilyVersion, family.FamilyContentHash))];
        if (owners is not [FirmwareFamilyResolutionDefinition owner])
        {
            return _source.Missing<CanonicalMapSelectionPrerequisite?>("Dynamic.MapSelection.ExactFamily");
        }
        long[] capacities = [.. owner.ImageMaps.Where(map => map.Applicability.MemberIds.Contains(icId, StringComparer.Ordinal) &&
            map.Applicability.ModeIds.Contains(workflowId, StringComparer.Ordinal)).Select(static map => map.CapacityBytes).Distinct()];
        return owner.CommonFirmwareVersionArtifactBindingId is not { } artifact
            ? new BuiltInFirmwareSourceResult<CanonicalMapSelectionPrerequisite?>.Available(null)
            : capacities is [long capacity]
            ? new BuiltInFirmwareSourceResult<CanonicalMapSelectionPrerequisite?>.Available(new(artifact, capacity))
            : _source.Missing<CanonicalMapSelectionPrerequisite?>("Dynamic.MapSelection.DeclaredCapacity");
    }

    internal static ImmutableDictionary<string, IcResolvedProcessor> ResolveMapBoundProcessors(
        IcRuleCatalog catalog, IcRuleSelection selection)
    {
        ImmutableDictionary<string, IcResolvedProcessor>.Builder processors =
            ImmutableDictionary.CreateBuilder<string, IcResolvedProcessor>(StringComparer.Ordinal);
        IEnumerable<string> runs = selection.Plan.Pre.Concat(selection.Plan.Steps).Concat(selection.Plan.Post)
            .Where(step => step.Kind == IcStepKind.Integrity && IcRuleSelector.Matches(step.When, selection.Facts, step.Mark))
            .Select(step => step.Run ?? throw IcBuiltInFirmwareSource.StaticMissing(selection, "MapBound.ProcessorInvocation"))
            .Distinct(StringComparer.Ordinal);
        foreach (string run in runs)
        {
            if (!catalog.Invocations.TryGetValue(run, out IcInvocation? invocation) || invocation is not IcExternalInvocation declaration)
            {
                throw new IcBindingException(new IcFileError(IcFileErrorCode.DanglingReference, selection.Plan.Mark, run));
            }
            ExternalCombinerInvocationProfile[] matches = [.. ExternalCombinerInvocationCatalog.All.Where(
                candidate => candidate.ProcessorId == declaration.InvocationId)];
            if (matches is not [ExternalCombinerInvocationProfile host])
            {
                throw new IcBindingException(new IcFileError(IcFileErrorCode.DanglingReference,
                    declaration.Stage.Mark, "manifest.invocation", declaration.InvocationId));
            }

            // The IC compiler admits the declared tool identity and geometry
            // against this closed host command; package validation stays with the runtime tool registry.
            processors.Add(run, new IcResolvedProcessor(host.ProcessorId, host.ToolBindingId, null, OverlapPolicy.ReplaceExisting)
            {
                ManifestInvocation = new IcResolvedManifestInvocation(host.ProcessorId, host.ToolBindingId,
                    declaration.ToolId, declaration.Tool, host.InputMode, host.ArgumentTemplate),
            });
        }
        return processors.ToImmutable();
    }

    private sealed partial class IcDynamicCompilationAdapter
    {
        public CanonicalMapSelectionPrerequisite? GetMapSelectionPrerequisite(string icId, string workflowId)
        {
            return SourceOwner.ReadDynamicMapPrerequisite(icId, workflowId).Require();
        }

        public MetadataPlanDefinition? GetDeclaredMapMetadataPlan(string icId, string workflowId)
        {
            if (GetMapSelectionPrerequisite(icId, workflowId) is not { } prerequisite)
            {
                return null;
            }
            IcPublishedRoute row = SourceOwner._source.Catalog.Require().PublishedRoutes.First(route =>
                route.Publication.Axes.IcId == icId && route.Publication.Axes.WorkflowId == workflowId);
            CapabilityRouteIdentity identity = new(icId, workflowId, row.Publication.Axes.IcCountVariant, row.Publication.Axes.MapVariant);
            IcRuleSelection selected = SourceOwner.SelectDynamicDeclaration(identity, row.Publication.Selections[0],
                row.Publication.Selections[0].Facts).Require();
            return SourceOwner.CompileMapBoundPublication(identity, prerequisite.MapCapacity, [], null,
                DeclaredLayoutMapId(identity, selected), null, declarationOnly: true).Require().MetadataPlan;
        }
    }
}
