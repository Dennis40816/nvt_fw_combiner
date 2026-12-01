using System.ComponentModel;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ReplacePresentationViewModel
{
    internal WindowPublicationLease? WindowPublication { get; set; }

    private IReadOnlyList<AuthoringMappingState> _generalReplaceAuthoringStates = [];
    private GeneralMappingDraftState? _generalReplaceDraft;
    private GeneralAuthoringAdmissionResult? _generalReplaceAdmission;
    private string? _preparedGeneralReplaceAdmissionIc;
    private GeneralAuthoringAdmissionResult? _preparedGeneralReplaceAdmission;
    private CapabilityActionReadinessSnapshot? _generalReplaceActionReadiness;
    private CompositionRunReport? _generalReplaceDiagnosticPreviewReport;
    private bool _isApplyingGeneralReplacePreparation;

    internal GeneralAuthoringAdmissionResult? GeneralReplaceAdmission => IsGeneralReplaceModeSelected ? _generalReplaceAdmission : null;

    internal void AddGeneralReplaceMapping()
    {
        _generalReplaceMappingCounter++;
        var mapping = new GeneralReplaceMappingViewModel(
            $"general-map-{_generalReplaceMappingCounter}",
            GeneralReplaceMappings.Count + 1,
            Text);
        mapping.PropertyChanged += GeneralReplaceMappingPropertyChanged;
        GeneralReplaceMappings.Add(mapping);
        RefreshReplaceMemoryMapState();
        RefreshCommandState();
    }

    private void RefreshGeneralReplaceAuthoringState()
    {
        if (!ReplaceBaseSlot.HasFile &&
            _generalReplaceSession.CurrentSnapshot?.ExactCapability?.CompiledComposition
                .Plan.OutputInitialization.ReferenceSpaceId is string referenceSpaceId)
        {
            _ = _generalReplaceSession.SetSlotFile(referenceSpaceId, null, null);
        }

        _generalReplaceAuthoringStates =
        [
            .. GeneralReplaceMappings
                .Where(mapping => mapping.HasSource)
                .Select(mapping => GeneralAuthoringMappingUseCase.CreateGeneralReplaceAuthoringState(
                    mapping.MappingId,
                    mapping.SelectedSource.Kind,
                    mapping.UsesFileSource ? mapping.FilePath! : mapping.InlineValue,
                    mapping.TargetStartAddress,
                    mapping.Length,
                    mapping.UsesFileSource ? mapping.AcceptedFileStamp : null)),
        ];
        _generalReplaceAdmission = null;
        _generalReplaceActionReadiness = null;
        _generalReplaceDiagnosticPreviewReport = null;
        long? inspectedCapacity = _stateBindings.GetInspectedFileLength(ReplaceBaseSlot);
        bool isAuthorable = HasSelectedIc &&
            _stateBindings.IsWorkflowAuthorable(SelectedIc, GeneralReplaceMode);
        bool canSelectFile = inspectedCapacity is > 0 && isAuthorable;
        foreach (GeneralReplaceMappingViewModel mapping in GeneralReplaceMappings)
        {
            mapping.ApplyAuthoringIssue(null);
            mapping.SetFileSelectionAvailability(
                canSelectFile,
                Text.FirmwareSlotPendingFactDetail);
        }
        if (!isAuthorable)
        {
            _generalReplaceDraft = null;
            InspectionLifecycles[GeneralReplaceMode].Invalidate();
            return;
        }
        GeneralMappingDraftState? draft = null;
        IReadOnlyList<CompositionIssue> draftIssues = [];
        bool hasDraft = _generalReplaceAuthoringStates.Count > 0 &&
            GeneralAuthoringMappingUseCase.TryCreateGeneralReplaceAuthoringDraft(
                _generalReplaceAuthoringStates,
                out draft,
                out draftIssues);
        _generalReplaceDraft = hasDraft ? draft : null;
        ApplyGeneralReplaceAuthoringIssues(
            draftIssues
                .Where(static issue => !string.IsNullOrWhiteSpace(issue.OperationId))
                .Select(static issue => (issue.OperationId!, issue.Message)));
        if (_generalReplaceDraft is not null &&
            inspectedCapacity is long capacity &&
            capacity > 0)
        {
            if (string.Equals(
                _preparedGeneralReplaceAdmissionIc,
                SelectedIc,
                StringComparison.Ordinal))
            {
                _generalReplaceAdmission = _preparedGeneralReplaceAdmission;
                _preparedGeneralReplaceAdmissionIc = null;
                _preparedGeneralReplaceAdmission = null;
            }
            else
            {
                _generalReplaceAdmission = _compositionServices.GeneralAuthoring
                    .GetReplaceAdmission(
                        SelectedIc,
                        capacity,
                        _generalReplaceDraft);
            }
            ApplyGeneralReplaceAuthoringIssues(
                _generalReplaceAdmission?.Issues.SelectMany(static issue =>
                    issue.MappingIds.Select(mappingId => (mappingId, issue.Message))) ?? []);
            if (!string.IsNullOrWhiteSpace(ReplaceBaseSlot.FilePath))
            {
                _ = PrepareGeneralReplaceSessionAsync(_generalReplaceDraft, ReplaceBaseSlot.FilePath);
            }
            else
            {
                InspectionLifecycles[GeneralReplaceMode].Invalidate();
            }
        }
        else
        {
            InspectionLifecycles[GeneralReplaceMode].Invalidate();
        }
    }

    private void ValidateGeneralReplaceContextRefresh(string icId)
    {
        _preparedGeneralReplaceAdmissionIc = null;
        _preparedGeneralReplaceAdmission = null;
        IReadOnlyList<AuthoringMappingState> states =
        [
            .. GeneralReplaceMappings
                .Where(mapping => mapping.HasSource)
                .Select(mapping => GeneralAuthoringMappingUseCase.CreateGeneralReplaceAuthoringState(
                    mapping.MappingId,
                    mapping.SelectedSource.Kind,
                    mapping.UsesFileSource ? mapping.FilePath! : mapping.InlineValue,
                    mapping.TargetStartAddress,
                    mapping.Length,
                    mapping.UsesFileSource ? mapping.AcceptedFileStamp : null)),
        ];
        long? inspectedCapacity = _stateBindings.GetInspectedFileLength(ReplaceBaseSlot);
        if (states.Count == 0 ||
            inspectedCapacity is not > 0 ||
            !GeneralAuthoringMappingUseCase.TryCreateGeneralReplaceAuthoringDraft(
                states,
                out GeneralMappingDraftState? draft,
                out _))
        {
            return;
        }

        GeneralAuthoringAdmissionResult? admission = _compositionServices.GeneralAuthoring.GetReplaceAdmission(
            icId,
            inspectedCapacity.Value,
            draft!);
        _preparedGeneralReplaceAdmissionIc = icId;
        _preparedGeneralReplaceAdmission = admission;
    }

    private Task<WorkflowInspectionAttemptState> PrepareGeneralReplaceSessionAsync(
        GeneralMappingDraftState draft,
        string referencePath)
    {
        string icId = SelectedIc;
        string number = SelectedNumber;
        return InspectionLifecycles[GeneralReplaceMode].StartAsync(
            Text,
            async (progress, isCurrent, cancellationToken) =>
            {
                if (!ReferenceEquals(_generalReplaceDraft, draft) ||
                    !StringComparer.Ordinal.Equals(ReplaceBaseSlot.FilePath, referencePath))
                {
                    throw new OperationCanceledException(cancellationToken);
                }
                GeneralAuthoringSessionPreparation prepared =
                    await _compositionServices.GeneralAuthoring.PrepareReplaceSessionAsync(
                        _generalReplaceSession,
                        icId,
                        number,
                        referencePath,
                        draft,
                        cancellationToken,
                        progress);
                if (WindowPublication is not null &&
                    !await WindowPublication.WaitToPublishAsync(
                        () => isCurrent() && ReferenceEquals(_generalReplaceDraft, draft) &&
                              StringComparer.Ordinal.Equals(ReplaceBaseSlot.FilePath, referencePath),
                        cancellationToken))
                {
                    throw new OperationCanceledException(cancellationToken);
                }
                if (!isCurrent() || !ReferenceEquals(_generalReplaceDraft, draft) ||
                    !StringComparer.Ordinal.Equals(ReplaceBaseSlot.FilePath, referencePath))
                {
                    throw new OperationCanceledException(cancellationToken);
                }
                _isApplyingGeneralReplacePreparation = true;
                try
                {
                    _generalReplaceAdmission = prepared.Admission ?? _generalReplaceAdmission;
                    _generalReplaceActionReadiness = prepared.Readiness;
                    _generalReplaceDiagnosticPreviewReport = prepared.DiagnosticPreviewReport;
                    ApplyGeneralReplaceAuthoringIssues(
                        _generalReplaceAdmission?.Issues.SelectMany(static issue =>
                            issue.MappingIds.Select(mappingId => (mappingId, issue.Message))) ?? []);
                    if (prepared.AcceptedSession?.DraftState is GeneralMappingDraftState accepted)
                    {
                        _generalReplaceDraft = accepted;
                    }
                    foreach (GeneralReplaceMappingViewModel mapping in GeneralReplaceMappings.Where(
                                 static mapping => mapping.UsesFileSource))
                    {
                        mapping.ApplyPreparation(prepared);
                    }
                }
                finally
                {
                    _isApplyingGeneralReplacePreparation = false;
                }
                RefreshReplaceMemoryMapState(refreshAuthoring: false);
                RefreshCommandState();
                return new(prepared.Succeeded, prepared.Issues is [var issue, ..] ? issue.Code : null);
            },
            CancellationToken.None);
    }

    private void ApplyGeneralReplaceAuthoringIssues(
        IEnumerable<(string MappingId, string Message)> issues)
    {
        var messages = issues
            .GroupBy(static issue => issue.MappingId, StringComparer.Ordinal)
            .ToDictionary(
                static group => group.Key,
                static group => string.Join(
                    Environment.NewLine,
                    group.Select(static issue => issue.Message)
                        .Distinct(StringComparer.Ordinal)),
                StringComparer.Ordinal);
        foreach (GeneralReplaceMappingViewModel mapping in GeneralReplaceMappings)
        {
            mapping.ApplyAuthoringIssue(messages.GetValueOrDefault(mapping.MappingId));
        }
    }

    internal bool RemoveGeneralMapping(GeneralReplaceMappingViewModel mapping)
    {
        ArgumentNullException.ThrowIfNull(mapping);
        if (GeneralReplaceMappings.Count <= 1)
        {
            return false;
        }

        mapping.PropertyChanged -= GeneralReplaceMappingPropertyChanged;
        if (!GeneralReplaceMappings.Remove(mapping))
        {
            return false;
        }

        int index = 1;
        foreach (GeneralMappingRowViewModel row in GeneralReplaceMappings)
        {
            row.SetIndex(index++);
        }

        RefreshReplaceMemoryMapState();
        RefreshCommandState();
        return true;
    }

    internal void ClearGeneralReplaceMappingFilesWithoutRefresh()
    {
        _isApplyingGeneralReplacePreparation = true;
        try
        {
            foreach (GeneralReplaceMappingViewModel mapping in GeneralReplaceMappings)
            {
                mapping.FilePath = null;
            }
        }
        finally
        {
            _isApplyingGeneralReplacePreparation = false;
        }

        _generalReplaceAuthoringStates = [];
        _generalReplaceDraft = null;
        _generalReplaceAdmission = null;
        _generalReplaceActionReadiness = null;
        _generalReplaceDiagnosticPreviewReport = null;
        InspectionLifecycles[GeneralReplaceMode].Invalidate();
    }

    private void GeneralReplaceMappingPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_isApplyingGeneralReplacePreparation ||
            e.PropertyName is not (
                nameof(GeneralMappingRowViewModel.FilePath) or
                nameof(GeneralMappingRowViewModel.SourceStartAddress) or
                nameof(GeneralMappingRowViewModel.TargetStartAddress) or
                nameof(GeneralMappingRowViewModel.Length) or
                nameof(GeneralReplaceMappingViewModel.SelectedSource) or
                nameof(GeneralReplaceMappingViewModel.InlineValue)))
        {
            return;
        }
        _stateBindings.ResetRunResult(CaptureRunContext(GeneralReplaceMode));
        RefreshReplaceMemoryMapState();
        RefreshCommandState();
    }
}
