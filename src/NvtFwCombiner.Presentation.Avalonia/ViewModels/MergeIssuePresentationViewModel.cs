// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Acquires current owner results and hosts the shared Merge and CtrlRAM Replace issue projection.</summary>
internal sealed partial class MergeIssuePresentationViewModel : ObservableObject
{
    private readonly MergePresentationViewModel? _merge;
    private readonly ReplacePresentationViewModel? _replace;
    private readonly Func<GeneralMergeDraftState?>? _generalDraft;
    private CompositionIssueScopedInput<GeneralAuthoringAdmissionResult>? _general;
    private CompositionIssueScopedInput<CompositionOutputNamePreview>? _naming;
    private (GeneralMergeDraftState Draft, CompositionIssue Issue)? _generalRefusal;

    internal MergeIssuePresentationViewModel(MergePresentationViewModel merge,
        Func<GeneralMergeDraftState?> generalDraft)
    {
        _merge = merge;
        _generalDraft = generalDraft;
        _merge.PropertyChanged += MergeChanged;
        _merge.OutputLayout.PropertyChanged += (_, _) => Refresh();
    }

    internal MergeIssuePresentationViewModel(ReplacePresentationViewModel replace)
    {
        _replace = replace;
        replace.PropertyChanged += MergeChanged;
        replace.OutputLayout.PropertyChanged += (_, _) => Refresh();
    }

    private ActiveSessionSnapshot? CurrentSession => _merge is { } merge ? merge.CurrentIssueSession
        : _replace!.IsCtrlRamReplaceModeSelected ? _replace.CaptureRunContext(_replace.SelectedReplaceMode).AcceptedSession : null;
    private string? SelectedMode => _merge?.SelectedMergeMode ?? _replace?.SelectedReplaceMode;
    public ShellTextResources Text => _merge?.Text ?? _replace!.Text;
    public bool IsBuildAvailable => _merge?.CanBuildMerge ?? _replace!.CanBuildReplace;
    public bool IsCustomized => _merge?.IsGeneralMergeModeSelected == true;
    private IEnumerable<FirmwareSlotViewModel> Slots => _merge is { } merge
        ? merge.IsAbCodeMergeModeSelected ? merge.AbMergeSlots : merge.MergeSlots
        : _replace!.ReplaceSlots.Concat([_replace.ReplaceBaseSlot]).Distinct();

    public MergeIssueProjection Projection { get; } = new();

    internal void AcceptGeneral(ActiveSessionSnapshot? session, GeneralAuthoringAdmissionResult? admission)
    {
        _general = session is not null && admission is not null
            ? new(Identity(session), admission) : null;
    }

