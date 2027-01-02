using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Configuration;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Authoring;

internal sealed partial class AbMergeAuthoringExperience
{
    private sealed record FormatResolution(ResolvedCapabilityRoute DiscoveryRoute,
        CanonicalAbAuthoringDefinition Definition, ResolvedCapability? Capability,
        AbMergeFormatSelection? Format, IReadOnlyList<CompositionIssue> Issues,
        IReadOnlyList<CompiledInputArtifactInspectionFinding>? Findings = null,
        AbMergeTopologyAdmissionResult? Topology = null);

    private (ResolvedCapabilityRoute Route, CanonicalAbAuthoringDefinition Definition) GetAbDeclarations(
        string icId, TopologySelection? topology)
    {
        ResolvedCapabilityRoute[] routes = GetAbRoutes(icId, topology);
        if (routes.Length == 0)
        {
            throw new InvalidOperationException("No current AB declaration matches the selected IC and topology.");
        }
        CanonicalAbAuthoringDefinition? first = null;
        foreach (ResolvedCapabilityRoute route in routes)
        {
            if (!_compiler.TryGetAbAuthoringDefinition(route, out CanonicalAbAuthoringDefinition? next,
                    out IReadOnlyList<CompositionIssue> issues))
            {
                throw new InvalidOperationException(string.Join(" | ", issues.Select(static issue => issue.Message)));
            }
            if (first is not null && !HasEquivalentAbInputs(first, next))
            {
                throw new InvalidOperationException("AB format variants disagree on their trusted input declarations.");
            }
            first ??= next;
        }
        // A deterministic declaration source is not an output-map choice.
        return (routes[0], first!);
    }

    private ResolvedCapabilityRoute[] GetAbRoutes(string icId, TopologySelection? topology)
    {
        string member = IcIdentifier.Normalize(icId);
        return [.. _catalog.GetCurrentSnapshot().DynamicRoutes.Where(route =>
            route.Identity.WorkflowId == ExperienceIds.AbMerge && route.Identity.IcId == member &&
            route.Authoring.Value == CapabilityAuthoringAvailability.Available &&
            AbMergeTopologyChoiceProjection.Matches(route.AbMergeTopologyChoice, topology))
            .OrderBy(static route => route.Identity.RouteId, StringComparer.Ordinal)];
    }

    private static bool HasEquivalentAbInputs(CanonicalAbAuthoringDefinition first, CanonicalAbAuthoringDefinition next)
    {
        return first.Family.FamilyId == next.Family.FamilyId && first.Family.FamilyVersion == next.Family.FamilyVersion &&
            first.Family.FamilyContentHash == next.Family.FamilyContentHash && first.InputBindings.SequenceEqual(next.InputBindings) &&
            first.TpAInputBinding == next.TpAInputBinding && first.TpBInputBinding == next.TpBInputBinding &&
            first.SelectionGroupMemberSlotIds.SequenceEqual(next.SelectionGroupMemberSlotIds, StringComparer.Ordinal) &&
            first.UnofferedAuxiliaryGroupMemberSlotIds.SequenceEqual(next.UnofferedAuxiliaryGroupMemberSlotIds, StringComparer.Ordinal);
    }

    private async ValueTask<FormatResolution> ResolveAbFormatAsync(string icId, TopologySelection? topology,
        IReadOnlyCollection<CompiledAuthoringSelectedInput> captured, AbMergeDpMode dpMode,
        CancellationToken cancellationToken, byte? outputFillByte = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        (ResolvedCapabilityRoute route, CanonicalAbAuthoringDefinition definition) = GetAbDeclarations(icId, topology);
        EventBufferFormatConfigurationState? state = await LoadFormatConfigurationAsync(definition, cancellationToken).ConfigureAwait(false);
        return ResolveCapturedFormat(route, definition, topology, captured, dpMode, state, outputFillByte);
    }

