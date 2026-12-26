using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Authoring;

public sealed partial class AuthoringSessionState
{
    /// <summary>
    /// Begins an explicit selected-file inspection or reload. The transition
    /// advances revision immediately, clears derived state, preserves the
    /// editable draft, and publishes a Checking slot without an accepted stamp.
    /// </summary>
    public AuthoringSlotInspectionStartResult BeginSlotFileInspection(
        string slotDefinitionId,
        string selectedPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(slotDefinitionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(selectedPath);
        AuthoringSlotInspectionBatchStartResult started = BeginSlotFileInspections(
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [slotDefinitionId] = selectedPath,
            });
        return new AuthoringSlotInspectionStartResult(
            started.Snapshot,
            started.Leases.SingleOrDefault(),
            started.Issue);
    }

    internal AuthoringSlotInspectionBatchStartResult BeginCtrlRamInspections(
        AuthoringCapabilityCatalogSnapshot catalog,
        CtrlRamAuthoringDraftState? draft,
        IReadOnlyDictionary<string, string> paths)
    {
        lock (_transitionLock)
        {
            AuthoringSessionTransitionResult activated = Activate(catalog);
            if (!activated.Succeeded)
            {
                return new(activated.Snapshot, [], activated.Issue);
            }

            AuthoringSessionTransitionResult drafted = SetDraft(draft);
            return drafted.Succeeded
                ? BeginSlotFileInspections(paths)
                : new(null, [], drafted.Issue);
        }
    }

    /// <summary>
    /// Begins an atomic selected-file inspection batch. Every slot enters Checking
    /// at one revision so one compiled batch can return mutually current results.
    /// </summary>
    public AuthoringSlotInspectionBatchStartResult BeginSlotFileInspections(
        IReadOnlyDictionary<string, string> selections)
    {
        ArgumentNullException.ThrowIfNull(selections);
        if (selections.Count == 0)
        {
            throw new ArgumentException(
                "At least one selected-file inspection is required.",
                nameof(selections));
        }

        foreach ((string definitionId, string selectedPath) in selections)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(definitionId);
            ArgumentException.ThrowIfNullOrWhiteSpace(selectedPath);
        }

