using System.ComponentModel;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class MergePresentationViewModel
{
    internal WindowPublicationLease? WindowPublication { get; set; }

    private GeneralMergeDraftState? _generalMergeDraft;
    private GeneralAuthoringAdmissionResult? _generalMergeAdmission;
    private (string Ic, GeneralAuthoringAdmissionResult Admission)? _preparedGeneralMergeAdmission;
    private CapabilityActionReadinessSnapshot? _generalMergeActionReadiness;
    private bool _isApplyingGeneralMergePreparation;
    private (string Ic, string Length, string FillByte)? _generalMergeDefaults;
    private (string Ic, string Length, string FillByte)? _preparedGeneralMergeDefaults;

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

    private void RefreshGeneralMergeDefaultsCore(string icId, bool isAuthorable, bool publishChanges)
    {
        // Rows of an opened rule keep the rule's output size and fill when the IC changes.
        if (!isAuthorable || GeneralMergeMappings.Any(row => row.SlotName is not null) || (_generalMergeDefaults is { } current &&
            (current.Ic == icId || GeneralMergeOutputLength != current.Length || GeneralMergeOutputFillByte != current.FillByte)))
        {
            return;
        }

        if (_preparedGeneralMergeDefaults is { } prepared && prepared.Ic == icId)
        {
            _generalMergeDefaults = prepared;
            _preparedGeneralMergeDefaults = null;
        }
        else
        {
            _generalMergeDefaults = ResolveGeneralMergeDefaults(icId);
        }
        ApplyGeneralMergeOutputInitializer(_generalMergeDefaults.Value.Length, _generalMergeDefaults.Value.FillByte, publishChanges);
    }

    private (string Ic, string Length, string FillByte) ResolveGeneralMergeDefaults(string icId)
    {
        GeneralMergeOutputInitializer initializer =
            _compositionServices.GeneralAuthoring.GetDefaultOutputInitializer(icId);
        return (icId, AuthoringByteRangeCodec.FormatHex(initializer.Capacity),
            AuthoringByteRangeCodec.FormatHex(initializer.FillByte, 2));
    }

    internal void AddGeneralMergeMapping()
    {
        AddGeneralMergeRow(null);
        RefreshMergeMemoryMapState();
        RefreshCommandState();
    }

    private IReadOnlyList<AuthoringMappingState> CreateGeneralMergeAuthoringStates()
    {
        return
        [
            .. GeneralMergeMappings
                .Where(mapping => mapping.HasCopy)
                .Select(mapping => GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState(
                    mapping.MappingId,
                    mapping.HasFile ? mapping.FilePath! : mapping.SlotName!,
                    mapping.SourceStartAddress,
                    mapping.TargetStartAddress,
                    mapping.Length,
                    acceptedFileStamp: mapping.AcceptedFileStamp)),
        ];
    }

    private void RefreshGeneralMergeAuthoringState()
    {
        _generalMergeSession.InvalidateDerivedPublications();
        InspectionLifecycles[GeneralMergeMode].Invalidate();
        _generalMergeAdmission = null;
        _generalMergeActionReadiness = null;
        bool isAuthorable = HasSelectedIc &&
            _stateBindings.IsWorkflowAuthorable(SelectedIc, GeneralMergeMode);
        foreach (GeneralMergeMappingViewModel mapping in GeneralMergeMappings)
        {
            mapping.SetFileSelectionAvailability(
                isAuthorable,
                Text.FirmwareSlotPendingFactDetail);
            mapping.Footer = mapping.Footer?.IcId == SelectedIc ? mapping.Footer : null;
        }

        IReadOnlyList<AuthoringMappingState> states = CreateGeneralMergeAuthoringStates();
        GeneralMergeDraftPreparation? preparation = isAuthorable
            ? _compositionServices.GeneralAuthoring.PrepareMergeDraft(
                GeneralMergeOutputLength, GeneralMergeOutputFillByte, states)
            : null;
        Issues.AcceptGeneralDraft(preparation);
        _saveDraft = states.Count > 0 ? preparation?.Draft : null;
        NotifyRuleState();
        // An unbound slot can be serialized but must never reach file inspection as a path.
        bool missingSlot = GeneralMergeMappings.Any(row => row.NeedsSlotFile);
        _generalMergeDraft = missingSlot ? null : _saveDraft;
        if (_generalMergeDraft is not null)
        {
            if (_preparedGeneralMergeAdmission is { } prepared && prepared.Ic == SelectedIc)
            {
                _generalMergeAdmission = prepared.Admission;
                _preparedGeneralMergeAdmission = null;
            }
            // Preparation owns admission after capture; a pending stamp is not a missing resource.
            _ = PrepareGeneralMergeSessionAsync(_generalMergeDraft);
        }
        else if (states.Count == 0 || missingSlot)
        {
            // Drop the session so an inspection still finishing cannot bring it back.
            _generalMergeSession = new(GeneralMergeMode);
        }
    }

    private void ValidateGeneralMergeContextRefresh(string icId)
    {
        (string Ic, string Length, string FillByte) defaults = _generalMergeDefaults is { } current && current.Ic == icId
            ? current : ResolveGeneralMergeDefaults(icId);
        _preparedGeneralMergeAdmission = null;
        IReadOnlyList<AuthoringMappingState> states = CreateGeneralMergeAuthoringStates();
        if (states.Count > 0 && states.All(static state => state.Mapping?.Source.AcceptedFileStamp is not null) &&
            _compositionServices.GeneralAuthoring.PrepareMergeDraft(defaults.Length, defaults.FillByte, states).Draft is { } draft)
        {
            _preparedGeneralMergeAdmission = (icId, _compositionServices.GeneralAuthoring.GetMergeAdmission(icId, draft));
        }
        if (_generalMergeDefaults?.Ic != icId) { _preparedGeneralMergeDefaults = defaults; }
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
                        _generalMergeSession, icId, draft, cancellationToken, progress);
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
                    Issues.AcceptGeneralRefusal(draft, prepared.Issues);
                    if (prepared.AcceptedSession?.DraftState is GeneralMergeDraftState accepted)
                    {
                        _generalMergeDraft = accepted;
                    }
                    foreach (GeneralMergeMappingViewModel mapping in GeneralMergeMappings)
                    {
                        mapping.ApplyPreparation(prepared);
                        mapping.Footer = prepared.InputFooters.TryGetValue(
                            mapping.MappingId, out (VendorFooterParseResult Fields, string Algorithm) found)
                            ? (icId, found.Fields, found.Algorithm, Text) : null;
                    }
                }
                finally
                {
                    _isApplyingGeneralMergePreparation = false;
                }
                // The enclosing memory refresh publishes the result when preparation finishes inline.
                if (!_memoryProjectionGate.IsHeldByCurrentThread)
                {
                    RefreshMergeMemoryMapState(refreshAuthoring: false);
                }
                RefreshCommandState();
                return new(prepared.Succeeded, prepared.Issues is [var issue, ..] ? issue.Code : null);
            },
            CancellationToken.None);
    }

    internal bool RemoveGeneralMapping(GeneralMergeMappingViewModel mapping)
    {
        if (GeneralMergeMappings is [var last] && last.SlotName is null)
        {
            // The last source row stays: removing it only clears its file, so an empty row remains.
            if (!ReferenceEquals(last, mapping) || !mapping.HasFile)
            {
                return false;
            }

            mapping.FilePath = null;
            ForgetRuleWithoutSources();
            return true;
        }

        mapping.PropertyChanged -= GeneralMergeMappingPropertyChanged;
        if (!GeneralMergeMappings.Remove(mapping))
        {
            return false;
        }

        ForgetRuleWithoutSources();
        if (GeneralMergeMappings.Count == 0)
        {
            AddGeneralMergeMapping();
            return true;
        }

        // A script reads a source by its binding name, so the names follow the new order: always 1 to n.
        int index = 1;
        foreach (GeneralMergeMappingViewModel row in GeneralMergeMappings)
        {
            row.SetPosition(index, GeneralMergeIds.MappingId(index));
            index++;
        }

        RefreshMergeMemoryMapState();
        RefreshCommandState();
        return true;
    }

    // With no source left, the next rows are a new layout, so Save must not write to the opened file.
    private void ForgetRuleWithoutSources()
    {
        if (GeneralMergeMappings.Any(row => row.HasCopy))
        {
            return;
        }

        // A Build choice made on the old layout does not belong to the next one either.
        _scriptSkips.Skipped = [];
        if (_rulePath is null)
        {
            return;
        }

        SetCurrentRule(null, null);
        NotifyRuleState();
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
        _saveDraft = null;
        SetCurrentRule(null, null);
        NotifyRuleState();
    }

    private void GeneralMergeMappingPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_isApplyingGeneralMergePreparation || ((GeneralMergeMappingViewModel)sender!).IsZeroPaddingChange(e.PropertyName) ||
            e.PropertyName is not (
                nameof(GeneralMergeMappingViewModel.FilePath) or
                nameof(GeneralMergeMappingViewModel.SourceStartAddress) or
                nameof(GeneralMergeMappingViewModel.TargetStartAddress) or
                nameof(GeneralMergeMappingViewModel.Length)))
        {
            return;
        }
        if (e.PropertyName == nameof(GeneralMergeMappingViewModel.FilePath) &&
            sender is GeneralMergeMappingViewModel { SlotName: not null } selected)
        {
            ShareSlotFile(selected);
        }
        RefreshMergeMemoryMapState();
        _stateBindings.ResetRunResult(CaptureRunContext(GeneralMergeMode));
        RefreshCommandState();
    }
}