    private async ValueTask<EventBufferFormatConfigurationState?> LoadFormatConfigurationAsync(
        CanonicalAbAuthoringDefinition definition, CancellationToken cancellationToken)
    {
        if (definition.Family.AbFormatPolicy is null || _getConfiguration is null)
        {
            return null;
        }
        IEventBufferFormatConfigurationSession configuration = await _getConfiguration(cancellationToken).ConfigureAwait(false);
        EventBufferFormatConfigurationState state = (await configuration.ReloadAsync(cancellationToken).ConfigureAwait(false)).State;
        cancellationToken.ThrowIfCancellationRequested();
        return state;
    }

    private FormatResolution ResolveCapturedFormat(ResolvedCapabilityRoute declarationRoute,
        CanonicalAbAuthoringDefinition definition, TopologySelection? topology,
        IReadOnlyCollection<CompiledAuthoringSelectedInput> inputs, AbMergeDpMode dpMode,
        EventBufferFormatConfigurationState? state, byte? outputFillByte = null)
    {
        if (!Enum.IsDefined(dpMode)) { throw new ArgumentOutOfRangeException(nameof(dpMode)); }
        CompiledAuthoringSelectedInput[] normalized = CompiledAuthoringWorkflowService.NormalizeSelectedInputs(
            [.. inputs], definition.InputBindings);
        if (normalized.Select(static input => input.SlotId).Distinct(StringComparer.Ordinal).Count() != normalized.Length ||
            normalized.Any(input => !definition.InputBindings.Any(binding => binding.SlotId == input.SlotId) ||
                (dpMode == AbMergeDpMode.Dummy && GetDeclaredAbDpMode([input.SlotId], definition) == AbMergeDpMode.Normal)))
        {
            return new(declarationRoute, definition, null, null,
                [new CompositionIssue(CompositionPlanningIssueCodes.AbFormatInputInvalid, "The selected inputs do not match the declared AB input mode.")]);
        }
        if (!_compiler.TryGetAbAuthoringDefinition(declarationRoute, out CanonicalAbAuthoringDefinition? currentDefinition, out _) ||
            !HasEquivalentAbInputs(definition, currentDefinition))
        {
            return StaleAbPublication(declarationRoute, definition);
        }
        AbMergeFormatSelection? format = null;
        ResolvedCapabilityRoute route = declarationRoute;
        IReadOnlyCollection<string> selectedSlots = [.. definition.SelectionGroupMemberSlotIds.Where(slotId =>
            GetDeclaredAbDpMode([slotId], definition) == AbMergeDpMode.Normal
                ? dpMode == AbMergeDpMode.Normal
                : normalized.Any(input => input.SlotId == slotId))];
        CompiledAuthoringSelectedInput[] nonemptyInputs = [.. normalized.Where(static input => input.Bytes is { Length: > 0 })];
        FirmwareArtifactPayload[] captures = [.. nonemptyInputs
            .Select(input => new FirmwareArtifactPayload(
                definition.InputBindings.First(binding => binding.SlotId == input.SlotId).AddressSpaceId, input.Bytes!.Value.Span))];
        if (definition.Family.AbFormatPolicy is not null)
        {
            // Without the format decision there is no authority to choose a map, so nothing is compiled.
            if (!definition.EventBufferFormatEnabled)
            {
                return new(declarationRoute, definition, null, null, [new CompositionIssue(CompositionPlanningIssueCodes.AbFormatFeatureDisabled,
                    $"NfcEventBufferFormat is off for {declarationRoute.Identity.IcId}: AB Merge cannot select an output map.")]);
            }

            var candidates = new List<CompiledComposition>();
            foreach (ResolvedCapabilityRoute candidate in GetAbRoutes(declarationRoute.Identity.IcId, topology))
            {
                if (candidate.ResolutionToken != declarationRoute.ResolutionToken ||
                    !_compiler.TryGetAbAuthoringDefinition(candidate, out CanonicalAbAuthoringDefinition? candidateDefinition, out _) ||
                    !HasEquivalentAbInputs(definition, candidateDefinition))
                {
                    return StaleAbPublication(declarationRoute, definition);
                }
                DynamicCompilation candidateResult = _compiler.CompilePublishedDynamic(
                    new(candidate.Identity, selectedSlots, topology));
                if (candidateResult.Capability is not { } compiledCandidate)
                {
                    return new(declarationRoute, definition, null, null, candidateResult.Issues);
                }
                candidates.Add(compiledCandidate.CompiledComposition);
            }
            FirmwareBinInspectionArtifact[] artifacts = [.. nonemptyInputs
                .Select(input => new FirmwareBinInspectionArtifact(
                    definition.InputBindings.Single(binding => binding.SlotId == input.SlotId).AddressSpaceId,
                    input.Bytes!.Value))];
            AbMergeFormatAdmissionResult admitted = AbMergeFormatAdmission.Assess(definition.Family,
                declarationRoute.Identity.IcId, state, topology, artifacts, candidates);
            if (!admitted.Succeeded)
            {
                return new(declarationRoute, definition, null, null, admitted.Issues, admitted.Findings);
            }
            format = admitted.Selection!;
            ResolvedCapabilityRoute[] matches = [.. _catalog.GetCurrentSnapshot().DynamicRoutes.Where(candidate =>
                candidate.Identity.WorkflowId == ExperienceIds.AbMerge &&
                candidate.Identity.IcId == declarationRoute.Identity.IcId &&
                candidate.Authoring.Value == CapabilityAuthoringAvailability.Available &&
                candidate.CompilationContract.AllowedMapVariantIds.Contains(format.MapId, StringComparer.Ordinal))];
            if (matches.Length != 1)
            {
                return new(declarationRoute, definition, null, format,
                    [new CompositionIssue(CompositionPlanningIssueCodes.AbFormatRouteUnavailable, "The detected format has no unique current output route.")]);
            }
            route = matches[0];
        }
        if (route.ResolutionToken != declarationRoute.ResolutionToken ||
            !_compiler.TryGetAbAuthoringDefinition(route, out CanonicalAbAuthoringDefinition? targetDefinition, out _) ||
            !HasEquivalentAbInputs(definition, targetDefinition))
        {
            return StaleAbPublication(declarationRoute, definition);
        }
        DynamicCompilationRequest request = new(route.Identity, selectedSlots, topology, outputFillByte);
        (ResolvedCapability? capability, IReadOnlyList<CompositionIssue> issues) = _compiler.CompilePublishedDynamic(request);
        CompiledAuthoringSelectedInput? selectedDp = format is null ? null : normalized.FirstOrDefault(input =>
            definition.InputBindings.Any(binding => binding.SlotId == input.SlotId &&
                binding.AddressSpaceId == CompositionAddressSpaceIds.DpAbInput));
        if (capability is not null && issues.Count == 0 &&
            (captures.Any(static artifact => artifact.ArtifactId == CompositionAddressSpaceIds.LdcInput) ||
                (selectedDp?.Bytes is { } dpBytes && dpBytes.Length != capability.CompiledComposition.Plan.OutputInitialization.Capacity)))
        {
            (capability, issues) = _compiler.CompilePublishedDynamic(request with
            {
                MapCapacity = selectedDp?.Bytes is { } selectedDpBytes ? selectedDpBytes.Length : capability.CompiledComposition.Plan.OutputInitialization.Capacity,
                CapturedArtifacts = captures,
            });
        }
        AbMergeTopologyAdmissionResult? topologyAdmission = null;
        if (capability is not null && issues.Count == 0 && definition.Family.AbFormatPolicy is null &&
            normalized.FirstOrDefault(input => definition.InputBindings.Any(binding => binding.SlotId == input.SlotId &&
                binding.AddressSpaceId == CompositionAddressSpaceIds.TpAInput))?.Bytes is { } tpA &&
            normalized.FirstOrDefault(input => definition.InputBindings.Any(binding => binding.SlotId == input.SlotId &&
                binding.AddressSpaceId == CompositionAddressSpaceIds.TpBInput))?.Bytes is { } tpB)
        {
            topologyAdmission = AbMergeTopologyAdmission.AssessAcceptedPair(capability.CompiledComposition, tpA, tpB, topology);
            issues = topologyAdmission?.Issues ?? [];
        }
        return _catalog.GetCurrentSnapshot().ResolutionToken != declarationRoute.ResolutionToken ||
            (capability is not null && capability.ResolutionToken != declarationRoute.ResolutionToken)
            ? StaleAbPublication(declarationRoute, definition)
            : capability is null || issues.Count != 0
            ? new(declarationRoute, definition, null, format, issues, topologyAdmission?.Findings)
            : format is not null && (capability.CompiledComposition.V2Details.Provenance.Context as IPhysicalCompilationContext)?.MapId != format.MapId
            ? new(declarationRoute, definition, null, format,
                [new CompositionIssue(CompositionPlanningIssueCodes.AbFormatRouteMismatch, "The compiled output differs from the admitted format.")])
            : new(declarationRoute, definition, capability, format, [], Topology: format?.Topology ?? topologyAdmission);
    }

