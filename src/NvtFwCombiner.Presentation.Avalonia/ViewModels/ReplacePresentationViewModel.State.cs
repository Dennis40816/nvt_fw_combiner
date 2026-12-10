using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ReplacePresentationViewModel
{
    private const string CtrlRamReplaceMode = ExperienceIds.CtrlRamReplace;
    private const string GeneralReplaceMode = ExperienceIds.GeneralReplace;
    private readonly AuthoringSessionState _ctrlRamReplaceSession = new(ExperienceIds.CtrlRamReplace);
    private readonly AuthoringSessionState _generalReplaceSession = new(ExperienceIds.GeneralReplace);
    private readonly Dictionary<string, WorkflowRunState> _runStates = new(StringComparer.Ordinal)
    {
        [CtrlRamReplaceMode] = new(),
        [GeneralReplaceMode] = new(),
    };

    internal IEnumerable<WorkflowRunState> RunStates => _runStates.Values;
    internal WorkflowRunState RunState => GetRunState(SelectedReplaceMode);

    internal WorkflowRunState GetRunState(string mode)
    {
        if (!_runStates.TryGetValue(mode, out WorkflowRunState? state))
        {
            state = new WorkflowRunState();
            _runStates.Add(mode, state);
        }
        state.ApplyLanguage(Text);
        return state;
    }

    internal CompositionRunContext CaptureRunContext(string mode, bool build = false)
    {
        AuthoringSessionState? session = mode switch
        {
            CtrlRamReplaceMode => _ctrlRamReplaceSession,
            GeneralReplaceMode => _generalReplaceSession,
            _ => null,
        };
        ActiveSessionSnapshot? snapshot = session?.CurrentSnapshot;
        return new CompositionRunContext(
            GetRunState(mode), mode, SelectedIc, SelectedNumber,
            true,
            _stateBindings.DeviceContextRefreshSummary(), snapshot, session,
            snapshot is null ? null : session!.CapturePublicationLease(
                build ? AuthoringDerivedResultKind.Build : AuthoringDerivedResultKind.Preview));
    }

    private int _generalReplaceMappingCounter;
    private string _selectedReplaceMode = CtrlRamReplaceMode;
    private string? _catalogReconciliationPreviousMode;

    public IReadOnlyList<string> ReplaceModeChoices =>
        string.IsNullOrWhiteSpace(SelectedIc)
            ? []
            : Array.AsReadOnly(
            [
                .. WorkflowPageModeCatalog.ForPage(ShellPage.Replace).Where(mode =>
                    _stateBindings.IsWorkflowAuthorable(SelectedIc, mode)),
            ]);

    public IReadOnlyList<string> VisibleReplaceModeChoices => WorkflowModeDisplayConverters.GetVisibleChoices(ReplaceModeChoices);

    public PlanningCardText ReplacePreview => Text.ReplacePreview;

    /// <summary>Gets the independent General Replace base firmware slot.</summary>
    public FirmwareSlotViewModel ReplaceBaseSlot { get; } = new(
        CompositionSlotIds.ReplaceBase,
        "Reference firmware",
        "Complete source image cloned before replacement",
        FirmwareSlotKind.Base,
        addressSpaceId: CompositionAddressSpaceIds.ReferenceBase);

    public ObservableCollection<FirmwareSlotViewModel> ReplaceSlots { get; } = [];

    public ObservableCollection<FirmwareSlotGroupViewModel> ReplaceSlotGroups { get; } = [];

    public ObservableCollection<CtrlRamRegionViewModel> CtrlRamRegions { get; } = [];

    public OutputLayoutPresentationViewModel OutputLayout { get; } = new();

    internal ResettableObservableCollection<MemoryCoverageSegmentViewModel> ReplaceCoverageSegments { get; } = [];

    internal ObservableCollection<MemoryCoverageGroupViewModel> ReplaceCoverageGroups { get; } = [];

    internal ResettableObservableCollection<MemoryCoverageSegmentViewModel> CtrlRamOverview { get; } = [];
    internal ObservableCollection<MemoryFocusLaneViewModel> CtrlRamFocusLanes { get; } = [];
    internal bool HasCtrlRamFocusLayout => IsCtrlRamReplaceModeSelected && (CtrlRamFocusLanes.Count > 0 || HasCtrlRamBankView);

    internal ObservableCollection<MemoryMapRowViewModel> ReplaceMemoryRows { get; } = [];

    public ObservableCollection<GeneralReplaceMappingViewModel> GeneralReplaceMappings { get; } = [];

    internal string ReplaceMemoryRangeLabel { get; private set; } = string.Empty;

    public string SelectedReplaceMode
    {
        get => _selectedReplaceMode;
        set => SetSelectedReplaceMode(value);
    }

    public string ReplaceOutputFileName => HasSelectedIc
        ? ResolveAcceptedOutputFileName(
            SelectedReplaceMode switch
            {
                CtrlRamReplaceMode => _ctrlRamReplaceSession.CurrentSnapshot,
                GeneralReplaceMode => _generalReplaceSession.CurrentSnapshot,
                _ => null,
            },
            $"{SelectedIc.ToLowerInvariant()}-{SelectedReplaceMode}.bin")
        : string.Empty;

    public string CreateCtrlRamReplaceOutputFileName(CtrlRamFirmwareVersionDraftState? edit)
    {
        CtrlRamAuthoringTransitionResult transition =
            _compositionServices.CtrlRamAuthoring.TransitionFirmwareVersionCompilation(
                _ctrlRamReplaceSession,
                SelectedIc,
                SelectedNumber,
                CreateReplaceSlotPaths(),
                edit);
        ActiveSessionSnapshot acceptedSession = transition.Succeeded
            ? transition.Session!
            : throw new InvalidOperationException(
                string.Join("; ", transition.Issues.Select(static issue => issue.Message)));

        return ResolveAcceptedOutputFileName(
            acceptedSession,
            $"{SelectedIc.ToLowerInvariant()}-ctrlram-replace.bin");
    }

    private string ResolveAcceptedOutputFileName(
        ActiveSessionSnapshot? session,
        string fallback)
    {
        // An inspection-only session cannot name an output.
        return FirmwareInspectionProjection.IsInputInspectionOnly(session) ? fallback
            : session?.HasCurrentInputInspection == true
                ? _compositionServices.OutputNaming.ResolveAcceptedOutput(session).OutputName.FileName
                : session?.ExactCapability?.CompiledComposition.V2Details
                    .OutputNamingRequirement.FileNameTemplate ?? fallback;
    }

    public bool IsCtrlRamReplaceModeSelected => IsSelectedReplaceModeSupported &&
        string.Equals(SelectedReplaceMode, CtrlRamReplaceMode, StringComparison.Ordinal);

    public bool IsGeneralReplaceModeSelected => IsSelectedReplaceModeSupported &&
        string.Equals(SelectedReplaceMode, GeneralReplaceMode, StringComparison.Ordinal);

    public bool IsStructuredReplaceModeSelected => IsSelectedReplaceModeSupported &&
        !string.Equals(SelectedReplaceMode, GeneralReplaceMode, StringComparison.Ordinal);

    public bool IsNonCtrlRamStructuredReplaceModeSelected => IsStructuredReplaceModeSelected &&
        !IsCtrlRamReplaceModeSelected;

    public string SelectedReplaceModeDescription => Text.GetReplaceModeDescription(SelectedReplaceMode);

    /// <summary>
    /// Selected Replace workflow availability and golden-evidence state, or
    /// null when no IC is selected.
    /// </summary>
    public CapabilityWorkflowReadiness? SelectedReplaceWorkflowReadiness =>
        HasSelectedIc && !string.IsNullOrWhiteSpace(SelectedReplaceMode)
            ? SelectedReplaceMode == CtrlRamReplaceMode && IsAbCtrlRamReference
                ? AbCtrlRamReadiness
                : SelectedReplaceReadiness((SelectedReplaceMode == CtrlRamReplaceMode ? _ctrlRamReplaceSession
                    : SelectedReplaceMode == GeneralReplaceMode ? _generalReplaceSession : null)?.CurrentSnapshot)
            : null;

    // The badge and notice read the exact compiled capability, as admission and the run summary do.
    private CapabilityWorkflowReadiness SelectedReplaceReadiness(ActiveSessionSnapshot? snapshot)
    {
        return _compositionServices.Capabilities.GetWorkflowReadiness(SelectedIc, SelectedReplaceMode,
            snapshot?.SelectedRouteId, snapshot?.ExactCapability);
    }

    public bool IsSelectedReplaceUnverified => VerificationText.IsUnverified(SelectedReplaceWorkflowReadiness);

    public string OutputVerificationNotice => VerificationText.OutputNotice(Text, SelectedReplaceWorkflowReadiness);

    /// <summary>Shares the typed evidence projection with the Merge header.</summary>
    public WorkflowEvidenceBadge ModeEvidence => WorkflowEvidenceBadge.From(SelectedReplaceWorkflowReadiness, Text);
    /// <summary>Localized evidence badge for the selected Replace workflow.</summary>
    public string SelectedReplaceModeEvidenceLabel =>
        ModeEvidence.Label;

    /// <summary>Localized evidence reason and opening condition for the selected Replace workflow.</summary>
    public string SelectedReplaceModeEvidenceTooltip =>
        ModeEvidence.Tooltip;

    /// <summary>True when selected Replace has golden parity evidence.</summary>
    public bool IsSelectedReplaceModeGoldenVerified =>
        ModeEvidence.IsGoldenVerified;

    /// <summary>True when selected Replace is available with evidence still open.</summary>
    public bool IsSelectedReplaceModeEvidenceGated =>
        ModeEvidence.IsReview;

    /// <summary>True when selected Replace has no available contract.</summary>
    public bool IsSelectedReplaceModeUnavailable =>
        ModeEvidence.IsUnavailable;

    public WorkflowInspectionLifecycle Inspection => InspectionLifecycles[SelectedReplaceMode];
    internal WorkflowInspectionSet InspectionLifecycles { get; }

    public bool CanBuildReplace => CanRunReplace() &&
        (!IsCtrlRamReplaceModeSelected || HasCurrentCtrlRamActionReadiness(build: true)) &&
        (!IsGeneralReplaceModeSelected || _generalReplaceActionReadiness?.Build.IsAvailable == true);

    public CapabilityActionBlocker? PrimaryBuildBlocker => BuildAvailability.PrimaryBlocker;

    public CapabilityActionAvailability BuildAvailability => SelectedReplaceMode switch
    {
        "" => ActiveSessionBuildBlockerResolver.ResolveWorkflowSelectionPending(),
        CtrlRamReplaceMode => ActiveSessionBuildBlockerResolver.ResolveBuildAvailability(
            _ctrlRamReplaceSession.CurrentSnapshot,
            CtrlRamReplaceMode,
            _ctrlRamActionReadiness),
        GeneralReplaceMode => ActiveSessionBuildBlockerResolver.ResolveBuildAvailability(
            _generalReplaceSession.CurrentSnapshot,
            GeneralReplaceMode,
            _generalReplaceActionReadiness),
        _ => ActiveSessionBuildBlockerResolver.ResolveBuildAvailability(null, SelectedReplaceMode),
    };

    public IRelayCommand AddGeneralReplaceMappingCommand { get; }

    public IAsyncRelayCommand PreviewReplaceCommand { get; }

    public IAsyncRelayCommand BuildReplaceCommand { get; }

    /// <summary>Command that keeps the source TP firmware version for the current CtrlRAM build.</summary>
    public IRelayCommand SelectCtrlRamFirmwareVersionPreserveCommand { get; }

    /// <summary>Command that enables TP firmware version editing for the current CtrlRAM build.</summary>
    public IRelayCommand SelectCtrlRamFirmwareVersionEditCommand { get; }

    /// <summary>Command that closes the CtrlRAM firmware-version confirmation modal.</summary>
    public IRelayCommand CloseCtrlRamFirmwareVersionCommand { get; }

    private string SelectedIc => _stateBindings.SelectedIc();

    private bool HasSelectedIc => !string.IsNullOrWhiteSpace(SelectedIc);

    private string SelectedNumber => _stateBindings.SelectedNumber();

    private ReportPresentationViewModel Reports => _stateBindings.Reports();

    private bool IsSelectedReplaceModeSupported =>
        HasSelectedIc &&
        !string.IsNullOrWhiteSpace(SelectedReplaceMode) &&
        _stateBindings.IsWorkflowAuthorable(SelectedIc, SelectedReplaceMode);

    private Task RunCompositionAsync(
        CompositionRunContext context,
        bool build,
        CompositionRunWork run,
        Action<string, string> loadErrorReport)
    {
        return _stateBindings.RunCompositionAsync(context, build, run, loadErrorReport);
    }

    private void SetSelectedReplaceMode(string value)
    {
        if (!ReplaceModeChoices.Contains(value, StringComparer.Ordinal))
        {
            return;
        }

        if (string.Equals(_selectedReplaceMode, value, StringComparison.Ordinal))
        {
            return;
        }

        _selectedReplaceMode = value;
        _stateBindings.ApplyAcceptedModeContext();
        PublishAcceptedModeContext();
    }

    internal bool StageAuthorableModeForCatalogReconciliation(
        Func<string, bool> isAuthorable)
    {
        ArgumentNullException.ThrowIfNull(isAuthorable);
        string nextMode = ResolveAuthorableModeForCatalogReconciliation(isAuthorable);
        if (string.Equals(_selectedReplaceMode, nextMode, StringComparison.Ordinal))
        {
            return false;
        }

        _catalogReconciliationPreviousMode = _selectedReplaceMode;
        _selectedReplaceMode = nextMode;
        return true;
    }

    internal string ResolveAuthorableModeForCatalogReconciliation(
        Func<string, bool> isAuthorable)
    {
        ArgumentNullException.ThrowIfNull(isAuthorable);
        return !string.IsNullOrWhiteSpace(_selectedReplaceMode) &&
            isAuthorable(_selectedReplaceMode)
            ? _selectedReplaceMode
            : WorkflowPageModeCatalog.ForPage(ShellPage.Replace)
                .FirstOrDefault(isAuthorable) ?? string.Empty;
    }

    internal bool StageModeForWorkflowNavigation(string mode, bool isAuthorable)
    {
        if (!isAuthorable ||
            !WorkflowPageModeCatalog.ForPage(ShellPage.Replace)
                .Contains(mode, StringComparer.Ordinal) ||
            string.Equals(_selectedReplaceMode, mode, StringComparison.Ordinal))
        {
            return false;
        }

        _selectedReplaceMode = mode;
        return true;
    }

    internal void RestoreStagedWorkflowNavigationMode(string mode)
    {
        _selectedReplaceMode = mode;
    }

    internal void CommitStagedWorkflowNavigationMode(string previousMode)
    {
        if (!string.IsNullOrWhiteSpace(previousMode))
        {
            InspectionLifecycles[previousMode].Invalidate();
        }
        PublishCatalogReconciledReplaceMode();
    }

    internal void PublishCatalogReconciledReplaceMode()
    {
        PublishFullContext();
    }

    internal void PublishFullContext()
    {
        PublishContextCore(includeModeChoices: true);
    }

    internal void PublishAcceptedModeContext()
    {
        PublishContextCore(includeModeChoices: false);
    }

    private void PublishContextCore(bool includeModeChoices)
    {
        NotifyCtrlRamBankState();
        if (includeModeChoices && _catalogReconciliationPreviousMode is { } previousMode)
        {
            if (previousMode.Length > 0)
            {
                InspectionLifecycles[previousMode].Invalidate();
            }
            _catalogReconciliationPreviousMode = null;
        }
        OnPropertyChanged(nameof(SelectedReplaceMode));
        OnPropertyChanged(nameof(Inspection));
        OnPropertyChanged(nameof(IsCtrlRamReplaceModeSelected));
        OnPropertyChanged(nameof(IsGeneralReplaceModeSelected));
        OnPropertyChanged(nameof(IsStructuredReplaceModeSelected));
        OnPropertyChanged(nameof(IsNonCtrlRamStructuredReplaceModeSelected));
        if (includeModeChoices)
        {
            OnPropertyChanged(nameof(ReplaceModeChoices));
            OnPropertyChanged(nameof(VisibleReplaceModeChoices));
        }
        OnPropertyChanged(nameof(ReplacePreview));
        OnPropertyChanged(nameof(SelectedReplaceModeDescription));
        OnPropertyChanged(nameof(SelectedReplaceWorkflowReadiness));
        OnPropertyChanged(nameof(ModeEvidence));
        OnPropertyChanged(nameof(IsSelectedReplaceUnverified));
        OnPropertyChanged(nameof(OutputVerificationNotice));
        OnPropertyChanged(nameof(SelectedReplaceModeEvidenceLabel));
        OnPropertyChanged(nameof(SelectedReplaceModeEvidenceTooltip));
        OnPropertyChanged(nameof(IsSelectedReplaceModeGoldenVerified));
        OnPropertyChanged(nameof(IsSelectedReplaceModeEvidenceGated));
        OnPropertyChanged(nameof(IsSelectedReplaceModeUnavailable));
        OnPropertyChanged(nameof(ReplaceReadinessStatus));
        OnPropertyChanged(nameof(CanBuildReplace));
        PublishReplaceMemoryContext();
        OnPropertyChanged(nameof(CtrlRamFirmwareVersionCurrentValue));
        OnPropertyChanged(nameof(CtrlRamFirmwareVersionMetadataDetail));
        OnPropertyChanged(nameof(CtrlRamFirmwareVersionValidationDetail));
    }

    internal void NotifyOutputFileNamesChanged()
    {
        OnPropertyChanged(nameof(ReplaceOutputFileName));
    }

    internal void RefreshCommandState()
    {
        NotifyCommandStateChanged();
        _stateBindings.RefreshShellCommandState();
    }

    internal void NotifyCommandStateChanged()
    {
        ResetReplaceInputSelectionReadiness();
        NotifyCommandAvailabilityChanged();
    }

    internal void NotifyCommandAvailabilityChanged()
    {
        PreviewReplaceCommand.NotifyCanExecuteChanged();
        BuildReplaceCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(CanBuildReplace));
        OnPropertyChanged(nameof(PrimaryBuildBlocker));
        OnPropertyChanged(nameof(BuildAvailability));
        OnPropertyChanged(nameof(ReplaceReadinessStatus));
        RefreshSelectionState();
    }

    internal void InvalidateCtrlRamFirmwareVersionContextState()
    {
        InvalidateCtrlRamFirmwareVersionContext();
    }
}