        lock (_transitionLock)
        {
            if (_current is null)
            {
                return InspectionBatchFailure(
                    AuthoringSessionIssueCodes.CatalogUnavailable,
                    "The authoring session is not active.",
                    WorkflowId);
            }

            KeyValuePair<string, string>[] orderedSelections =
            [
                .. selections.OrderBy(static selection => selection.Key, StringComparer.Ordinal),
            ];
            AuthoringSlotState[] slots = [.. _current.Slots];
            AuthoringDraftState? pendingDraft = _current.DraftState;
            foreach ((string definitionId, string selectedPath) in orderedSelections)
            {
                int index = Array.FindIndex(slots, slot => slot.DefinitionId == definitionId);
                if (index < 0)
                {
                    return InspectionBatchFailure(
                        AuthoringSessionIssueCodes.SlotUnavailable,
                        "The selected slot is not part of the active resolved route.",
                        definitionId);
                }

                slots[index] = new AuthoringSlotState(
                    definitionId,
                    selectedPath,
                    fileStamp: null,
                    AuthoringSlotLifecycle.Checking);
                pendingDraft = ClearGeneralDraftStamp(
                    pendingDraft,
                    definitionId,
                    selectedPath);
            }

            ActiveSessionSnapshot snapshot = Advance(_current, slots, pendingDraft, _current.DraftCapabilityFingerprint);
            ReviewedDiscoveryTransition? discoveryTransition = _catalog?.Routes
                .SingleOrDefault(route => StringComparer.Ordinal.Equals(
                    route.Identity.RouteId,
                    snapshot.SelectedRouteId))
                ?.DiscoveryTransition;
            AuthoringSlotInspectionLease[] leases =
            [
                .. orderedSelections.Select(selection => new AuthoringSlotInspectionLease(
                    _sessionIdentity, snapshot.PublicationIdentity, snapshot.ExactCapability,
                    discoveryTransition,
                    selection.Key,
                    selection.Value)),
            ];
            Volatile.Write(ref _current, snapshot);
            return new AuthoringSlotInspectionBatchStartResult(
                snapshot,
                Array.AsReadOnly(leases),
                Issue: null);
        }
    }

    /// <summary>
    /// Atomically accepts one complete compiled inspection batch. Any stale or
    /// incomplete member rejects the whole batch without publishing partial
    /// slot health.
    /// </summary>
    public AuthoringSessionTransitionResult TryCompleteSlotFileInspectionBatch(
        AuthoringCapabilityCatalogSnapshot catalog,
        IReadOnlyCollection<AuthoringSlotInspectionLease> leases,
        IReadOnlyDictionary<string, AuthoringInputSlotStatus> statuses,
        MetadataInspectionSnapshot? metadataInspection = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(leases);
        ArgumentNullException.ThrowIfNull(statuses);
        if (!StringComparer.Ordinal.Equals(catalog.WorkflowId, WorkflowId))
        {
            throw new ArgumentException(
                "An inspection batch can complete only its owning workflow.",
                nameof(catalog));
        }

        lock (_transitionLock)
        {
            AuthoringSlotInspectionLease[] captured = [.. leases];
            if (_current is null || !CoversCheckingSlots(_current, captured, statuses.Count))
            {
                return Failure(
                    AuthoringSessionIssueCodes.StaleInspection,
                    "The inspection batch is empty, incomplete, or no longer current.",
                    WorkflowId);
            }

            AuthoringCapabilityRoute? currentRoute = _catalog?.Routes.SingleOrDefault(route =>
                StringComparer.Ordinal.Equals(route.Identity.RouteId, _current.SelectedRouteId));
            if (currentRoute is null)
            {
                return Failure(
                    AuthoringSessionIssueCodes.StaleInspection,
                    "The current authoring route is no longer part of its catalog publication.",
                    _current.SelectedRouteId);
            }

            if (catalog.ResolutionToken != _current.ResolutionToken)
            {
                return Failure(
                    AuthoringSessionIssueCodes.StaleInspection,
                    "The completed inspection belongs to another catalog publication.",
                    _current.SelectedRouteId);
            }

            AuthoringCapabilityRoute[] routes = catalog.FindRoutes(
                _current.SelectedIc,
                _current.SelectedIcCount);
            if (routes.Length != 1)
            {
                return Failure(
                    AuthoringSessionIssueCodes.RouteUnavailable,
                    "The completed inspection has no unique current authoring route.",
                    _current.SelectedRouteId);
            }

            AuthoringCapabilityRoute route = routes[0];
            CapabilityPublicationIdentity target = CapabilityPublicationIdentity.From(
                route, catalog.ResolutionToken, _current.AuthoringRevision);
            bool samePublication = target == _current.PublicationIdentity &&
                ReferenceEquals(route.ExactCapability, _current.ExactCapability);
            bool reviewedTransition = _current.CompilationFingerprint is null &&
                target.CompilationFingerprint is not null &&
                currentRoute.DiscoveryTransition is { } transition &&
                transition.Matches(route.DiscoveryTransition) &&
                transition.Allows(target.RouteId, target.CapabilityFingerprint) &&
                captured.All(lease => transition.Matches(lease.DiscoveryTransition));
            if ((!samePublication && !reviewedTransition) ||
                captured.Any(lease => !InspectionLeaseMatches(lease, _current)))
            {
                return Failure(
                    AuthoringSessionIssueCodes.StaleInspection,
                    "The completed inspection belongs to older authoring state.",
                    _current.SelectedRouteId);
            }

            foreach (AuthoringSlotInspectionLease lease in captured)
            {
                if (!statuses.TryGetValue(lease.DefinitionId, out AuthoringInputSlotStatus? status) ||
                    status.SlotId != lease.DefinitionId || status.SelectedPathHint != lease.SelectedPath ||
                    status.PublicationIdentity != target ||
                    (target.CompilationFingerprint is null
                        ? status.Readiness != ResolvedChildReadiness.Blocked
                        : !status.IsTerminal))
                {
                    return Failure(
                        AuthoringSessionIssueCodes.StaleInspection,
                        "One inspection member does not match the complete current batch.",
                        lease.DefinitionId);
                }
            }

            return PublishInspectionBatch(catalog, route, _current.AuthoringRevision, _current.DraftState,
                _current.DraftCapabilityFingerprint, statuses, metadataInspection);
        }
    }

    private AuthoringSessionTransitionResult PublishInspectionBatch(
        AuthoringCapabilityCatalogSnapshot catalog,
        AuthoringCapabilityRoute route,
        AuthoringRevision revision,
        AuthoringDraftState? draft,
        string? draftCapabilityFingerprint,
        IReadOnlyDictionary<string, AuthoringInputSlotStatus> statuses,
        MetadataInspectionSnapshot? metadataInspection = null)
    {
        string resultReference = FormattableString.Invariant(
            $"inspection-batch:{revision.Value}:{route.CompilationFingerprint ?? "pre-compilation"}");
        AuthoringInputSlotStatus[] orderedStatuses =
        [
            .. statuses.Values.OrderBy(static status => status.SlotId, StringComparer.Ordinal),
        ];
        AuthoringSlotState[] slots =
        [
            .. route.SlotDefinitions.Select(definition =>
            {
                if (!statuses.TryGetValue(definition.DefinitionId, out AuthoringInputSlotStatus? status))
                {
                    return _current?.Slots.FirstOrDefault(slot => slot.DefinitionId == definition.DefinitionId) ??
                        new AuthoringSlotState(definition.DefinitionId, null, null, AuthoringSlotLifecycle.Empty);
                }

                AuthoringSlotLifecycle lifecycle = status.InspectionLifecycle ?? AuthoringSlotLifecycle.Error;
                string issueId = status.InspectionIssueCode ?? status.SelectionReadiness.IssueCode ??
                    InputSelectionReadinessIssueCodes.SelectionNotApplicable;
                return new AuthoringSlotState(
                    definition.DefinitionId, status.SelectedPathHint, status.FileStamp, lifecycle,
                    lifecycle == AuthoringSlotLifecycle.Error
                        ? new AuthoringSlotIssueReference(AuthoringDerivedResultKind.Inspection, resultReference, issueId)
                        : null);
            }),
        ];
        AuthoringDerivedPublication[] publications = route.CompilationFingerprint is null
            ? []
            : [new AuthoringDerivedPublication(
                AuthoringDerivedResultKind.Inspection, resultReference, route.CompilationFingerprint)];
        FirmwareArtifactPayload[] acceptedArtifacts = CompiledAuthoringWorkflowService.AcceptedArtifacts(orderedStatuses);
        if (metadataInspection is null && route.ExactCapability is { } exact)
        {
            metadataInspection = FirmwareMetadataInspector.Inspect(
                new MetadataInspectionRequest(exact.MetadataPlan, revision.Value, acceptedArtifacts));
        }
        if (metadataInspection is not null &&
            (route.ExactCapability is null ||
                !MetadataInspectionPublicationGate.IsCurrent(
                    metadataInspection, route.ExactCapability.MetadataPlan, revision.Value, acceptedArtifacts)))
        {
            return Failure(
                AuthoringSessionIssueCodes.StaleInspection,
                "The metadata inspection does not match the complete current input batch.",
                _current?.SelectedRouteId);
        }

        IReadOnlyList<InputSelectionMemberReadiness> selectionReadiness = route.ExactCapability is null
            ? _current!.InputSelectionReadiness
            :
            [
                .. InputSelectionReadinessResolver.Resolve(
                    revision, route.ExactCapability.CompiledComposition.V2Details.InputContract.SelectionGroups,
                    orderedStatuses.Select(static status => status.SlotId))
                    .Groups.SelectMany(static group => group.Members),
            ];
        ActiveSessionSnapshot snapshot = CreateSnapshot(
            catalog, route, revision, slots, draft, draftCapabilityFingerprint, publications,
            orderedStatuses, selectionReadiness, metadataInspection);
        _catalog = catalog;
        Volatile.Write(ref _current, snapshot);
        return new AuthoringSessionTransitionResult(snapshot, null);
    }

    private AuthoringSlotInspectionBatchStartResult InspectionBatchFailure(
        string code,
        string message,
        string? subject)
    {
        return new AuthoringSlotInspectionBatchStartResult(
            _current,
            [],
            new AuthoringSessionIssue(code, message, subject));
    }

    private static bool CoversCheckingSlots(
        ActiveSessionSnapshot current, AuthoringSlotInspectionLease[] leases, int statusCount)
    {
        HashSet<string> ids = leases.Select(static lease => lease.DefinitionId).ToHashSet(StringComparer.Ordinal);
        return leases.Length > 0 && leases.Length == statusCount && ids.Count == leases.Length &&
            ids.SetEquals(current.Slots.Where(static slot => slot.Lifecycle == AuthoringSlotLifecycle.Checking)
                .Select(static slot => slot.DefinitionId));
    }

    private bool InspectionLeaseMatches(
        AuthoringSlotInspectionLease lease,
        ActiveSessionSnapshot snapshot)
    {
        return ReferenceEquals(lease.SessionIdentity, _sessionIdentity) &&
            lease.PublicationIdentity == snapshot.PublicationIdentity &&
            snapshot.Slots.Any(slot =>
                StringComparer.Ordinal.Equals(slot.DefinitionId, lease.DefinitionId) &&
                StringComparer.Ordinal.Equals(slot.SelectedPath, lease.SelectedPath) &&
                slot.Lifecycle == AuthoringSlotLifecycle.Checking &&
                slot.FileStamp is null);
    }

    private static AuthoringDraftState? ClearGeneralDraftStamp(
        AuthoringDraftState? draftState,
        string definitionId,
        string selectedPath)
    {
        GeneralMappingDraftState? mappings = GetGeneralMappings(draftState);
        if (mappings is null)
        {
            return draftState;
        }

        GeneralMappingDraftState? updated =
            ReplaceGeneralDraftRowByDefinition(
                mappings,
                definitionId,
                row => row.RebindSelectedFile(selectedPath));
        return updated is null
            ? draftState
            : ReplaceGeneralMappings(draftState!, updated);
    }

    private static GeneralMappingDraftState? GetGeneralMappings(
        AuthoringDraftState? draftState)
    {
        return draftState switch
        {
            GeneralMergeDraftState merge => merge.Mappings,
            _ => null,
        };
    }

    private static GeneralMergeDraftState ReplaceGeneralMappings(
        AuthoringDraftState draftState,
        GeneralMappingDraftState mappings)
    {
        return draftState switch
        {
            GeneralMergeDraftState merge =>
                new GeneralMergeDraftState(
                    merge.OutputInitializer,
                    mappings),
            _ => throw new InvalidOperationException(
                "The draft does not own General mapping rows."),
        };
    }

    private static GeneralMappingDraftState? ReplaceGeneralDraftRowByDefinition(
        GeneralMappingDraftState draft,
        string definitionId,
        Func<GeneralMappingDraftRow, GeneralMappingDraftRow> replace)
    {
        GeneralMappingDraftRow? selected = draft.Rows.SingleOrDefault(row =>
            StringComparer.Ordinal.Equals(row.MappingId, definitionId));
        return selected is null
            ? null
            : new GeneralMappingDraftState(
                draft.Rows.Select(row =>
                    ReferenceEquals(row, selected)
                        ? replace(row)
                        : row));
    }
}
