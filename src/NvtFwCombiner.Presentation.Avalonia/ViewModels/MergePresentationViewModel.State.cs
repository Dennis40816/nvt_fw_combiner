using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class MergePresentationViewModel
{
    private const string NormalMergeMode = ExperienceIds.StandardMerge;
    private const string AbCodeMergeMode = ExperienceIds.AbMerge;
    private const string GeneralMergeMode = ExperienceIds.GeneralMerge;
    private readonly Dictionary<string, CompiledAuthoringInputBinding> _abMergeBindingsByAddressSpace = new(StringComparer.Ordinal);
    private readonly Dictionary<string, FirmwareSlotViewModel> _abMergeSlotsByAddressSpace = new(StringComparer.Ordinal);
    private readonly AuthoringSessionState _standardMergeSession = new(ExperienceIds.StandardMerge);
    private readonly AuthoringSessionState _abMergeSession = new(ExperienceIds.AbMerge);
    private AuthoringSessionState _generalMergeSession = new(ExperienceIds.GeneralMerge);
    private readonly ObservableCollection<string> _mergeModeChoices = [];
    private string? _abMergeTopologyChoicesIcId;
    private readonly MergeStateBindings _stateBindings;
    internal FirmwareSlotViewModel MergeDpSlot { get; } = ShellTextResources.Neutral.MergeDpCard.Create(
        CompositionSlotIds.MergeDp, CompositionAddressSpaceIds.DpInput, isOptional: false);
    internal FirmwareSlotViewModel MergeTpSlot { get; } = ShellTextResources.Neutral.MergeTpCard.Create(
        CompositionSlotIds.MergeTp, CompositionAddressSpaceIds.TpInput, isOptional: false);
    internal FirmwareSlotViewModel MergeLdcSlot { get; } = ShellTextResources.Neutral.MergeLdcCard.Create(
        CompositionSlotIds.MergeLdc, CompositionAddressSpaceIds.LdcInput, isOptional: true);
    internal IReadOnlyList<FirmwareSlotViewModel> StandardMergeSlots => field ??= [MergeDpSlot, MergeTpSlot, MergeLdcSlot];

    private readonly Dictionary<string, WorkflowRunState> _runStates = new(StringComparer.Ordinal)
    {
        [NormalMergeMode] = new(),
        [AbCodeMergeMode] = new(),
        [GeneralMergeMode] = new(),
    };

    internal IEnumerable<WorkflowRunState> RunStates => _runStates.Values;
    internal WorkflowRunState RunState => GetRunState(SelectedMergeMode);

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

    public CapabilityWorkflowReadiness? SelectedMergeWorkflowReadiness =>
        HasSelectedIc && !string.IsNullOrWhiteSpace(SelectedMergeMode)
            ? _compositionServices.Capabilities.GetWorkflowReadiness(SelectedIc, SelectedMergeMode,
                GetAuthoringSession(SelectedMergeMode)?.CurrentSnapshot?.SelectedRouteId)
            : null;

    public WorkflowEvidenceBadge ModeEvidence => WorkflowEvidenceBadge.From(SelectedMergeWorkflowReadiness, Text);
    public bool IsSelectedMergeUnverified => VerificationText.IsUnverified(SelectedMergeWorkflowReadiness);
    public string OutputVerificationNotice => VerificationText.OutputNotice(Text, SelectedMergeWorkflowReadiness);

    internal ActiveSessionSnapshot? CurrentIssueSession =>
        GetAuthoringSession(SelectedMergeMode)?.CurrentSnapshot is { } snapshot &&
        HasSelectedIc && snapshot.SelectedIc == SelectedIc
            ? snapshot : null;

    private AuthoringSessionState? GetAuthoringSession(string mode)
    {
        return mode switch
        {
            NormalMergeMode => _standardMergeSession,
            AbCodeMergeMode => _abMergeSession,
            GeneralMergeMode => _generalMergeSession,
            _ => null,
        };
    }

    internal CompositionRunContext CaptureRunContext(string mode, bool build = false)
    {
        AuthoringSessionState? session = GetAuthoringSession(mode);
        ActiveSessionSnapshot? snapshot = session?.CurrentSnapshot;
        return new CompositionRunContext(
            GetRunState(mode), mode, SelectedIc, SelectedNumber,
            mode == AbCodeMergeMode && HasAbMergeTopologyChoices,
            _stateBindings.DeviceContextRefreshSummary(), snapshot, session,
            snapshot is null ? null : session!.CapturePublicationLease(
                build ? AuthoringDerivedResultKind.Build : AuthoringDerivedResultKind.Preview));
    }

    private string _selectedMergeMode = NormalMergeMode;
    private bool _isApplyingGeneralMergeInitializer;
    private string? _catalogReconciliationPreviousMode;

    public IReadOnlyList<string> MergeModeChoices => _mergeModeChoices;

    public PlanningCardText MergePreview => Text.MergePreview;

    private readonly ResettableObservableCollection<FirmwareSlotViewModel> _mergeSlots = [];
    public ObservableCollection<FirmwareSlotViewModel> MergeSlots => _mergeSlots;

    public ResettableObservableCollection<CapabilityTopologyChoice> AbMergeTopologyChoices { get; } = [];

    public OutputLayoutPresentationViewModel OutputLayout { get; } = new();

    public ObservableCollection<GeneralMergeMappingViewModel> GeneralMergeMappings { get; } = [];

    public string SelectedMergeMode
    {
        get => _selectedMergeMode;
        set => SelectMergeMode(value);
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MergeReadinessStatus))]
    [NotifyPropertyChangedFor(nameof(CanBuildMerge))]
    public partial string GeneralMergeOutputLength { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MergeReadinessStatus))]
    [NotifyPropertyChangedFor(nameof(CanBuildMerge))]
    public partial string GeneralMergeOutputFillByte { get; set; } = string.Empty;

    public string StandardMergeOutputFileName => HasSelectedIc
        ? ResolveAcceptedOutputFileName(
            _standardMergeSession.CurrentSnapshot,
            _compositionServices.Capabilities.GetStandardMergeProfileSummaries().FirstOrDefault(profile =>
                StringComparer.Ordinal.Equals(profile.IcId, SelectedIc))?
                .DefaultOutputFileName ?? "nvt-fw-combiner-standard-merge.bin")
        : string.Empty;

    public string GeneralMergeOutputFileName => HasSelectedIc
        ? ResolveAcceptedOutputFileName(
            _generalMergeSession.CurrentSnapshot,
            GeneralMergeAuthoringUseCase.GetDefaultOutputFileName(SelectedIc))
        : string.Empty;

    public string AbMergeOutputFileName => HasSelectedIc
        ? ResolveAcceptedOutputFileName(
            _abMergeSession.CurrentSnapshot,
            _compositionServices.Capabilities
                .GetAbMergeProfileSummaries()
                .FirstOrDefault(profile => StringComparer.Ordinal.Equals(profile.IcId, SelectedIc))?
                .DefaultOutputFileName ?? "nvt-fw-combiner-ab-output.bin")
        : string.Empty;

    public string MergeOutputFileName => SelectedMergeMode switch
    {
        GeneralMergeMode => GeneralMergeOutputFileName,
        AbCodeMergeMode => AbMergeOutputFileName,
        _ => StandardMergeOutputFileName,
    };

    /// <summary>Only a nonempty name with every naming token resolved is shown.</summary>
    public bool HasResolvedMergeOutputFileName => !string.IsNullOrEmpty(MergeOutputFileName) && !MergeOutputFileName.Contains('{');

    private string ResolveAcceptedOutputFileName(
        ActiveSessionSnapshot? session,
        string fallback)
    {
        return session?.HasCurrentInputInspection == true
            ? _compositionServices.OutputNaming.ResolveAcceptedOutput(session).OutputName.FileName
            : session?.ExactCapability?.CompiledComposition.V2Details
                .OutputNamingRequirement.FileNameTemplate ?? fallback;
    }

    public string StandardMergeSupportSummary => Text.GetStandardMergeSupportSummary(
        SelectedIc,
        IsStandardMergeSupported,
        GetRequiredStandardMergeSlotLabels());

    public bool IsNormalMergeModeSelected => string.Equals(SelectedMergeMode, NormalMergeMode, StringComparison.Ordinal);

    public bool IsGeneralMergeModeSelected => string.Equals(SelectedMergeMode, GeneralMergeMode, StringComparison.Ordinal);

    public bool IsAbCodeMergeModeSelected => string.Equals(SelectedMergeMode, AbCodeMergeMode, StringComparison.Ordinal);

    public bool HasAbMergeTopologyChoices => AbMergeTopologyChoices.Count > 0;

    public bool IsAbMergeSupported =>
        HasSelectedIc && _stateBindings.IsWorkflowAuthorable(SelectedIc, AbCodeMergeMode);

    public bool IsStandardMergeSupported =>
        HasSelectedIc && _stateBindings.IsWorkflowAuthorable(SelectedIc, NormalMergeMode);

    public WorkflowInspectionLifecycle Inspection => InspectionLifecycles[SelectedMergeMode];
    internal WorkflowInspectionSet InspectionLifecycles { get; }

    private int GeneralMappingIssueCount => GeneralMergeAdmission is { IsAdmitted: false } admission
        ? admission.Issues.Count : GeneralMergeMappings.Count(static row => row.HasIssue);

    public string MergeReadinessStatus => !HasSelectedIc
        ? Text.NotAvailableLabel
        : Inspection.IsRunning
        ? Text.FirmwareInspectionLoadingStatus
        : IsAbCodeMergeModeSelected
            ? Text.GetAbMergeReadinessStatus(
                SelectedIc,
                IsAbMergeSupported,
                MergeSlots.Count(static slot => !slot.IsOptional && slot.HasFile),
                [.. MergeSlots.Where(static slot => !slot.IsOptional)
                    .Select(static slot => slot.Title.Replace(" BIN", "", StringComparison.Ordinal))],
                MergeIssuePresentationViewModel.CountInputErrors(
                    MergeSlots, Issues.Projection.Model).Errors,
                MergeSlots.Count(static slot => slot.IsInputInspectionWarning), MergeSlots)
            : IsGeneralMergeModeSelected && Issues.HasGeneralMergeInitializerIssue ? Issues.GeneralMergeInitializerIssueMessage
            : IsGeneralMergeModeSelected && GeneralMappingIssueCount > 0
                ? Text.Format("GeneralMergeBlocked", GeneralMappingIssueCount)
            : !IsGeneralMergeModeSelected && Issues.Projection.Model is { ErrorCount: > 0 } issues
                ? Text.FormatBlockedByInputIssues(issues.ErrorCount)
            : Text.GetMergeReadinessStatus(
                SelectedMergeMode, SelectedIc, GetRequiredStandardMergeSlotLabels(),
                IsStandardMergeSupported, GeneralMergeMappings.Count(mapping => mapping.HasFile));

    public bool CanBuildMerge => CanRunMerge();

    public CapabilityActionBlocker? PrimaryBuildBlocker => BuildAvailability.PrimaryBlocker;

    public CapabilityActionAvailability BuildAvailability => Actions.Build;

    /// <summary>Gets what the selected mode can start, before the screen-busy checks.</summary>
    internal AuthoringActions Actions
    {
        get
        {
            ActiveSessionSnapshot? session = GetAuthoringSession(SelectedMergeMode)?.CurrentSnapshot;
            bool matchesIc = HasSelectedIc && StringComparer.Ordinal.Equals(session?.SelectedIc, SelectedIc);
            return SelectedMergeMode switch
            {
                GeneralMergeMode => CapabilityActionReadinessResolver.ResolveActions(session, GeneralMergeMode,
                    HasSelectedIc && _generalMergeDraft is not null, _generalMergeActionReadiness),
                AbCodeMergeMode => CapabilityActionReadinessResolver.ResolveActions(session, AbCodeMergeMode,
                    matchesIc && IsAbMergeSupported && ReferenceEquals(session, _abMergeReadinessSession) &&
                        (!HasAbMergeTopologyChoices || GetSelectedAbMergeTopologyToken() is not null),
                    _abMergeActionReadiness),
                _ => CapabilityActionReadinessResolver.ResolveActions(session, NormalMergeMode,
                    matchesIc && IsNormalMergeModeSelected, currentReadiness: null),
            };
        }
    }

    public IRelayCommand AddGeneralMergeMappingCommand { get; }

    public IAsyncRelayCommand PreviewMergeCommand { get; }

    public IAsyncRelayCommand BuildMergeCommand { get; }

    internal IReadOnlyDictionary<string, string> AbMergeAddressSpaceBySlotId => _abMergeBindingsByAddressSpace.Values
        .ToDictionary(static input => input.SlotId, static input => input.AddressSpaceId, StringComparer.Ordinal);

    internal IEnumerable<FirmwareSlotViewModel> AbMergeSlots => _abMergeSlotsByAddressSpace
        .Where(pair => _abMergeBindingsByAddressSpace.ContainsKey(pair.Key))
        .Select(static pair => pair.Value);

    internal IReadOnlyDictionary<string, FirmwareSlotViewModel> AbMergeSlotsByAddressSpace =>
        _abMergeSlotsByAddressSpace;

    internal string SelectedIc => _stateBindings.SelectedIc();

    private bool HasSelectedIc => !string.IsNullOrWhiteSpace(SelectedIc);

    private string SelectedNumber => _stateBindings.SelectedNumber();

    private ReportPresentationViewModel Reports => _stateBindings.Reports();

    private Task RunCompositionAsync(
        CompositionRunContext context,
        bool build,
        CompositionRunWork run,
        Action<string, string> loadErrorReport)
    {
        return Issues.RunCompositionAsync(_stateBindings.RunCompositionAsync, context, build, run, loadErrorReport);
    }

    internal void SelectMergeMode(string mode)
    {
        if (!MergeModeChoices.Contains(mode, StringComparer.Ordinal) ||
            string.Equals(_selectedMergeMode, mode, StringComparison.Ordinal))
        {
            return;
        }

        InvalidateInspections(_selectedMergeMode);
        _selectedMergeMode = mode;
        _stateBindings.PublishAcceptedModeContext();
        _stateBindings.RefreshNumberChoices();
        if (!HasSelectedIc)
        {
            PublishAcceptedModeContext();
            RefreshCommandState();
            return;
        }

        RefreshMergeSlotRequirements();
        if ((IsNormalMergeModeSelected || IsAbCodeMergeModeSelected) &&
            MergeSlots.Any(static slot => slot.HasFile))
        {
            _ = _stateBindings.RefreshSelectedFirmwareInspections();
        }

        RefreshMergeMemoryMapState();
        PublishAcceptedModeContext();
        RefreshCommandState();
    }

    internal bool StageAuthorableModeForCatalogReconciliation(
        Func<string, bool> isAuthorable)
    {
        string nextMode = WorkflowSelectorProjection.Mode(ShellPage.Merge, _selectedMergeMode, isAuthorable);
        if (string.Equals(_selectedMergeMode, nextMode, StringComparison.Ordinal))
        {
            return false;
        }

        _catalogReconciliationPreviousMode = _selectedMergeMode;
        _selectedMergeMode = nextMode;
        return true;
    }

    internal bool StageModeForWorkflowNavigation(string mode, bool isAuthorable)
    {
        if (!isAuthorable ||
            !WorkflowPageModeCatalog.ForPage(ShellPage.Merge)
                .Contains(mode, StringComparer.Ordinal) ||
            string.Equals(_selectedMergeMode, mode, StringComparison.Ordinal))
        {
            return false;
        }

        _selectedMergeMode = mode;
        return true;
    }

    internal void RestoreStagedWorkflowNavigationMode(string mode)
    {
        _selectedMergeMode = mode;
    }

    internal void CommitStagedWorkflowNavigationMode(string previousMode)
    {
        if (!string.IsNullOrWhiteSpace(previousMode))
        {
            InvalidateInspections(previousMode);
        }
        PublishCatalogReconciledMergeMode();
    }

    internal void PublishCatalogReconciledMergeMode()
    {
        PublishFullContext();
    }

    internal void RefreshContextState()
    {
        if (_ruleIc is not null && _ruleIc != SelectedIc)
        {
            SetCurrentRule(null, null);
        }
        if (_scriptSkips.Ic != SelectedIc)
        {
            _scriptSkips.Skipped = [];
        }
        RefreshMergeSlotRequirements();
        RefreshMergeMemoryMapState();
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
        if (IsAbDummyDpPromptOpen &&
            (!IsAbCodeMergeModeSelected || _dummyPromptIc != SelectedIc ||
                _dummyPromptNumber != SelectedNumber))
        {
            CancelAbDummyDp();
        }
        if (includeModeChoices && _catalogReconciliationPreviousMode is { } previousMode)
        {
            if (previousMode.Length > 0)
            {
                InvalidateInspections(previousMode);
            }
            _catalogReconciliationPreviousMode = null;
        }
        if (includeModeChoices)
        {
            ReconcileMergeModeChoices();
        }
        OnPropertyChanged(nameof(SelectedMergeMode));
        OnPropertyChanged(nameof(Inspection));
        OnPropertyChanged(nameof(IsStandardMergeSupported));
        OnPropertyChanged(nameof(IsAbMergeSupported));
        OnPropertyChanged(nameof(IsNormalMergeModeSelected));
        OnPropertyChanged(nameof(IsGeneralMergeModeSelected));
        OnPropertyChanged(nameof(IsAbCodeMergeModeSelected));
        OnPropertyChanged(nameof(IsSelectedMergeUnverified));
        OnPropertyChanged(nameof(OutputVerificationNotice));
        OnPropertyChanged(nameof(ModeEvidence));
        OnPropertyChanged(nameof(StandardMergeSupportSummary));
        OnPropertyChanged(nameof(MergePreview));
        OnPropertyChanged(nameof(StandardMergeOutputFileName));
        OnPropertyChanged(nameof(GeneralMergeOutputFileName));
        OnPropertyChanged(nameof(MergeOutputFileName));
        OnPropertyChanged(nameof(HasResolvedMergeOutputFileName));
        OnPropertyChanged(nameof(AbMergeOutputFileName));
        OnPropertyChanged(nameof(MergeReadinessStatus));
        OnPropertyChanged(nameof(CanBuildMerge));
    }

    private void ReconcileMergeModeChoices()
    {
        string[] desired = HasSelectedIc
            ? [.. WorkflowPageModeCatalog.ForPage(ShellPage.Merge).Where(mode =>
                _stateBindings.IsWorkflowAuthorable(SelectedIc, mode))]
            : [];
        ReconcileChoices(_mergeModeChoices, desired);
    }

    private static void ReconcileChoices(
        ObservableCollection<string> choices,
        string[] desired)
    {
        for (int index = 0; index < desired.Length; index++)
        {
            if (index < choices.Count &&
                string.Equals(choices[index], desired[index], StringComparison.Ordinal))
            {
                continue;
            }

            int existingIndex = choices.IndexOf(desired[index]);
            if (existingIndex >= index)
            {
                choices.Move(existingIndex, index);
            }
            else
            {
                choices.Insert(index, desired[index]);
            }
        }

        while (choices.Count > desired.Length)
        {
            choices.RemoveAt(choices.Count - 1);
        }
    }

    internal void RefreshCommandState()
    {
        NotifyCommandStateChanged();
        _stateBindings.RefreshShellCommandState();
    }

    internal void NotifyCommandStateChanged()
    {
        NotifyRuleState();
        NotifyAbDummyDpCommandStateChanged();
        OnPropertyChanged(nameof(CanBuildMerge));
        OnPropertyChanged(nameof(PrimaryBuildBlocker));
        OnPropertyChanged(nameof(BuildAvailability));
        OnPropertyChanged(nameof(MergeReadinessStatus));
    }

    internal void NotifyOutputFileNamesChanged()
    {
        OnPropertyChanged(nameof(StandardMergeOutputFileName));
        OnPropertyChanged(nameof(GeneralMergeOutputFileName));
        OnPropertyChanged(nameof(MergeOutputFileName));
        OnPropertyChanged(nameof(HasResolvedMergeOutputFileName));
    }

    private void ApplyGeneralMergeOutputInitializer(
        string length,
        string fillByte,
        bool publishChanges)
    {
        _isApplyingGeneralMergeInitializer = true;
        try
        {
            GeneralMergeOutputLength = length;
            GeneralMergeOutputFillByte = fillByte;
        }
        finally
        {
            _isApplyingGeneralMergeInitializer = false;
        }

        if (publishChanges)
        {
            GeneralInitializerChanged();
        }
    }

    partial void OnGeneralMergeOutputLengthChanged(string value)
    {
        GeneralInitializerChanged();
    }

    partial void OnGeneralMergeOutputFillByteChanged(string value)
    {
        GeneralInitializerChanged();
    }

    private void GeneralInitializerChanged()
    {
        if (_isApplyingGeneralMergeInitializer ||
            _stateBindings.IsWorkflowLoading() ||
            !_stateBindings.IsWorkflowLoaded())
        {
            return;
        }

        RefreshMergeMemoryMapState();
        _stateBindings.ResetRunResult(CaptureRunContext(GeneralMergeMode));
        RefreshCommandState();
    }
}
