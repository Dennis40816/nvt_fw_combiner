using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class MergePresentationViewModel
{
    internal AuthoringRevision StandardMergeAuthoringRevision =>
        _standardMergeSession.CurrentSnapshot?.AuthoringRevision ?? new AuthoringRevision(1);

    /// <summary>Drops the accepted session of every mode and what was decided from it.</summary>
    internal void InvalidateAuthoringSessions()
    {
        _standardMergeSession.InvalidateCanonicalPublication();
        _abMergeSession.InvalidateCanonicalPublication();
        InvalidateInspections();
        ClearAbMergeActionReadiness();
        _generalMergeAdmission = null;
        _generalMergeActionReadiness = null;
    }

    /// <summary>Stops inspection of one mode, or of every mode. Only Customized Merge also drops its session.</summary>
    internal void InvalidateInspections(string? mode = null)
    {
        if (mode is null or GeneralMergeMode) { _generalMergeSession.InvalidateCanonicalPublication(); }
        if (mode is null) { InspectionLifecycles.ForEach(static lifecycle => lifecycle.Invalidate()); }
        else { InspectionLifecycles[mode].Invalidate(); }
    }

    internal IReadOnlyDictionary<string, AuthoringSlotInspectionLease>
        BeginStandardMergeSlotInspections(IEnumerable<FirmwareSlotViewModel> slots)
    {
        return BeginInputInspections(_standardMergeSession, slots);
    }

    internal bool TryCompleteStandardMergeInputBatch(
        IReadOnlyList<FirmwareInspectionItemRequest> items,
        IReadOnlyDictionary<string, FirmwareInspectionSnapshot> inspections)
    {
        return TryCompleteInputBatch(_standardMergeSession, items, inspections);
    }

    internal void RefreshStandardMergeAuthoringState()
    {
        if (!IsNormalMergeModeSelected || !HasSelectedIc)
        {
            if (!HasSelectedIc)
            {
                foreach (FirmwareSlotViewModel slot in StandardMergeSlots)
                {
                    slot.ClearSelectionReadiness();
                }
            }
            return;
        }

        _ = ActivateMergeInputs(_standardMergeSession, ResolveStandardMergeAuthoringSnapshot());
    }

    internal void RelocalizeStandardMergeReadiness()
    {
        if (IsNormalMergeModeSelected && _standardMergeSession.CurrentSnapshot is { } snapshot)
        {
            ApplyInputReadiness(_standardMergeSession, snapshot.InputSelectionReadiness);
        }
    }

    private CompiledAuthoringSelectionSnapshot ResolveStandardMergeAuthoringSnapshot()
    {
        if (_preparedStandardMerge is { } prepared && prepared.Ic == SelectedIc)
        {
            _preparedStandardMerge = null;
            return prepared.Snapshot;
        }
        return ResolveStandardMergeAuthoringSnapshotCore(SelectedIc);
    }

    private CompiledAuthoringSelectionSnapshot ResolveStandardMergeAuthoringSnapshotCore(
        string icId)
    {
        return _compositionServices.StandardMergeAuthoring.GetAuthoringSnapshot(
            icId, SelectedInputIds(_standardMergeSession), AcceptedInputStamps(_standardMergeSession),
            StandardMergeAuthoringRevision, _standardMergeSession.CurrentSnapshot);
    }

    private IEnumerable<FirmwareSlotViewModel> InputSlots(AuthoringSessionState session)
    {
        return session.WorkflowId == AbCodeMergeMode ? AbMergeSlots : StandardMergeSlots;
    }

    // AB definitions use logical slot IDs. Standard definitions use address spaces.
    private static string? InputId(AuthoringSessionState session, FirmwareSlotViewModel slot)
    {
        return session.WorkflowId == AbCodeMergeMode ? slot.SlotId : slot.AddressSpaceId;
    }

    private string[] SelectedInputIds(AuthoringSessionState session)
    {
        return [.. InputSlots(session).Where(static slot => slot.HasFile).Select(slot => InputId(session, slot)).OfType<string>()];
    }

    private Dictionary<string, FileStamp> AcceptedInputStamps(AuthoringSessionState session)
    {
        FirmwareSlotViewModel[] candidates = [.. InputSlots(session)];
        return session.CurrentSnapshot?.Slots.Where(slot => slot.FileStamp is not null &&
                candidates.Any(candidate => InputId(session, candidate) == slot.DefinitionId &&
                    candidate.FilePath == slot.SelectedPath))
            .ToDictionary(static slot => slot.DefinitionId, static slot => slot.FileStamp!.Value,
                StringComparer.Ordinal) ?? [];
    }

    private AuthoringSessionTransitionResult ActivateMergeInputs(
        AuthoringSessionState session, CompiledAuthoringSelectionSnapshot projection)
    {
        bool ab = session.WorkflowId == AbCodeMergeMode;
        AuthoringSessionTransitionResult activated = ab
            ? session.Activate(projection.Catalog)
            : session.Activate(projection);
        ApplyInputReadiness(session, projection.Slots);
        if (ab) { ApplyBlockedAbInspections(); }
        SyncInputMembership(session, activated.Snapshot);
        return activated;
    }

    private Dictionary<string, AuthoringSlotInspectionLease> BeginInputInspections(
        AuthoringSessionState session, IEnumerable<FirmwareSlotViewModel> slots)
    {
        ArgumentNullException.ThrowIfNull(slots);
        if (session.WorkflowId != SelectedMergeMode) { return EmptyInspectionLeases(); }

        bool ab = session.WorkflowId == AbCodeMergeMode;
        if (ab) { ClearAbMergeActionReadiness(); }
        AuthoringSessionTransitionResult activated = ActivateMergeInputs(session,
            ab ? ResolveAbMergeAuthoringSnapshot() : ResolveStandardMergeAuthoringSnapshot());
        if (!activated.Succeeded) { return EmptyInspectionLeases(); }

        var members = activated.Snapshot!.Slots.Select(static slot => slot.DefinitionId)
            .ToHashSet(StringComparer.Ordinal);
        var selections = slots
            .Where(slot => slot.FilePath is not null && InputId(session, slot) is { } id && members.Contains(id))
            .ToDictionary(slot => InputId(session, slot)!, static slot => slot.FilePath!, StringComparer.Ordinal);
        if (selections.Count == 0) { return EmptyInspectionLeases(); }

        AuthoringSlotInspectionBatchStartResult started = session.BeginSlotFileInspections(selections);
        return started.Succeeded
            ? started.Leases.ToDictionary(static lease => lease.DefinitionId, StringComparer.Ordinal)
            : EmptyInspectionLeases();
    }

    private bool TryCompleteInputBatch(
        AuthoringSessionState session,
        IReadOnlyList<FirmwareInspectionItemRequest> items,
        IReadOnlyDictionary<string, FirmwareInspectionSnapshot> inspections)
    {
        bool ab = session.WorkflowId == AbCodeMergeMode;
        FirmwareInspectionItemRequest[] selected = [.. items.Where(item =>
            (ab ? item.AbMergeAddressSpaceId : item.StandardMergeAddressSpaceId) is not null)];
        if (selected.Length == 0) { return true; }

        FirmwareInspectionSnapshot[] results = [.. selected.Select(item => inspections[item.SlotId])];
        if (results[0].InputSlotCatalog is not { } catalog ||
            selected.Any(static item => item.InspectionLease is null) ||
            results.Any(static result => result.InputSlotCatalog is null || result.InputSlotStatus is null))
        {
            return false;
        }

        AuthoringSlotInspectionLease[] leases = [.. selected.Select(static item => item.InspectionLease!)];
        Dictionary<string, AuthoringInputSlotStatus> statuses = results.ToDictionary(static result => result.InputSlotStatus!.SlotId,
            static result => result.InputSlotStatus!, StringComparer.Ordinal);
        AuthoringSessionTransitionResult completed = ab
            ? _compositionServices.AbMergeAuthoring.AdoptInspectedBatch(session, catalog, leases, statuses)
            : session.TryCompleteSlotFileInspectionBatch(catalog, leases, statuses);
        if (!completed.Succeeded) { return false; }

        if (ab) { OutputLayout.AcceptInputs(AbCodeMergeMode); }
        SyncInputMembership(session, completed.Snapshot);
        return true;
    }

    private void ApplyInputReadiness(
        AuthoringSessionState session, IReadOnlyList<InputSelectionMemberReadiness> readiness)
    {
        foreach (FirmwareSlotViewModel slot in InputSlots(session))
        {
            InputSelectionMemberReadiness? member = readiness.SingleOrDefault(candidate =>
                StringComparer.Ordinal.Equals(candidate.SlotId, InputId(session, slot)));
            if (member is null)
            {
                slot.ClearSelectionReadiness();
                continue;
            }

            string label = Text.GetDpInputSelectionReadinessLabel(member);
            string detail = Text.GetStandardMergeInputSelectionReadinessDetail(member);
            slot.SetSelectionReadiness(member.Readiness, label, detail,
                Text.GetInputSelectionReadinessAutomationText(label, detail), member.CanSelect);
        }
    }

    private void SyncInputMembership(AuthoringSessionState session, ActiveSessionSnapshot? snapshot)
    {
        var members = (snapshot?.Slots ?? []).Select(static slot => slot.DefinitionId)
            .ToHashSet(StringComparer.Ordinal);
        foreach (FirmwareSlotViewModel slot in InputSlots(session).Where(slot =>
                     InputId(session, slot) is { } id && !members.Contains(id)))
        {
            slot.FilePath = null;
            slot.SetFirmwareFacts([]);
            slot.ClearInputInspection();
        }
    }

    private static Dictionary<string, AuthoringSlotInspectionLease> EmptyInspectionLeases()
    {
        return new Dictionary<string, AuthoringSlotInspectionLease>(StringComparer.Ordinal);
    }
}