    internal void Refresh()
    {
        ActiveSessionSnapshot? session = CurrentSession;
        CompositionIssueScopedInput<IReadOnlyList<CompositionIssue>>? selectedFiles = SelectedFileIssues(session);
        bool compilationFailed = _merge?.IsGeneralMergeModeSelected == false && Slots.Any(static slot =>
            slot.CurrentInspectionProjection?.AuthoringCompilationIssues.Any(static issue =>
                issue.Severity == CompositionIssueSeverity.Error) == true);
        if (compilationFailed || (session is null && _replace?.IsCtrlRamReplaceModeSelected == true))
        {
            // Adopted slot results can be terminal before the batch lifecycle finishes.
            FirmwareSlotViewModel[] inspected = [.. Slots.Where(static slot => !slot.IsInputUnread)];
            CompositionIssue[] refusals = compilationFailed
                ? [.. inspected.SelectMany(static slot =>
                    slot.CurrentInspectionProjection?.AuthoringCompilationIssues ?? [])]
                : [];
            IEnumerable<FirmwareSlotViewModel> Affected(CompositionIssue issue)
            {
                return inspected.Where(slot => slot.InputAuthoringIssues.Contains(issue) ||
                    session?.InputSlotStatuses.Any(status => status.SlotId == slot.SlotId &&
                        status.SelectionReadiness.IssueCode == issue.Code) == true);
            }
            string? selectedTopology = _merge?.GetSelectedAbMergeTopologyToken();
            Projection.PublishFindings(inspected.Select(static slot =>
                (slot.DisplayName, slot.CurrentInspectionProjection)), Text, LocationName,
                compilationFailed ? refusals : null,
                compilationFailed
                    ? issue => Affected(issue).Select(static slot => slot.Title)
                    : null,
                selectedTopology, InputForSpace);
            // A refusal row names its inputs; each finding of an inspected input has its own row.
            MarkListed(slot => slot.IsSemanticStateError && inspected.Contains(slot) &&
                (compilationFailed
                    ? refusals.Any(issue => issue.Severity == CompositionIssueSeverity.Error &&
                        Affected(issue).Contains(slot))
                    : slot.CurrentInspectionProjection is { } inspection &&
                        (inspection.AuthoringCompilationFindings.Any(static finding =>
                            finding.Severity == CompositionIssueSeverity.Error) ||
                        inspection.AuthoringCompilationIssues.Any(static issue =>
                            issue.Severity == CompositionIssueSeverity.Error))));
            OnPropertyChanged(nameof(IsBuildAvailable));
            OnPropertyChanged(nameof(Text));
            return;
        }
        if (_merge?.IsGeneralMergeModeSelected == true && GeneralRefusal(_generalDraft!()) is { } refusal)
        {
            // A refused draft has no session of its own, so its reason is listed like a compilation refusal.
            Projection.PublishFindings([], Text, LocationName, [refusal]);
            OnPropertyChanged(nameof(IsBuildAvailable));
            OnPropertyChanged(nameof(IsCustomized));
            OnPropertyChanged(nameof(Text));
            return;
        }
        if (session is null || session.WorkflowId != SelectedMode ||
            (_merge?.IsGeneralMergeModeSelected == true &&
                (_generalDraft!() is not { } draft || !ReferenceEquals(session.DraftState, draft)) && selectedFiles is null))
        {
            Publish(null);
            return;
        }
        CompositionIssueSnapshotIdentity identity = Identity(session);
        // BuildAvailability's owner validates route, revision and publication before reusing readiness.
        CapabilityActionAvailability availability = _merge?.BuildAvailability ?? _replace!.BuildAvailability;
        if (!ReferenceEquals(session, CurrentSession) || session.WorkflowId != SelectedMode)
        {
            Publish(null);
            return;
        }
        MemoryLayoutSnapshot? layout = (_merge?.OutputLayout ?? _replace!.OutputLayout).Current.Layout;
        if (layout is not null && (layout.WorkflowId != identity.WorkflowId || layout.RouteId != identity.RouteId ||
            layout.AuthoringRevision != identity.Revision || layout.ResolutionToken != identity.Publication))
        {
            layout = null;
        }
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity,
            new(identity, availability),
            [.. session.InputSlotStatuses.Where(status => status.WorkflowId == identity.WorkflowId &&
                status.RouteId == identity.RouteId && status.AuthoringRevision == identity.Revision &&
                status.ResolutionToken == identity.Publication)],
            generalAdmission: _general?.Identity == identity ? _general : null,
            naming: _naming?.Identity == identity ? _naming : null, memoryLayout: layout,
            selectedFileIssues: selectedFiles);
        Publish(snapshot);
    }

    internal ValueTask<(CompositionOutputBundleProposal? Proposal, CompositionRefusal? Refusal)> PrepareConfirmationAsync(
        ICompositionOutputNaming naming, ActiveSessionSnapshot session)
    {
        CompositionOutputPreparation output = naming.ResolveAcceptedOutput(session);
        if (output.Refusal is { } refusal)
        {
            return ValueTask.FromResult<(CompositionOutputBundleProposal? Proposal, CompositionRefusal? Refusal)>((null, refusal));
        }

        _naming = new(Identity(session), output.OutputName);
        Refresh();
        // A finished General run replaces the page draft, so this session may no longer have an issue publication.
        return Projection.Snapshot is { } snapshot
            ? naming.PrepareBundleProposalAsync(session, output, snapshot, CancellationToken.None)
            : naming.PrepareBundleProposalAsync(session, CancellationToken.None);
    }

    private void Publish(CompositionIssueSnapshot? snapshot)
    {
        Projection.Publish(snapshot, Text, LocationName, HexRange,
            _general?.Identity == snapshot?.Identity ? _general?.Value : null, FileName);
        OnPropertyChanged(nameof(Text));
        OnPropertyChanged(nameof(IsBuildAvailable));
        OnPropertyChanged(nameof(IsCustomized));
        // CtrlRAM cards keep their warning reasons; only their errors move to Issues.
        MarkListed(slot => slot.InspectedSlotId is { } id &&
            (_merge is not null || slot.IsSemanticStateError) &&
            MergeIssueProjection.ContainsInputDetail(snapshot, id, slot.IsSemanticStateError));
    }

    /// <summary>Marks the cards whose reason Issues shows; other cards keep their reason.</summary>
    private void MarkListed(Func<FirmwareSlotViewModel, bool> listed)
    {
        foreach (FirmwareSlotViewModel slot in _merge is { } merge
            ? merge.MergeSlots.Concat(merge.AbMergeSlots).Distinct() : Slots)
        {
            slot.IsIssueListed = listed(slot);
            slot.ListedMessage = Projection.MessageForInput(slot.InspectedSlotId ?? slot.SlotId);
        }
    }

    /// <summary>Counts the Issues errors and each input error that Issues does not list.</summary>
    internal static (int Errors, long Listed) CountInputErrors(
        IEnumerable<FirmwareSlotViewModel> slots, IssueListModel? issues)
    {
        long listed = issues?.ErrorCount ?? 0;
        return (checked((int)listed) +
            slots.Count(static slot => slot.IsSemanticStateError && !slot.IsIssueListed), listed);
    }

    /// <summary>True when Issues already names the input that blocks the pending layout.</summary>
    internal static bool ListsBlockedInput(
        MemoryLayoutPendingDisplay? pending, IEnumerable<FirmwareSlotViewModel> slots)
    {
        return pending is { Readiness: MemoryLayoutReadiness.Blocked } &&
            slots.Any(slot => slot.SlotId == pending.SlotId && slot.IsIssueListed);
    }

    private IssueHexRangeViewModel? HexRange(CompositionIssueLocation location)
    {
        if (_merge?.IsGeneralMergeModeSelected == true || location.SlotId is not { } slotId ||
            Projection.Snapshot?.Identity is not { } identity) { return null; }
        FirmwareSlotViewModel? slot = Slots.FirstOrDefault(slot => slot.InspectedSlotId == slotId);
        if (slot?.CurrentInspectionProjection is not { } inspection) { return null; }
        // Application may rebind an inspected batch to the adopted revision; join its current status by the captured file identity.
        AuthoringInputSlotStatus? status = CurrentSession?.InputSlotStatuses.FirstOrDefault(status => status.SlotId == slotId);
        return status is not null && status.FileStamp == inspection.FileStamp &&
            inspection.InputSlotStatus?.FileStamp == inspection.FileStamp && status.AddressSpaceId == location.AddressSpaceId &&
            status.WorkflowId == identity.WorkflowId && status.RouteId == identity.RouteId &&
            status.AuthoringRevision == identity.Revision && status.ResolutionToken == identity.Publication
            ? Projection.HexRange(slot.DisplayName, location, inspection, Text) : null;
    }

    private FirmwareSlotViewModel? FindSlot(string id)
    {
        return Slots.FirstOrDefault(slot => id == slot.SlotId || id == slot.InspectedSlotId ||
            id == slot.AddressSpaceId || id == slot.CompiledSlotId);
    }

    private string? FileName(string id)
    {
        return FindSlot(id)?.DisplayName;
    }

    private (string FileName, FirmwareInspectionSnapshot? Inspection)? InputForSpace(string id)
    {
        return FindSlot(id) is { } slot ? (slot.DisplayName, slot.CurrentInspectionProjection) : null;
    }

    internal string? LocationName(string id)
    {
        return FindSlot(id)?.Title ??
            (_merge?.GeneralMergeMappings.FirstOrDefault(row => row.MappingId == id) is { } mapping
                ? MergeIssueText.Mapping(mapping.Index, Text) : null);
    }

    private void MergeChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MergePresentationViewModel.CanBuildMerge) or
            nameof(MergePresentationViewModel.SelectedMergeMode) or nameof(MergePresentationViewModel.Text) or
            nameof(ReplacePresentationViewModel.CanBuildReplace) or nameof(ReplacePresentationViewModel.SelectedReplaceMode))
        {
            Refresh();
        }
    }

    private static CompositionIssueSnapshotIdentity Identity(ActiveSessionSnapshot session)
    {
        return new(session.WorkflowId, session.SelectedRouteId, session.AuthoringRevision,
            session.ResolutionToken, CompositionIssueStage.Authoring);
    }
}
