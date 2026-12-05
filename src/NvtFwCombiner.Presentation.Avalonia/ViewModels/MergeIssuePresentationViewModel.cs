// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.ComponentModel;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.MemoryLayout;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Acquires current owner results and hosts the single Merge issue projection.</summary>
internal sealed partial class MergeIssuePresentationViewModel
{
    private readonly MergePresentationViewModel _merge;
    private readonly Func<GeneralMergeDraftState?> _generalDraft;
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

    public MergeIssueProjection Projection { get; } = new();

    internal void AcceptGeneral(ActiveSessionSnapshot? session, GeneralAuthoringAdmissionResult? admission)
    {
        _general = session is not null && admission is not null
            ? new(Identity(session), admission) : null;
    }

    internal void Refresh()
    {
        ActiveSessionSnapshot? session = _merge.CurrentIssueSession;
        if (session is null || session.WorkflowId != _merge.SelectedMergeMode ||
            (_merge.IsGeneralMergeModeSelected &&
                (_generalDraft() is not { } draft || !ReferenceEquals(session.DraftState, draft))))
        {
            Publish(null);
            return;
        }
        CompositionIssueSnapshotIdentity identity = Identity(session);
        // BuildAvailability's owner validates route, revision and publication before reusing readiness.
        CapabilityActionAvailability availability = _merge.BuildAvailability;
        if (!ReferenceEquals(session, _merge.CurrentIssueSession) || session.WorkflowId != _merge.SelectedMergeMode)
        {
            Publish(null);
            return;
        }
        MemoryLayoutSnapshot? layout = _merge.OutputLayout.Current.Layout;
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
            naming: _naming?.Identity == identity ? _naming : null, memoryLayout: layout);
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
        Projection.Publish(snapshot, _merge.Text, LocationName, HexRange);
        foreach (FirmwareSlotViewModel slot in _merge.MergeSlots.Concat(_merge.AbMergeSlots).Distinct())
        {
            slot.IsIssueListed = slot.InspectedSlotId is { } id &&
                MergeIssueProjection.ContainsInputDetail(snapshot, id, slot.IsSemanticStateError);
        }
    }

    private IssueHexRangeViewModel? HexRange(CompositionIssueLocation location)
    {
        if (_merge.IsGeneralMergeModeSelected || location.SourceRange is not { } range ||
            location.AddressSpaceId is not { } addressSpace || location.SlotId is not { } slotId ||
            Projection.Snapshot?.Identity is not { } identity) { return null; }
        FirmwareSlotViewModel? slot = (_merge.IsAbCodeMergeModeSelected ? _merge.AbMergeSlots : _merge.MergeSlots)
            .FirstOrDefault(slot => slot.InspectedSlotId == slotId);
        FirmwareInspectionSnapshot? inspection = slot?.CurrentInspectionProjection;
        AuthoringInputSlotStatus? status = inspection?.InputSlotStatus;
        return inspection?.Capture is not { } capture || capture.FileStamp != inspection.FileStamp ||
            status?.FileStamp != capture.FileStamp || status.AddressSpaceId != addressSpace || status.WorkflowId != identity.WorkflowId ||
            status.RouteId != identity.RouteId || status.AuthoringRevision != identity.Revision ||
            status.ResolutionToken != identity.Publication ? null
            : new IssueHexRangeViewModel(slot!.DisplayName, addressSpace, range, capture, _merge.Text, Projection.CloseHex);
    }

    internal string? LocationName(string id)
    {
        IEnumerable<FirmwareSlotViewModel> slots = _merge.IsAbCodeMergeModeSelected
            ? _merge.AbMergeSlots : _merge.MergeSlots;
        return slots.FirstOrDefault(slot => id == slot.SlotId || id == slot.InspectedSlotId ||
            id == slot.AddressSpaceId || id == slot.CompiledSlotId)?.Title ??
            (_merge.GeneralMergeMappings.FirstOrDefault(row => row.MappingId == id) is { } mapping
                ? MergeIssueText.Mapping(mapping.Index, _merge.Text) : null);
    }

    private void MergeChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MergePresentationViewModel.CanBuildMerge) or
            nameof(MergePresentationViewModel.SelectedMergeMode) or nameof(MergePresentationViewModel.Text))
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
