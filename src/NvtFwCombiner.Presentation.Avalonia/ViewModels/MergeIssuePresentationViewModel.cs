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
        bool abIssues = _merge?.IsAbCodeMergeModeSelected == true && Slots.Any(static slot =>
            slot.CurrentInspectionProjection?.AuthoringCompilationIssues.Any(static issue =>
                issue.Severity == CompositionIssueSeverity.Error) == true);
        if (abIssues || (session is null && _replace?.IsCtrlRamReplaceModeSelected == true))
        {
            // Pre-compilation rows have no accepted input-detail occurrence to own the card text.
            if (abIssues)
            {
                foreach (FirmwareSlotViewModel slot in Slots) { slot.IsIssueListed = false; }
            }
            FirmwareSlotViewModel[] inspected = abIssues || (_merge?.Inspection ?? _replace!.Inspection).State is
                WorkflowInspectionAttemptState.Failed or WorkflowInspectionAttemptState.Succeeded
                ? [.. Slots.Where(static slot => !slot.IsInputUnread)] : [];
            Projection.PublishFindings(abIssues ? [] : inspected.Select(static slot =>
                (slot.DisplayName, slot.CurrentInspectionProjection)), Text, LocationName,
                abIssues ? inspected.SelectMany(static slot => slot.CurrentInspectionProjection?.AuthoringCompilationIssues ?? []) : null,
                abIssues ? issue => inspected.Where(slot => slot.InputAuthoringIssues.Contains(issue) ||
                    session?.InputSlotStatuses.Any(status => status.SlotId == slot.SlotId &&
                        status.SelectionReadiness.IssueCode == issue.Code) == true).Select(static slot => slot.Title) : null);
            OnPropertyChanged(nameof(IsBuildAvailable));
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

    internal ValueTask<CompositionOutputBundleProposal> PrepareConfirmationAsync(
        ICompositionOutputNaming naming, ActiveSessionSnapshot session)
    {
        CompositionOutputPreparation output = naming.ResolveAcceptedOutput(session);
        _naming = new(Identity(session), output.OutputName);
        Refresh();
        // A finished General run replaces the page draft, so this session may no longer have an issue publication.
        return Projection.Snapshot is { } snapshot
            ? naming.PrepareBundleProposalAsync(session, output, snapshot, CancellationToken.None)
            : naming.PrepareBundleProposalAsync(session, CancellationToken.None);
    }

    private void Publish(CompositionIssueSnapshot? snapshot)
    {
        Projection.Publish(snapshot, Text, LocationName, HexRange);
        OnPropertyChanged(nameof(Text));
        OnPropertyChanged(nameof(IsBuildAvailable));
        OnPropertyChanged(nameof(IsCustomized));
        if (_merge is null) { return; }
        foreach (FirmwareSlotViewModel slot in _merge.MergeSlots.Concat(_merge.AbMergeSlots).Distinct())
        {
            slot.IsIssueListed = slot.InspectedSlotId is { } id &&
                MergeIssueProjection.ContainsInputDetail(snapshot, id, slot.IsSemanticStateError);
        }
    }

    private IssueHexRangeViewModel? HexRange(CompositionIssueLocation location)
    {
        if (_merge?.IsGeneralMergeModeSelected == true || location.SourceRange is not { } range ||
            location.AddressSpaceId is not { } addressSpace || location.SlotId is not { } slotId ||
            Projection.Snapshot?.Identity is not { } identity) { return null; }
        FirmwareSlotViewModel? slot = Slots.FirstOrDefault(slot => slot.InspectedSlotId == slotId);
        FirmwareInspectionSnapshot? inspection = slot?.CurrentInspectionProjection;
        // Application may rebind an inspected batch to the adopted revision; join its current status by the captured file identity.
        AuthoringInputSlotStatus? status = CurrentSession?.InputSlotStatuses.FirstOrDefault(status => status.SlotId == slotId);
        return inspection?.Capture is not { } capture || capture.FileStamp != inspection.FileStamp ||
            inspection.InputSlotStatus?.FileStamp != capture.FileStamp ||
            status?.FileStamp != capture.FileStamp || status.AddressSpaceId != addressSpace || status.WorkflowId != identity.WorkflowId ||
            status.RouteId != identity.RouteId || status.AuthoringRevision != identity.Revision ||
            status.ResolutionToken != identity.Publication ? null
            : new IssueHexRangeViewModel(slot!.DisplayName, addressSpace, range, capture, Text, Projection.CloseHex);
    }

    internal string? LocationName(string id)
    {
        IEnumerable<FirmwareSlotViewModel> slots = Slots;
        return slots.FirstOrDefault(slot => id == slot.SlotId || id == slot.InspectedSlotId ||
            id == slot.AddressSpaceId || id == slot.CompiledSlotId)?.Title ??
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