    private static FormatResolution StaleAbPublication(ResolvedCapabilityRoute route, CanonicalAbAuthoringDefinition definition)
    {
        return new(route, definition, null, null,
            [new CompositionIssue(CompositionPlanningIssueCodes.AbFormatPublicationStale, "The AB profile publication changed during format capture. Inspect the inputs again.")]);
    }

    private CompiledAuthoringSelectedInput[] CaptureAbInputs(string icId, IReadOnlyCollection<CompiledAuthoringSelectedInput> inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        bool invalid = inputs.Any(static input => input is null || string.IsNullOrWhiteSpace(input.SlotId) ||
                string.IsNullOrWhiteSpace(input.SelectedPathHint));
        return invalid ? throw new ArgumentException("AB inputs require slot identifiers and explicit paths.", nameof(inputs))
            : [.. inputs.Select(input => (input with
        {
            Bytes = input.Bytes is { } bytes ? new ReadOnlyMemory<byte>(bytes.ToArray()) : (ReadOnlyMemory<byte>?)null,
        }).SplitVendorFooter(_compiler.DynamicCompiler.Value, icId, ExperienceIds.AbMerge))];
    }

    private static CompiledAuthoringSelectionSnapshot DeclarationSelection(ResolvedCapabilityRoute route,
        CanonicalAbAuthoringDefinition definition, IReadOnlyCollection<string> selectedSlotIds,
        AbMergeDpMode dpMode, IReadOnlyList<CompositionIssue>? issues = null)
    {
        CompiledAuthoringInputBinding[] bindings = [.. definition.InputBindings.Where(binding =>
            dpMode != AbMergeDpMode.Dummy || GetDeclaredAbDpMode([binding.SlotId], definition) == AbMergeDpMode.Dummy)];
        return new(AuthoringCapabilityCatalogSnapshot.FromDynamicRoute(route, bindings.Select(static binding => binding.SlotId)),
            [.. bindings.Select(binding => new InputSelectionMemberReadiness(binding.SlotId,
                selectedSlotIds.Contains(binding.SlotId, StringComparer.Ordinal), ResolvedChildReadiness.PendingInput,
                CanSelect: true, Reason: null, NextAction: null,
                IsRequired: !definition.SelectionGroupMemberSlotIds.Contains(binding.SlotId, StringComparer.Ordinal) ||
                    GetDeclaredAbDpMode([binding.SlotId], definition) == AbMergeDpMode.Normal))], bindings, issues ?? []);
    }

