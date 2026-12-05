using System.ComponentModel;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class MergePresentationViewModel
{
    internal WindowPublicationLease? WindowPublication { get; set; }

    private IReadOnlyList<AuthoringMappingState> _generalMergeAuthoringStates = [];
    private GeneralMergeDraftState? _generalMergeDraft;
    private GeneralAuthoringAdmissionResult? _generalMergeAdmission;
    private string? _preparedGeneralMergeAdmissionIc;
    private GeneralAuthoringAdmissionResult? _preparedGeneralMergeAdmission;
    private CapabilityActionReadinessSnapshot? _generalMergeActionReadiness;
    private bool _isApplyingGeneralMergePreparation;
    private string? _generalMergeDefaultsIc;
    private string _generalMergeDefaultLength = string.Empty;
    private string _generalMergeDefaultFillByte = string.Empty;
    private string? _preparedGeneralMergeDefaultsIc;
    private string _preparedGeneralMergeDefaultLength = string.Empty;
    private string _preparedGeneralMergeDefaultFillByte = string.Empty;

    /// <summary>Gets the current General decision for shared page and layout issue rendering.</summary>
    internal GeneralAuthoringAdmissionResult? GeneralMergeAdmission => IsGeneralMergeModeSelected ? _generalMergeAdmission : null;

    internal void RefreshGeneralMergeDefaults(string icId, bool isAuthorable)
    {
        RefreshGeneralMergeDefaultsCore(icId, isAuthorable, publishChanges: true);
    }

    internal void PrepareGeneralMergeDefaults(string icId, bool isAuthorable)
    {
        RefreshGeneralMergeDefaultsCore(icId, isAuthorable, publishChanges: false);
    }

    private void RefreshGeneralMergeDefaultsCore(
        string icId,
        bool isAuthorable,
        bool publishChanges)
    {
        if (!isAuthorable ||
            string.Equals(_generalMergeDefaultsIc, icId, StringComparison.Ordinal))
        {
            return;
        }

        bool canReplaceCurrentValues = _generalMergeDefaultsIc is null ||
            (string.Equals(
                GeneralMergeOutputLength,
                _generalMergeDefaultLength,
                StringComparison.Ordinal) &&
            string.Equals(
                GeneralMergeOutputFillByte,
                _generalMergeDefaultFillByte,
                StringComparison.Ordinal));
        if (!canReplaceCurrentValues)
        {
            return;
        }

        (string length, string fillByte) = GetGeneralMergeDefaults(icId);
        _generalMergeDefaultsIc = icId;
        _generalMergeDefaultLength = length;
        _generalMergeDefaultFillByte = fillByte;
        ApplyGeneralMergeOutputInitializer(length, fillByte, publishChanges);
    }

    private (string Length, string FillByte) GetGeneralMergeDefaults(string icId)
    {
        if (string.Equals(_preparedGeneralMergeDefaultsIc, icId, StringComparison.Ordinal))
        {
            (string Length, string FillByte) prepared = (
                _preparedGeneralMergeDefaultLength,
                _preparedGeneralMergeDefaultFillByte);
            _preparedGeneralMergeDefaultsIc = null;
            _preparedGeneralMergeDefaultLength = string.Empty;
            _preparedGeneralMergeDefaultFillByte = string.Empty;
            return prepared;
        }

        return ResolveGeneralMergeDefaults(icId);
    }

    private (string Length, string FillByte) ResolveGeneralMergeDefaults(string icId)
    {
        return (_compositionServices.GeneralAuthoring.GetDefaultOutputLength(icId),
            _compositionServices.GeneralAuthoring.GetDefaultOutputFillByte(icId));
    }

    internal void AddGeneralMergeMapping()
    {
        _generalMergeMappingCounter++;
        var mapping = new GeneralMergeMappingViewModel(
            $"general-merge-map-{_generalMergeMappingCounter}",
            GeneralMergeMappings.Count + 1,
            Text);
        mapping.PropertyChanged += GeneralMergeMappingPropertyChanged;
        GeneralMergeMappings.Add(mapping);
        RefreshMergeMemoryMapState();
        RefreshCommandState();
    }

    private IReadOnlyList<AuthoringMappingState> CreateGeneralMergeAuthoringStates()
    {
        return
        [
            .. GeneralMergeMappings
                .Where(mapping => mapping.HasFile)
                .Select(mapping => GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState(
                    mapping.MappingId,
                    mapping.FilePath!,
                    mapping.SourceStartAddress,
                    mapping.TargetStartAddress,
                    mapping.Length,
                    acceptedFileStamp: mapping.AcceptedFileStamp)),
        ];
    }

    private void RefreshGeneralMergeAuthoringState()
    {
        bool isAuthorable = HasSelectedIc &&
            _stateBindings.IsWorkflowAuthorable(SelectedIc, GeneralMergeMode);
        foreach (GeneralMergeMappingViewModel mapping in GeneralMergeMappings)
        {
            mapping.SetFileSelectionAvailability(
                isAuthorable,
                Text.FirmwareSlotPendingFactDetail);
        }

        _generalMergeAuthoringStates = CreateGeneralMergeAuthoringStates();
        _generalMergeAdmission = null;
        _generalMergeActionReadiness = null;
        _generalMergeDraft =
            isAuthorable &&
            _generalMergeAuthoringStates.Count > 0 &&
            TryResolveGeneralMergeOutputInitializer(out GeneralMergeInitializer? initializer) &&
            GeneralAuthoringMappingUseCase.TryCreateGeneralMergeAuthoringDraft(
                _generalMergeAuthoringStates,
                out GeneralMappingDraftState? mappings,
                out _)
                ? GeneralMergeAuthoringUseCase.CreateDraft(initializer!, mappings!)
                : null;
        if (_generalMergeDraft is not null)
        {
            if (string.Equals(
                _preparedGeneralMergeAdmissionIc,
                SelectedIc,
                StringComparison.Ordinal))
            {
                _generalMergeAdmission = _preparedGeneralMergeAdmission;
                _preparedGeneralMergeAdmissionIc = null;
                _preparedGeneralMergeAdmission = null;
            }
            else
            {
                _generalMergeAdmission = _compositionServices.GeneralAuthoring.GetMergeAdmission(
                    SelectedIc,
                    _generalMergeDraft);
            }
            _ = PrepareGeneralMergeSessionAsync(_generalMergeDraft);
        }
        else
        {
            InspectionLifecycles[GeneralMergeMode].Invalidate();
            if (_generalMergeAuthoringStates.Count == 0)
            {
                // No row holds a file: drop the session, so an inspection still finishing cannot bring it back.
                _generalMergeSession.InvalidateCanonicalPublication();
                _generalMergeSession = new(GeneralMergeMode);
            }
        }
    }

    private void ValidateGeneralMergeContextRefresh(
        string icId,
        string outputLength,
        string outputFillByte)
    {
        _preparedGeneralMergeAdmissionIc = null;
        _preparedGeneralMergeAdmission = null;
        IReadOnlyList<AuthoringMappingState> states = CreateGeneralMergeAuthoringStates();
        if (states.Count == 0 ||
            !GeneralMergeAuthoringUseCase.TryResolveOutputInitializer(
                outputLength,
                outputFillByte,
                out GeneralMergeInitializer? initializer) ||
            !GeneralAuthoringMappingUseCase.TryCreateGeneralMergeAuthoringDraft(
                states,
                out GeneralMappingDraftState? mappings,
                out _))
        {
            return;
        }

        GeneralMergeDraftState draft =
            GeneralMergeAuthoringUseCase.CreateDraft(initializer, mappings);
        GeneralAuthoringAdmissionResult admission =
            _compositionServices.GeneralAuthoring.GetMergeAdmission(icId, draft);
        _preparedGeneralMergeAdmissionIc = icId;
        _preparedGeneralMergeAdmission = admission;
    }

    private Task<WorkflowInspectionAttemptState> PrepareGeneralMergeSessionAsync(
        GeneralMergeDraftState draft)
    {
        string icId = SelectedIc;
        return InspectionLifecycles[GeneralMergeMode].StartAsync(
            Text,
            async (progress, isCurrent, cancellationToken) =>
            {
                if (!ReferenceEquals(_generalMergeDraft, draft))
                {
                    throw new OperationCanceledException(cancellationToken);
                }
                GeneralAuthoringSessionPreparation prepared =
                    await _compositionServices.GeneralAuthoring.PrepareMergeSessionAsync(
                        _generalMergeSession,
                        icId,
                        draft,
                        cancellationToken,
                        progress);
                if (WindowPublication is not null &&
                    !await WindowPublication.WaitToPublishAsync(
                        () => isCurrent() && ReferenceEquals(_generalMergeDraft, draft),
                        cancellationToken))
                {
                    throw new OperationCanceledException(cancellationToken);
                }
                if (!isCurrent() || !ReferenceEquals(_generalMergeDraft, draft))
                {
                    throw new OperationCanceledException(cancellationToken);
                }
                _isApplyingGeneralMergePreparation = true;
                try
                {
                    _generalMergeAdmission = prepared.Admission ?? _generalMergeAdmission;
                    _generalMergeActionReadiness = prepared.Readiness;
                    Issues.AcceptGeneral(prepared.AcceptedSession, prepared.Admission);
                    if (prepared.AcceptedSession?.DraftState is GeneralMergeDraftState accepted)
                    {
                        _generalMergeDraft = accepted;
                    }
                    foreach (GeneralMergeMappingViewModel mapping in GeneralMergeMappings)
                    {
                        mapping.ApplyPreparation(prepared);
                    }
                }
                finally
                {
                    _isApplyingGeneralMergePreparation = false;
                }
                RefreshMergeMemoryMapState(refreshAuthoring: false);
                RefreshCommandState();
                return new(prepared.Succeeded, prepared.Issues is [var issue, ..] ? issue.Code : null);
            },
            CancellationToken.None);
    }

    internal bool RemoveGeneralMapping(GeneralMergeMappingViewModel mapping)
    {
        if (GeneralMergeMappings is [var last])
        {
            // The last source row stays: removing it only clears its file, so an empty row remains.
            if (!ReferenceEquals(last, mapping) || !mapping.HasFile)
            {
                return false;
            }

            mapping.FilePath = null;
            return true;
        }

        mapping.PropertyChanged -= GeneralMergeMappingPropertyChanged;
        if (!GeneralMergeMappings.Remove(mapping))
        {
            return false;
        }

        int index = 1;
        foreach (GeneralMergeMappingViewModel row in GeneralMergeMappings)
        {
            row.SetIndex(index++);
        }

        RefreshMergeMemoryMapState();
        RefreshCommandState();
        return true;
    }

    internal void ClearGeneralMergeMappingFilesWithoutRefresh()
    {
        _isApplyingGeneralMergePreparation = true;
        try
        {
            foreach (GeneralMergeMappingViewModel mapping in GeneralMergeMappings)
            {
                mapping.FilePath = null;
            }
        }
        finally
        {
            _isApplyingGeneralMergePreparation = false;
        }

        _generalMergeAuthoringStates = [];
        _generalMergeDraft = null;
        _generalMergeAdmission = null;
        _generalMergeActionReadiness = null;
        InspectionLifecycles[GeneralMergeMode].Invalidate();
    }

    private void GeneralMergeMappingPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_isApplyingGeneralMergePreparation || ((GeneralMappingRowViewModel)sender!).IsZeroPaddingChange(e.PropertyName) ||
            e.PropertyName is not (
                nameof(GeneralMappingRowViewModel.FilePath) or
                nameof(GeneralMappingRowViewModel.SourceStartAddress) or
                nameof(GeneralMappingRowViewModel.TargetStartAddress) or
                nameof(GeneralMappingRowViewModel.Length)))
        {
            return;
        }
        RefreshMergeMemoryMapState();
        _stateBindings.ResetRunResult(CaptureRunContext(GeneralMergeMode));
        RefreshCommandState();
    }
}
