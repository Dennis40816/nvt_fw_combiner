// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.ComponentModel;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Acquires current owner results and hosts the single Merge issue projection.</summary>
internal sealed class MergeIssuePresentationViewModel
{
    private readonly MergePresentationViewModel _merge;
    private readonly Func<GeneralMergeDraftState?> _generalDraft;
    private CompositionIssueScopedInput<GeneralAuthoringAdmissionResult>? _general;

    internal MergeIssuePresentationViewModel(MergePresentationViewModel merge,
        Func<GeneralMergeDraftState?> generalDraft)
    {
        _merge = merge;
        _generalDraft = generalDraft;
        _merge.PropertyChanged += MergeChanged;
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
            Projection.Publish(null, _merge.Text);
            return;
        }
        CompositionIssueSnapshotIdentity identity = Identity(session);
        // BuildAvailability's owner validates route, revision and publication before reusing readiness.
        CapabilityActionAvailability availability = _merge.BuildAvailability;
        if (!ReferenceEquals(session, _merge.CurrentIssueSession) || session.WorkflowId != _merge.SelectedMergeMode)
        {
            Projection.Publish(null, _merge.Text);
            return;
        }
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity,
            new(identity, availability),
            [.. session.InputSlotStatuses.Where(status => status.WorkflowId == identity.WorkflowId &&
                status.RouteId == identity.RouteId && status.AuthoringRevision == identity.Revision &&
                status.ResolutionToken == identity.Publication)],
            generalAdmission: _general?.Identity == identity ? _general : null);
        Projection.Publish(snapshot, _merge.Text, LocationName);
    }

    private string? LocationName(string id)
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
