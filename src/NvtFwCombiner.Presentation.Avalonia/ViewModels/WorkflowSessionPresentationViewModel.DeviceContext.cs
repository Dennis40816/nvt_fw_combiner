using CommunityToolkit.Mvvm.ComponentModel;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class WorkflowSessionPresentationViewModel
{
    private static readonly CapabilityFamilySummary EmptyFamilySummary = new(
        null,
        CapabilityFamilyRelationship.Standalone,
        null);
    private string _selectedIc = string.Empty;
    private bool _isPublishingCanonicalCatalogChoices;
    internal string DeviceContextRefreshSummary { get; private set; } = string.Empty;

    public IReadOnlyList<string> IcChoices => _selectorPublication is null
        ? []
        : ActiveWorkflowOwner switch
        {
            WorkflowInspectionOwner.Merge when IsAbMergeContextActive =>
                GetPublishedWorkflowIcChoices(ExperienceIds.AbMerge),
            WorkflowInspectionOwner.Merge => WorkflowSelectorProjection.PageIcChoices(_selectorPublication, ShellPage.Merge),
            WorkflowInspectionOwner.Replace => WorkflowSelectorProjection.PageIcChoices(_selectorPublication, ShellPage.Replace),
            null => _selectorPublication.IcIds,
            _ => throw new InvalidOperationException("Unknown workflow inspection owner."),
        };

    /// <summary>True after the canonical capability publication is ready for workflow authoring.</summary>
    public bool IsCanonicalCatalogReady => _selectorPublication is not null;

    internal ResolutionToken? SelectorResolutionToken => _selectorPublication?.ResolutionToken;

    /// <summary>True when the current publication exposes any workflow-authorable IC.</summary>
    public bool HasWorkflowAuthoringChoices => _selectorPublication?.IcIds.Count > 0;

    [ObservableProperty]
    public partial IReadOnlyList<IcNumberChoiceViewModel> NumberSelectionChoices { get; set; } = [];

    /// <summary>Gets or sets the selected displayed IC-count choice while retaining its planner token.</summary>
    public IcNumberChoiceViewModel? SelectedNumberChoice
    {
        get => WorkflowSelectorProjection.FindNumberChoice(NumberSelectionChoices, SelectedNumber);
        set
        {
            if (value is not null)
            {
                SelectedNumber = value.Token;
            }
        }
    }

    public string SelectedIc
    {
        get => _selectedIc;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                if (!_isPublishingCanonicalCatalogChoices)
                {
                    OnPropertyChanged(nameof(SelectedIc));
                }
                return;
            }

            if (SetProperty(ref _selectedIc, value))
            {
                OnPropertyChanged(nameof(DeviceContextStatus));
                if (_isActivatingWorkflowPageContext)
                {
                    return;
                }

                WorkflowInspectionOwner? owner = ActiveWorkflowOwner;
                StoreWorkflowPageContext(owner, value, SelectedNumber);
                OnSelectedIcChanged(value, owner);
            }
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DeviceContextStatus))]
    public partial string SelectedNumber { get; set; } = IcNumberSelectionTokens.SingleChip;

    public string DeviceContextStatus => IsNumberSelectorVisible
        ? $"{_stateBindings.DisplayedDeviceIc()} / {_stateBindings.DisplayedDeviceNumber()}: {_stateBindings.DisplayedDeviceContextRefreshSummary()}"
        : $"{_stateBindings.DisplayedDeviceIc()}: {_stateBindings.DisplayedDeviceContextRefreshSummary()}";

    public bool IsNumberSelectorVisible => _stateBindings.IsRunInProgress()
        ? _stateBindings.ActiveRunShowsNumberSelector()
        : ShouldShowNumberSelectorForSelectedPage();

    public bool IsNumberSelectorPlaceholderVisible =>
        (_stateBindings.IsRunInProgress() || _stateBindings.SelectedPage() is ShellPage.Merge or ShellPage.Replace) &&
        !IsNumberSelectorVisible;

    public bool IsDeviceContextSelectionVisible => !_stateBindings.IsRunInProgress();

    public bool IsDeviceContextNumberSelectionVisible =>
        IsNumberSelectorVisible && !_stateBindings.IsRunInProgress();

    public bool IsDeviceContextFamilyBadgeVisible =>
        !_stateBindings.IsRunInProgress() && HasSelectedIcFamily;

    /// <summary>Owner-defined IC-family relationship shown without changing firmware maps.</summary>
    public CapabilityFamilySummary SelectedIcFamilySummary =>
        string.IsNullOrWhiteSpace(SelectedIc)
            ? EmptyFamilySummary
            : _compositionServices.Capabilities.GetIcFamilySummary(SelectedIc);

    /// <summary>Localized label for an owner-defined IC family.</summary>
    public string SelectedIcFamilyLabel => Text.GetIcFamilyLabel(SelectedIcFamilySummary.Relationship);

    public string SelectedIcFamilyTooltip => Text.GetIcFamilyTooltip(SelectedIcFamilySummary);

    /// <summary>True when the selected IC has an owner-defined family relation.</summary>
    public bool HasSelectedIcFamily => SelectedIcFamilySummary.FamilyId is not null;

    public string SelectedIcDetailFamily => Text.GetIcDetailFamilyValue(SelectedIcFamilySummary);

    /// <summary>Owner-declared fact reuse scope shown inside the IC selector detail card.</summary>
    public string SelectedIcDetailReuse => Text.GetIcDetailReuseValue(SelectedIcFamilySummary);

    internal bool IsPublishedWorkflowAuthorable(string icId, string workflowId)
    {
        return !string.IsNullOrWhiteSpace(icId) && _selectorPublication is { } publication &&
            publication.IsWorkflowAuthorable(icId, workflowId);
    }

    internal IReadOnlyList<CapabilityTopologyChoice> GetPublishedAbMergeTopologyChoices(
        string icId)
    {
        return string.IsNullOrWhiteSpace(icId) || _selectorPublication is null
            ? []
            : _selectorPublication.GetAbMergeTopologyChoices(icId);
    }

    public string SelectedIcDetailRuntime => string.IsNullOrWhiteSpace(SelectedIc)
        ? string.Empty
        : Text.GetIcDetailRuntimeValue(
            _merge.IsStandardMergeSupported,
            _merge.IsAbMergeSupported,
            IsPublishedWorkflowAuthorable(SelectedIc, ExperienceIds.CtrlRamReplace),
            IsPublishedWorkflowAuthorable(SelectedIc, ExperienceIds.GeneralReplace));

    /// <summary>Evidence summary shown without badge clusters.</summary>
    public string SelectedIcDetailEvidence => string.IsNullOrWhiteSpace(SelectedIc)
        ? string.Empty
        : Text.GetIcDetailEvidenceValue(
            _compositionServices.Capabilities.GetReplaceWorkflowReadiness(SelectedIc, ExperienceIds.CtrlRamReplace),
            _compositionServices.Capabilities.GetReplaceWorkflowReadiness(SelectedIc, ExperienceIds.GeneralReplace));

    public string SelectedIcDetailSupport => string.IsNullOrWhiteSpace(SelectedIc)
        ? string.Empty
        : Text.GetIcDetailSupportValue(_merge.IsAbMergeSupported);

    public string SelectedIcDetailAutomationText => string.IsNullOrWhiteSpace(SelectedIc)
        ? string.Empty
        : string.Join(
            Environment.NewLine,
            SelectedIc,
            $"{Text.IcDetailFamilyLabel}: {SelectedIcDetailFamily}",
            $"{Text.IcDetailReuseLabel}: {SelectedIcDetailReuse}",
            $"{Text.IcDetailRuntimeLabel}: {SelectedIcDetailRuntime}",
            $"{Text.IcDetailEvidenceLabel}: {SelectedIcDetailEvidence}",
            $"{Text.IcDetailSupportLabel}: {SelectedIcDetailSupport}");

    internal bool IsWorkflowLoaded { get; private set; }

    internal bool IsLoadingWorkflow { get; private set; }

    internal void PublishCanonicalCatalogState()
    {
        if (IsCanonicalCatalogReady)
        {
            return;
        }

        CapabilitySelectorPublication publication =
            _compositionServices.Capabilities.GetSelectorPublication();
        _selectorPublication = publication;
        _selectedIc = publication.DefaultIcId ?? string.Empty;
        InitializeWorkflowPageContexts(publication.DefaultIcId);
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(IcChoices)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(SelectedIc)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(IsCanonicalCatalogReady)));
        PresentationObserver.Invoke(() => OnPropertyChanged(nameof(HasWorkflowAuthoringChoices)));
    }

    internal bool ShouldShowNumberSelectorForSelectedPage()
    {
        return _stateBindings.SelectedPage() == ShellPage.Replace ||
            (IsAbMergeContextActive && _merge.HasAbMergeTopologyChoices);
    }

    internal void EnsureWorkflowLoaded(
        CapabilitySelectorPublication? selectorPublication = null)
    {
        CapabilitySelectorPublication publication = selectorPublication ??
            _compositionServices.Capabilities.GetSelectorPublication();
        if (_selectorPublication is null ||
            _selectorPublication.ResolutionToken != publication.ResolutionToken)
        {
            if (IsWorkflowLoaded)
            {
                RefreshCanonicalCatalogState(publication);
            }
            else
            {
                ApplySelectorPublication(publication);
            }
        }

        if (IsWorkflowLoaded || !HasWorkflowAuthoringChoices)
        {
            return;
        }

        IsLoadingWorkflow = true;
        try
        {
            RefreshNumberChoicesForSelectedIc();
            if (ActiveWorkflowOwner == WorkflowInspectionOwner.Merge)
            {
                RefreshGeneralMergeDefaults(GetWorkflowPageIc(WorkflowInspectionOwner.Merge));
            }
            if (_replace.GeneralReplaceMappings.Count == 0)
            {
                _replace.AddGeneralReplaceMapping();
            }
            if (_merge.GeneralMergeMappings.Count == 0)
            {
                _merge.AddGeneralMergeMapping();
            }
            IsWorkflowLoaded = true;
        }
        finally
        {
            IsLoadingWorkflow = false;
        }
    }

    internal void RefreshNumberChoicesForSelectedIc()
    {
        string icId = ActiveWorkflowOwner is { } owner ? GetWorkflowPageIc(owner) : SelectedIc;
        IReadOnlyList<IcNumberChoiceViewModel> choices = GetPublishedNumberDisplayChoices(icId);
        NumberSelectionChoices = choices;
        string number = WorkflowSelectorProjection.Number(choices, SelectedNumber);
        if (choices.Count == 0 || number != SelectedNumber)
        {
            SetRetainedNumber(number);
            StoreWorkflowPageContext(ActiveWorkflowOwner, SelectedIc, SelectedNumber);
        }
        OnPropertyChanged(nameof(SelectedNumberChoice));
    }

    private IReadOnlyList<IcNumberChoiceViewModel> GetPublishedNumberDisplayChoices(string icId)
    {
        return _selectorPublication is null || string.IsNullOrWhiteSpace(icId)
            ? []
            : UiCompositionRunner.GetNumberSelectionChoices(_selectorPublication, icId, ResolveNumberWorkflowId());
    }

    internal void RefreshCanonicalCatalogState()
    {
        CapabilitySelectorPublication publication =
            _compositionServices.Capabilities.GetSelectorPublication();
        RefreshCanonicalCatalogState(publication);
    }

    private void RefreshCanonicalCatalogState(CapabilitySelectorPublication publication)
    {
        if (_selectorPublication is not null &&
            _selectorPublication.ResolutionToken == publication.ResolutionToken)
        {
            return;
        }

        bool workflowWasLoaded = IsWorkflowLoaded;
        if (workflowWasLoaded && ActiveWorkflowOwner is { } validatingOwner)
        {
            ValidateWorkflowContextRefresh(publication, WorkflowPage(validatingOwner));
        }
        ApplySelectorPublication(publication);
        if (workflowWasLoaded)
        {
            _merge.InvalidateAuthoringSessions();
            _replace.InvalidateCanonicalCatalogSessions();
            InvalidateFirmwareInspection(clearBaseProjection: true, clearSlotProjections: true);
            _replace.InvalidateCtrlRamFirmwareVersionContextState();
            // A fresh token invalidates both page projections even when the
            // retained selector values did not change. The active page is
            // rebuilt below; the hidden page is rebuilt on its next activation.
            _mergeWorkflowContextNeedsRefresh = true;
            _replaceWorkflowContextNeedsRefresh = true;
        }
        if (!workflowWasLoaded || !HasWorkflowAuthoringChoices)
        {
            _stateBindings.RefreshCommandState();
            if (workflowWasLoaded)
            {
                if (ActiveWorkflowOwner == WorkflowInspectionOwner.Merge)
                {
                    _merge.RefreshMergeMemoryMapState(refreshAuthoring: false);
                    _merge.PublishFullContext();
                }
                else if (ActiveWorkflowOwner == WorkflowInspectionOwner.Replace)
                {
                    _replace.PublishFullContext();
                }
            }
            PublishRefreshedSharedContext();
            return;
        }

        WorkflowInspectionOwner? activeOwner = ActiveWorkflowOwner;
        if (activeOwner is null)
        {
            _stateBindings.RefreshCommandState();
            return;
        }

        RefreshContextState(
            activeOwner,
            preserveReplaceSlotFiles: activeOwner == WorkflowInspectionOwner.Replace,
            selectorPublication: publication);
        SetWorkflowContextNeedsRefresh(WorkflowPage(activeOwner.Value), false);
        RefreshRetainedFirmwareInspections(activeOwner.Value);
    }

    private void RefreshRetainedFirmwareInspections(
        WorkflowInspectionOwner owner)
    {
        WorkflowInspectionContext context = InspectionContext(owner);
        string icId = GetWorkflowPageIc(owner);
        if (!IsPublishedWorkflowAuthorable(icId, context.Mode) ||
            !InspectionSlots(context).Any(static slot => slot.HasFile))
        {
            return;
        }

        _ = owner == WorkflowInspectionOwner.Merge
            ? RefreshSelectedMergeFirmwareInspectionsAsync()
            : RefreshSelectedFirmwareInspectionsAsync(
                context,
                InspectionSlots(context),
                applyVerifiedContextSlotId: null,
                CancellationToken.None);
    }

    private void PublishActiveSelectorState(string icId, string number)
    {
        PublishCanonicalCatalogIcChoices();
        _isActivatingWorkflowPageContext = true;
        try
        {
            _selectedIc = icId;
            OnPropertyChanged(nameof(SelectedIc));
            OnPropertyChanged(nameof(DeviceContextStatus));
            NumberSelectionChoices = GetPublishedNumberDisplayChoices(icId);
            SelectedNumber = number;
            OnPropertyChanged(nameof(SelectedNumberChoice));
        }
        finally
        {
            _isActivatingWorkflowPageContext = false;
        }
    }

    private void PublishCurrentCatalogChoices()
    {
        OnPropertyChanged(nameof(IsCanonicalCatalogReady));
        OnPropertyChanged(nameof(HasWorkflowAuthoringChoices));
    }

    private void PublishCanonicalCatalogIcChoices()
    {
        _isPublishingCanonicalCatalogChoices = true;
        try
        {
            OnPropertyChanged(nameof(IcChoices));
        }
        finally
        {
            _isPublishingCanonicalCatalogChoices = false;
        }
    }

    internal void ApplyAcceptedReplaceModeContext()
    {
        RecordAcceptedModeSelection(_replace.SelectedReplaceMode, "replace");
        ActivateReplaceModeNumberContext();
        InvalidateFirmwareNumberMismatch();
        InvalidateFirmwareInspection(WorkflowInspectionOwner.Replace);
        _replace.InvalidateCtrlRamFirmwareVersionContextState();
        RefreshNumberChoicesForSelectedIc();
        RefreshAcceptedReplaceModeContextState();
        if (!TryRefreshRetainedReplaceFirmwareInspectionsIfStale() &&
            ReplaceBaseSlot.CurrentInspectionProjection is null)
        {
            RefreshCtrlRamDisplayFromInspection();
        }
    }

    private bool IsAbMergeContextActive =>
        _stateBindings.SelectedPage() == ShellPage.Merge && _merge.IsAbCodeMergeModeSelected;

    private void OnSelectedIcChanged(string value, WorkflowInspectionOwner? owner)
    {
        ObservePickerContextTransition();
        _recordActivity(new SystemActivityDraft(
            SystemActivityCodes.IcSelected,
            SystemActivityImportance.Debug,
            SystemActivityCategory.Workflow,
            SystemActivitySeverity.Information,
            value));
        InvalidateFirmwareNumberMismatch();
        AcceptedFirmwareMismatchSelection? acceptedMismatch = ConsumeAcceptedFirmwareMismatchSelection();
        InvalidateFirmwareInspection(
            owner,
            clearBaseProjection: owner is null or WorkflowInspectionOwner.Replace,
            clearSlotProjections: true);
        if (owner is null or WorkflowInspectionOwner.Replace)
        {
            _replace.InvalidateCtrlRamFirmwareVersionContextState();
        }
        if (owner == WorkflowInspectionOwner.Merge)
        {
            _ = _merge.StageAuthorableModeForCatalogReconciliation(
                workflowId => IsPublishedWorkflowAuthorable(value, workflowId));
        }
        bool replaceModeReconciled = owner == WorkflowInspectionOwner.Replace &&
            _replace.StageAuthorableModeForCatalogReconciliation(
                workflowId => IsPublishedWorkflowAuthorable(value, workflowId));
        if (replaceModeReconciled)
        {
            ActivateReplaceModeNumberContext();
        }

        IsRefreshingFirmwareInspectionContext = true;
        try
        {
            RefreshNumberChoicesForSelectedIc();
        }
        finally
        {
            IsRefreshingFirmwareInspectionContext = false;
        }

        RefreshContextState(
            owner,
            resetRunResult: true,
            preserveReplaceSlotFiles: owner == WorkflowInspectionOwner.Replace &&
                acceptedMismatch?.Context.Owner == WorkflowInspectionOwner.Replace);
        WorkflowInspectionContext? refreshContext = acceptedMismatch is { } accepted
            ? InspectionContext(accepted.Context.Owner)
            : ActiveInspectionContext;
        string? acceptedMismatchSlotId = null;
        if (acceptedMismatch is { } selection &&
            refreshContext is { } retainedContext &&
            FindInspectionSlot(retainedContext, selection.SlotId) is { } acceptedSlot &&
            string.Equals(acceptedSlot.FilePath, selection.Path, StringComparison.Ordinal))
        {
            acceptedMismatchSlotId = selection.SlotId;
        }
        else if (acceptedMismatch is { } missingSelection)
        {
            _showToast(
                Text.ContextUpdatedToastTitle,
                Text.FormatFirmwareSelectionNotRetainedToast(Path.GetFileName(missingSelection.Path)));
        }

        _ = refreshContext?.Owner switch
        {
            WorkflowInspectionOwner.Merge => RefreshSelectedMergeFirmwareInspectionsAsync(acceptedMismatchSlotId),
            WorkflowInspectionOwner.Replace => RefreshSelectedReplaceFirmwareInspectionsAsync(acceptedMismatchSlotId),
            null => Task.CompletedTask,
            _ => throw new InvalidOperationException("Unknown workflow inspection owner."),
        };
        StoreWorkflowPageContext(owner, SelectedIc, SelectedNumber);
    }

    partial void OnSelectedNumberChanged(string value)
    {
        ObservePickerContextTransition();
        if (_isActivatingWorkflowPageContext)
        {
            OnPropertyChanged(nameof(SelectedNumberChoice));
            return;
        }

        WorkflowInspectionOwner? owner = ActiveWorkflowOwner;
        StoreWorkflowPageContext(owner, SelectedIc, value);
        InvalidateFirmwareNumberMismatch();
        if (IsRefreshingFirmwareInspectionContext)
        {
            if (owner is null or WorkflowInspectionOwner.Replace)
            {
                _replace.InvalidateCtrlRamFirmwareVersionContextState();
            }
            OnPropertyChanged(nameof(SelectedNumberChoice));
            return;
        }

        _recordActivity(new SystemActivityDraft(
            SystemActivityCodes.NumberSelected,
            SystemActivityImportance.Debug,
            SystemActivityCategory.Workflow,
            SystemActivitySeverity.Information,
            value,
            SelectedIc));

        bool clearSlotProjections = owner is not WorkflowInspectionOwner.Replace &&
            _merge.IsAbCodeMergeModeSelected && _merge.HasAbMergeTopologyChoices;
        InvalidateFirmwareInspection(owner, clearSlotProjections: clearSlotProjections);
        if (owner is null or WorkflowInspectionOwner.Replace)
        {
            _replace.InvalidateCtrlRamFirmwareVersionContextState();
        }
        OnPropertyChanged(nameof(SelectedNumberChoice));
        RefreshContextState(
            owner,
            resetRunResult: true,
            preserveReplaceSlotFiles: owner is null or WorkflowInspectionOwner.Replace);
        if (owner is not WorkflowInspectionOwner.Replace)
        {
            RefreshAbMergeInputsAfterTopologyChange();
        }
        if (owner == WorkflowInspectionOwner.Merge)
        {
            return;
        }
        if (ActiveInspectionContext is { IsCtrlRamReplace: true } context &&
            InspectionSlots(context).Any(static slot => slot.HasFile))
        {
            _ = RefreshSelectedReplaceFirmwareInspectionsAsync();
        }
        else if (!IsApplyingFirmwareInspectionContext)
        {
            RefreshCtrlRamDisplayFromInspection();
        }
    }

    private void RefreshAbMergeInputsAfterTopologyChange()
    {
        if (ActiveInspectionContext is { IsAbMerge: true } &&
            _merge.HasAbMergeTopologyChoices &&
            _merge.MergeSlots.Any(slot => slot.HasFile))
        {
            _ = RefreshSelectedMergeFirmwareInspectionsAsync();
        }
    }

}