    /// <summary>Captures config and bytes before exact compilation; no fallback to a previously accepted format.</summary>
    public async ValueTask<CompiledAuthoringSessionPreparation> PrepareSessionAsync(AuthoringSessionState session,
        string icId, string? topologyToken, IReadOnlyCollection<CompiledAuthoringSelectedInput> inputs,
        AbMergeDpMode dpMode, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        cancellationToken.ThrowIfCancellationRequested();
        CompiledAuthoringSelectedInput[] captured = CaptureAbInputs(icId, inputs);
        TopologySelection? topology = _compiler.ResolveAbMergeTopologySelection(icId, topologyToken);
        FormatResolution resolved = await ResolveAbFormatAsync(icId, topology, captured, dpMode, cancellationToken, session.OutputFillByte).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return PrepareResolvedSession(session, icId, topology, captured, dpMode, resolved);
    }

    private CompiledAuthoringSessionPreparation PrepareResolvedSession(
        AuthoringSessionState session, string icId, TopologySelection? topology,
        CompiledAuthoringSelectedInput[] captured, AbMergeDpMode dpMode, FormatResolution resolved)
    {
        if (resolved.Capability is null)
        {
            CompiledAuthoringSelectionSnapshot selection = DeclarationSelection(resolved.DiscoveryRoute, resolved.Definition,
                [.. captured.Select(static input => input.SlotId)], dpMode, resolved.Issues);
            AuthoringSessionTransitionResult invalidated = session.Activate(selection.Catalog);
            return new(invalidated.Snapshot, selection, null, invalidated.Issue);
        }
        return CreateInspectionService(topology, dpMode, resolved.Capability, resolved)
            .PrepareExactSession(icId, session, captured);
    }

