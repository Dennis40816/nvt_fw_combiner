// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;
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
        if (_source.Publication.FindDynamicPublication(identity) is not { } published ||
            identity.WorkflowId is not (ExperienceIds.StandardMerge or ExperienceIds.AbMerge))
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
        if (_source.Publication.ValidateDeclaredAssociation() is { } association)
        {
            return new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused(association);
        }
        IcPublishedRoute row = published.Route;
        CanonicalCapabilityPolicyRoute? policy = _source.Publication.FindPolicy(identity);
        CanonicalDynamicRoute? dynamicPublication = null;
        // An unpinned route is refused by the publication pin gate below, which returns a typed refusal.
        if (policy is not null && IsRuntimeDynamic(row, published.Facts))
        {
            BuiltInFirmwareSourceResult<CanonicalDynamicRoute> publication = _source.Publication.ReadMapBoundDynamicPublication(identity, published);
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
                    identity, published, requestedCapacity, artifacts, slots, explicitMapId, topology, declarationOnly, dynamicPublication,
                    out BuiltInFirmwareSourceRefusal? firstRefusal);
            return candidates.Count != 1
                ? candidates.Count == 0 && firstRefusal is not null
                    ? new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused(firstRefusal)
                    : DynamicFailure<CanonicalCompiledRoute>(candidates.Count == 0
                        ? CompositionPlanningIssueCodes.StandardMergeDpLengthUnsupported : CapabilityCatalogIssueCodes.RouteAmbiguous)
                : MaterializeMapBoundPublication(identity, row, candidates[0], artifacts, declarationOnly,
                dynamicPublication, requestedCapacity, policy);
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
        (IcPublishedRoute Route, IcCatalogRouteFacts Facts) published, long? requestedCapacity, IReadOnlyList<FirmwareArtifactPayload> artifacts,
        IReadOnlyCollection<string>? slots, string? explicitMapId, TopologySelection? topology, bool declarationOnly,
        CanonicalDynamicRoute? dynamicPublication,
        out BuiltInFirmwareSourceRefusal? firstRefusal)
    {
        List<(IcCatalogSelectionDeclaration Declaration, IcRuleSelection Selection,
            FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap Physical)> candidates = [];
        firstRefusal = null;
        BuiltInFirmwareSourceRefusal? requestRefusal = null;
        bool capacityExcluded = false;
        IcPublishedRoute row = published.Route;
        foreach (IcCatalogSelectedFacts facts in published.Facts.Selections)
        {
            IcCatalogSelectionDeclaration declaration = facts.Declaration;
            IcRuleSelection selection = facts.Selection;
            string mapId = DeclaredLayoutMapId(identity, selection);
            if ((identity.WorkflowId == ExperienceIds.AbMerge && !IcBuiltInFirmwarePublication.MatchesDeclaredCommonAbFormat(selection, mapId)) ||
                (explicitMapId is not null && explicitMapId != mapId))
            {
                continue;
            }
            if (requestedCapacity is not null && !SelectsMapByInputsOnly(identity, selection) &&
                requestedCapacity != selection.Layout.Size.Length && selection.Layout.SourceEnvelope is null)
            {
                capacityExcluded = true;
                continue;
            }
            IReadOnlyCollection<string>? selectedSlots = declarationOnly && explicitMapId is not null && slots is null &&
                row.Publication.Selections.Count(candidate => candidate.BindingId == declaration.BindingId &&
                    candidate.LayoutId == declaration.LayoutId) == 1 &&
                identity.WorkflowId == ExperienceIds.StandardMerge && selection.Contract is { } contract
                ? IcContractProjector.ProjectActiveInputSlotIds(selection, contract) : slots;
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
            CompositionIssue[] issues = MapBoundUnknownInputIssues(dynamicPublication, selection, slots);
            if (issues.Length > 0)
            {
                requestRefusal ??= DynamicFailure<CanonicalCompiledRoute>(issues).Refusal;
                continue;
            }
            if (!IcContractProjector.MatchesMapInputSelection(selection, selectedSlots, out string? code))
            {
                requestRefusal ??= DynamicFailure<CanonicalCompiledRoute>(code ?? "profile.v2.plan.input-selection-invalid").Refusal;
                continue;
            }
            candidates.Add((declaration, selection, physical.Require()));
        }
        // V2 resolves the map before admitting slots; exclusions of other declarations cannot hide that refusal.
        firstRefusal = requestRefusal ?? firstRefusal;
        // A map that fits the capacity explains a refusal better than the maps the capacity excluded.
        if (candidates.Count == 0 && capacityExcluded && identity.WorkflowId == ExperienceIds.AbMerge)
        {
            firstRefusal ??= MapCapacityRefusal();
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

    // An AB request whose capacity no declared map covers is refused with the V2 compile issue.
    private static BuiltInFirmwareSourceRefusal MapCapacityRefusal()
    {
        const string code = "profile.v2.compile.map-capacity-unavailable";
        return new(BuiltInFirmwareSourceRefusalKind.CompilationRejected, code)
        {
            CompilationIssues = [new CompositionIssue(code,
                "The selected trusted V2 profile has no canonical image map for the requested capacity.")],
        };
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
        bool declarationOnly, CanonicalDynamicRoute? dynamicPublication, long? requestedCapacity, CanonicalCapabilityPolicyRoute? policy)
    {
        (IcCatalogSelectionDeclaration declaration, IcRuleSelection selection,
            FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap physical) = candidate;
        long? observedTpCount = null;
        if (!declarationOnly && selection.Plan.Traits.IsMapBound &&
            selection.Facts.ContainsKey("ldc-input") && selection.Plan.Steps.Any(static step =>
                step.When.Conditions.Any(static term => term.FactId == "tp-ic-count")))
        {
            CompositionIssue? issue = LdcTpIcCountAdmission.Assess(selection.Plan.Kind, physical, artifacts, out long count);
            if (issue is not null)
            {
                return DynamicFailure<CanonicalCompiledRoute>(issue);
            }
            if (count != 0)
            {
                observedTpCount = count;
                selection = selection with { Facts = selection.Facts.SetItem("tp-ic-count", IcFactValue.Integer(count)) };
            }
        }
        IcRuleCompileRequest request = CreateMapBoundRequest(selection, artifacts, declarationOnly);
        request = AdmitMapBoundSourceCapacity(row, selection, request, requestedCapacity);
        IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)> compiled =
            IcPublishedPlanBinding.CompileMapBound(row, declaration, _source.Catalog.Require(), selection, request);
        if (compiled is IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Failure failure)
        {
            CompositionIssue[] viewIssues = failure.Error.Subject == "profile.v2.plan.invalid-view"
                ? IcContractProjector.SourceEnvelopeViewIssues(selection, request.Inputs)
                : [];
            return viewIssues.Length > 0
                ? new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused(new(
                    BuiltInFirmwareSourceRefusalKind.CompilationRejected, "Dynamic.SourceEnvelope.Views")
                {
                    CompilationIssues = [.. viewIssues],
                })
                : identity.WorkflowId == ExperienceIds.AbMerge &&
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
        IcCompilationIdentity sourceIdentity = _source.Publication.ProjectDynamicPublicationIdentity(identity, selection).Require();
        if (observedTpCount is not null)
        {
            sourceIdentity = sourceIdentity with { ObservedTpCount = observedTpCount };
        }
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
        BuiltInFirmwareSourceResult<MetadataPlanDefinition> metadata = _source.Publication.CreateStaticMetadata(mapIdentity, selection,
            profile with { MetadataPlan = [.. profile.MetadataPlan.Where(entry => entry.MapId == physical.ImageMap.MapId)] },
            context, composition.V2Details.InputContract, binding);
        string fingerprint = dynamicPublication?.CapabilityFingerprint ?? IcBuiltInFirmwarePublication.ComputeMapBoundFingerprint(identity, composition);
        return metadata is BuiltInFirmwareSourceResult<MetadataPlanDefinition>.Refused metadataRefused
            ? new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused(metadataRefused.Refusal)
            : policy is null ? _source.Missing<CanonicalCompiledRoute>("Dynamic.Publication.PolicyPin")
            : new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Available(new(fingerprint,
                declarationOnly && identity.WorkflowId == ExperienceIds.AbMerge
                    ? composition : composition.BindCapabilityFingerprint(fingerprint), metadata.Require()));
    }

    private IcRuleCompileRequest CreateMapBoundRequest(IcRuleSelection selection, IReadOnlyList<FirmwareArtifactPayload> artifacts, bool declarationOnly)
    {
        IcViewContract contract = selection.Contract ?? throw IcBuiltInFirmwarePublication.StaticMissing(selection, "InputContract.Declaration");
        IcRuleCompileRequest declared = IcBuiltInFirmwarePublication.StaticCompileRequest(selection);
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
                return captures.Length > 1 ? throw IcBuiltInFirmwarePublication.StaticMissing(selection, "InputContract.DuplicateCapture")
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
        IEnumerable<string> runs = selection.ActiveIntegritySteps
            .Select(step => step.Run ?? throw IcBuiltInFirmwarePublication.StaticMissing(selection, "MapBound.ProcessorInvocation"))
            .Distinct(StringComparer.Ordinal);
        foreach (string run in runs)
        {
            processors.Add(run, ResolveManifestProcessor(catalog, run, selection));
        }
        return processors.ToImmutable();
    }

    private sealed partial class IcDynamicCompilationAdapter
    {
        public (CompiledComposition? Composition, CompositionIssue? Issue) CompileVendorFooter(
            string routeId, CompiledComposition admitted, VendorFooterIntent intent)
        {
            IcRuleCatalog catalog = SourceOwner._source.Catalog.Require();
            if (catalog.FindPublishedRoute(routeId) is not { } published ||
                published.Route.Publication.Axes is not { WorkflowId: ExperienceIds.StandardMerge } axes ||
                admitted.V2Details.Provenance.Context is not IPhysicalCompilationContext map)
            {
                return (null, new CompositionIssue("profile.ic.vendor-footer.route-not-declared",
                    "The route does not declare a vendor footer."));
            }
            CapabilityRouteIdentity identity = new(axes.IcId, axes.WorkflowId, axes.IcCountVariant, axes.MapVariant);
            IReadOnlyList<string> slots = admitted.Plan.RequiredInputAddressSpaceIds;
            IcRuleSelection[] matches = [.. published.Facts.Selections.Select(static item => item.Selection)
                .Where(item => DeclaredLayoutMapId(identity, item) == map.MapId &&
                    IcContractProjector.MatchesMapInputSelection(item, slots, out _))];
            if (matches is not [IcRuleSelection selection])
            {
                return (null, new CompositionIssue("rule.compile.current-plan-mismatch",
                    "The admitted map and input selection do not identify one published plan."));
            }
            if (admitted.V2Details.Provenance.IcIdentity?.ObservedTpCount is { } count)
            {
                selection = selection with { Facts = selection.Facts.SetItem("tp-ic-count", IcFactValue.Integer(count)) };
            }
            IcRuleCompileRequest declared = IcBuiltInFirmwarePublication.StaticCompileRequest(selection);
            IcRuleCompileRequest request = declared with
            {
                RouteId = routeId,
                FooterIntent = intent,
                Inputs = [.. declared.Inputs.Join(admitted.Plan.AddressSpaces, input => input.BindingId,
                    space => space.AddressSpaceId, (input, space) => input with { Length = space.Length })],
            };
            IcFileResult<CompiledComposition> result = IcContractProjector.CompileVendorFooterHost(
                catalog, selection, request, admitted);
            if (result is IcFileResult<CompiledComposition>.Failure failure)
            {
                IcFileError error = failure.Error;
                return (null, error.CompilationIssues.FirstOrDefault() ??
                    new CompositionIssue(error.Subject ?? "rule.compile.current-plan-mismatch",
                        "The vendor footer could not be compiled against the admitted plan."));
            }
            return (((IcFileResult<CompiledComposition>.Success)result).Value, null);
        }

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
            IcRuleSelection selected = SourceOwner._source.Publication.FindDynamicPublication(identity)!.Value.Facts.Selections[0].Selection;
            return SourceOwner.CompileMapBoundPublication(identity, prerequisite.MapCapacity, [], null,
                DeclaredLayoutMapId(identity, selected), null, declarationOnly: true).Require().MetadataPlan;
        }
    }
}
