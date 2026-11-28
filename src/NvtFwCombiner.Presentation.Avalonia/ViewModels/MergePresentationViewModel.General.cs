using System.ComponentModel;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class MergePresentationViewModel
{
    internal WindowPublicationLease? WindowPublication { get; set; }

    private GeneralMergeDraftState? _generalMergeDraft;
    private GeneralAuthoringSessionPreparation? _generalMergePreparationFailure;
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

    internal void CommitGeneralField()
    {
        OutputLayout.WithdrawWhile(GeneralMergeMode, () => !IsGeneralMergeModeSelected ? null : _generalMergeDraft is null &&
            (GeneralMergeMappings.Any(static mapping => mapping.HasFile) || !TryResolveGeneralMergeOutputInitializer(out _)), Text);
    }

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
            (StringComparer.Ordinal.Equals(GeneralMergeOutputLength, _generalMergeDefaultLength) &&
                StringComparer.Ordinal.Equals(GeneralMergeOutputFillByte, _generalMergeDefaultFillByte));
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
        if (StringComparer.Ordinal.Equals(_preparedGeneralMergeDefaultsIc, icId))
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
        string length = _compositionServices.GeneralAuthoring.GetDefaultOutputLength(icId);
        string fillByte = _compositionServices.GeneralAuthoring.GetDefaultOutputFillByte(icId);
        return (length, fillByte);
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

        IReadOnlyList<AuthoringMappingState> states = CreateGeneralMergeAuthoringStates();
        _generalMergeAdmission = null;
        _generalMergeActionReadiness = null;
        _generalMergePreparationFailure = null;
        _generalMergeDraft =
            isAuthorable &&
            states.Count > 0 &&
            TryResolveGeneralMergeOutputInitializer(out GeneralMergeInitializer? initializer) &&
            GeneralAuthoringMappingUseCase.TryCreateGeneralMergeAuthoringDraft(
                states,
                out GeneralMappingDraftState? mappings,
                out _)
                ? GeneralMergeAuthoringUseCase.CreateDraft(initializer!, mappings!)
                : null;
        if (_generalMergeDraft is not null)
        {
            if (StringComparer.Ordinal.Equals(_preparedGeneralMergeAdmissionIc, SelectedIc))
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
        }
    }

    private IReadOnlyList<AuthoringMappingState> CreateGeneralMergeAuthoringStates()
    {
        return [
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
                outputLength, outputFillByte, out GeneralMergeInitializer? initializer) ||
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
                    _generalMergePreparationFailure = prepared.Succeeded || prepared.Admission is { IsAdmitted: false } ? null : prepared;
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
        if (GeneralMergeMappings.Count <= 1)
        {
            return false;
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

        _generalMergeDraft = null;
        _generalMergeAdmission = null;
        _generalMergeActionReadiness = null;
        _generalMergePreparationFailure = null;
        InspectionLifecycles[GeneralMergeMode].Invalidate();
    }

    private void GeneralMergeMappingPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_isApplyingGeneralMergePreparation ||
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