    private CompiledAuthoringWorkflowService CreateInspectionService(TopologySelection? topology, AbMergeDpMode mode,
        ResolvedCapability capability, FormatResolution resolution)
    {
        return new CompiledAuthoringWorkflowService(new AbMergeAuthoringResolver(topology, _compiler, mode, capability))
        {
            TpPair = resolution.Topology is { } pair ? new TpPairInspection(pair, resolution.Format) : null,
        };
    }

    /// <inheritdoc />
    public async ValueTask<CompiledAuthoringSessionPreparation?> ReapplyAcceptedInputsAsync(
        AuthoringSessionState session, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        cancellationToken.ThrowIfCancellationRequested();
        ActiveSessionSnapshot? original = session.CurrentSnapshot;
        ResolvedCapability? accepted = original?.GetAcceptedCapability(AuthoringDerivedResultKind.Inspection);
        if (original is null || (!original.HasCurrentInputInspection &&
            !original.InputSlotStatuses.Any(static status => status.CapturedSource is not null))) { return null; }
        ResolvedCapabilityRoute? sourceRoute = _catalog.ResolveDynamicRoute(original.SelectedRouteId).Route;
        if (original.WorkflowId != ExperienceIds.AbMerge ||
            sourceRoute is null || sourceRoute.ResolutionToken != original.ResolutionToken ||
            sourceRoute.CapabilityFingerprint != original.CapabilityFingerprint ||
            (accepted is not null && _catalog.ResolveCurrentCompilation(accepted.CompiledComposition, accepted) is null))
        {
            throw new InvalidOperationException("AB_FORMAT_SESSION_STALE: The retained AB inputs no longer have current profile authority.");
        }
        TopologySelection? topology = accepted is not null
            ? CapabilityPublicationCoherence.GetAcceptedAbMergeTopologySelection(accepted)
            : sourceRoute.AbMergeTopologyChoice?.Selection;
        (ResolvedCapabilityRoute route, CanonicalAbAuthoringDefinition definition) = GetAbDeclarations(original.SelectedIc, topology);
        if (definition.Family.AbFormatPolicy is null) { return null; }
        AbMergeDpMode mode = GetDeclaredAbDpMode(original.Slots.Select(static slot => slot.DefinitionId), definition);
        CompiledAuthoringSelectedInput[] inputs = accepted is not null
            ? CaptureAcceptedAbInputs(original)
            : CaptureAbInputs(original.SelectedIc, [.. original.InputSlotStatuses.Select(static status =>
                new CompiledAuthoringSelectedInput(status.SlotId, status.SelectedPathHint!, status.CapturedSource?.AcceptedBytes))]);
        CompiledAuthoringSelectionSnapshot declaration = DeclarationSelection(route, definition,
            [.. inputs.Select(static input => input.SlotId)], mode);
        AuthoringSessionTransitionResult begun = session.TryBeginAcceptedInputReinspection(original);
        if (!begun.Succeeded) { return new(begun.Snapshot, declaration, null, begun.Issue); }
        ActiveSessionSnapshot expected = begun.Snapshot!;
        FormatResolution resolution = await ResolveAbFormatAsync(original.SelectedIc, topology, inputs, mode, cancellationToken, session.OutputFillByte).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (resolution.Capability is not { } capability)
        {
            CompiledAuthoringInspectionBatch blocked = InspectResolvedAbInputs(original.SelectedIc,
                new([], inputs, expected.AuthoringRevision, topology, mode), resolution);
            if (accepted is null && _catalog.GetCurrentSnapshot().ResolutionToken == resolution.DiscoveryRoute.ResolutionToken)
            {
                AuthoringSessionTransitionResult refreshed = session.TryRefreshBlockedInputInspection(expected, blocked.Catalog, [.. blocked.Statuses.Values]);
                return new(refreshed.Succeeded ? refreshed.Snapshot : expected,
                    declaration with { Issues = resolution.Issues }, blocked, refreshed.Issue);
            }
            return new(expected, declaration with { Issues = resolution.Issues }, blocked, null);
        }
        CompiledAuthoringInspectionBatch batch = CreateInspectionService(topology, mode, capability, resolution)
            .InspectBatch(original.SelectedIc, expected.AuthoringRevision, inputs, capability);
        var selection = new CompiledAuthoringSelectionSnapshot(batch.Catalog,
            [.. batch.Statuses.Values.Select(static status => status.SelectionReadiness)], declaration.InputBindings, batch.Issues);
        if (batch.Issues.Any(static issue => issue.Severity == CompositionIssueSeverity.Error) ||
            batch.Statuses.Values.Any(static status => status.BlocksBuild))
        {
            return new(expected, selection, batch, new AuthoringSessionIssue(AuthoringSessionIssueCodes.InvalidPublication,
                "The retained inputs do not satisfy the updated AB output contract.", ExperienceIds.AbMerge));
        }
        cancellationToken.ThrowIfCancellationRequested();
        AuthoringSessionTransitionResult adopted = session.TryAdoptExactSlotFileInspectionBatch(expected, batch.Catalog, [.. batch.Statuses.Values]);
        if (adopted.Succeeded && adopted.Snapshot is { } current)
        {
            batch = new(AuthoringCapabilityCatalogSnapshot.FromResolvedCapability(current.ExactCapability!),
                current.InputSlotStatuses.ToDictionary(static status => status.SlotId, StringComparer.Ordinal), batch.Issues, current.MetadataInspection);
            selection = selection with { Catalog = batch.Catalog, Slots = [.. current.InputSlotStatuses.Select(static status => status.SelectionReadiness)] };
        }
        return new(adopted.Snapshot, selection, batch, adopted.Issue)
        {
            AbMergeFacts = adopted.Succeeded
                ? new System.Collections.ObjectModel.ReadOnlyDictionary<string, AbMergeInputFacts>(
                    batch.Statuses.ToDictionary(static pair => pair.Key,
                        pair => ProjectAbInputFacts(pair.Value, resolution), StringComparer.Ordinal))
                : System.Collections.Frozen.FrozenDictionary<string, AbMergeInputFacts>.Empty,
        };
    }
}
