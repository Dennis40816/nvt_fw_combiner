using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Application.HexEditor;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class MainWindowViewModel
{
    private const string CtrlRamReplaceMode = ExperienceIds.CtrlRamReplace;
    private const string GeneralReplaceMode = ExperienceIds.GeneralReplace;
    private const string NormalMergeMode = ExperienceIds.StandardMerge;
    private const string AbCodeMergeMode = ExperienceIds.AbMerge;
    private const string GeneralMergeMode = ExperienceIds.GeneralMerge;
    private readonly PresentationCompositionServices _compositionServices;
    private readonly DeferredShellState _deferredState = new();
    private readonly IFileRevealService _fileRevealService;
    private readonly IRawBinaryEditorFileSessionFactory _rawBinaryEditorFileSessions;
    private readonly ISystemInformationService _systemInformationService;
    private readonly bool _isInitializing = true;

    internal MainWindowViewModel(
        string shellVersion,
        string appVersion,
        ShellLanguage language,
        PresentationHostServices hostServices)
        : this(
            shellVersion,
            appVersion,
            language,
            hostServices,
            hostServices.Composition.FirmwareInspection)
    {
    }

    /// <summary>Initializes the shell with a deterministic firmware-inspection adapter.</summary>
    internal MainWindowViewModel(
        string shellVersion,
        string appVersion,
        ShellLanguage language,
        PresentationHostServices hostServices,
        IFirmwareInspection firmwareInspection,
        IFileRevealService? fileRevealService = null,
        ICanonicalSupportMatrixQuery? supportMatrixQuery = null,
        ISystemInformationService? systemInformationService = null,
        ISystemDiagnosticsExporter? systemDiagnosticsExporter = null)
    {
        ArgumentNullException.ThrowIfNull(hostServices);
        ArgumentNullException.ThrowIfNull(firmwareInspection);
        _compositionServices = hostServices.Composition.WithFirmwareInspection(firmwareInspection);
        _fileRevealService = fileRevealService ?? hostServices.FileReveal;
        _rawBinaryEditorFileSessions = hostServices.RawBinaryEditorFileSessions;
        _systemInformationService = systemInformationService ?? hostServices.SystemInformation;
        ShellVersion = shellVersion;
        AppVersion = appVersion;
        IcFileEditor = hostServices.IcFileStateSession is { } state && hostServices.IcFileEditor is { } editor
            ? new IcFileEditorViewModel(state, editor, new IcEditorText(language == ShellLanguage.ChineseTraditional)) : null;
        Settings = new SettingsViewModel(
            appVersion,
            supportMatrixQuery ?? hostServices.SupportMatrix,
            () => Text,
            hostServices.VersionManagement,
            hostServices.EventBufferFormatConfigurationSessionFactory,
            hostServices.ToolchainRuntimeConfigurationSessionFactory,
            hostServices.UserScriptCatalog)
        {
            ToolchainAppliedAsync = ReloadRuntimeEnvironmentAndRefreshReadinessAsync,
        };
        Settings.EventBufferFormatCloseAccepted += Settings_EventBufferFormatCloseAccepted;
        OutputDelivery = new OutputDeliveryConfirmationViewModel(
            _compositionServices.OutputNaming, () => Text,
            id => Merge!.Issues.LocationName(id), hostServices.VendorOptionsSession);
        OutputDelivery.PropertyChanged += OutputDelivery_OnPropertyChanged;
        BuildResult = new BuildResultViewModel(_fileRevealService, NotifyFileRevealFailed);
        BuildResult.PropertyChanged += BuildResult_OnPropertyChanged;
        Merge = new MergePresentationViewModel(_compositionServices, () => Text,
            new MergeStateBindings(
                () => WorkflowSession!.GetWorkflowPageIc(WorkflowInspectionOwner.Merge),
                () => WorkflowSession!.GetWorkflowPageNumber(WorkflowInspectionOwner.Merge),
                () => WorkflowSession!.DeviceContextRefreshSummary,
                (icId, workflowId) => WorkflowSession!.IsPublishedWorkflowAuthorable(icId, workflowId),
                icId => WorkflowSession!.GetPublishedAbMergeTopologyChoices(icId),
                IsCompositionRunInProgress,
                () => SelectedPage == ShellPage.Merge,
                () => WorkflowSession!.IsAbDummyDpTransitionInProgress,
                IsGlobalBuildBlocked,
                IsWorkflowLoaded,
                IsWorkflowLoading,
                static slot => slot.InspectedFileLength,
                () => Reports!,
                RunCompositionAsync,
                PublishLastRunResult,
                RefreshWorkflowNumberChoices,
                () => WorkflowSession!.PublishAcceptedMergeSharedContext(),
                () => WorkflowSession!.RefreshRetainedMergeFirmwareInspectionsIfStaleAsync(),
                (path, cancellationToken) => WorkflowSession!.SetAbSameTpFileAsync(path, cancellationToken),
                (enabled, cancellationToken) => WorkflowSession!.SetAbDummyDpModeAsync(enabled, cancellationToken),
                ResetRunResultForContextChange,
                () => RefreshCommandState(),
                OutputDelivery));
        Merge.PropertyChanged += Merge_OnPropertyChanged;
        Replace = new ReplacePresentationViewModel(_compositionServices,
            new ReplaceStateBindings(
                () => Text,
                () => WorkflowSession!.GetWorkflowPageIc(WorkflowInspectionOwner.Replace),
                () => WorkflowSession!.GetWorkflowPageNumber(WorkflowInspectionOwner.Replace),
                () => WorkflowSession!.DeviceContextRefreshSummary,
                (icId, workflowId) => WorkflowSession!.IsPublishedWorkflowAuthorable(icId, workflowId),
                IsCompositionRunInProgress,
                IsGlobalBuildBlocked,
                IsWorkflowLoaded,
                static slot => slot.InspectedFileLength,
                () => Replace!.ReplaceBaseSlot.CurrentInspectionProjection,
                 () => Reports!,
                 RunCompositionAsync,
                 ShowDiagnosticPreviewAsync,
                 ShowActionReadiness,
                 () => WorkflowSession!.ApplyAcceptedReplaceModeContext(),
                () => WorkflowSession!.RefreshSelectedReplaceFirmwareInspectionsAsync(),
                ResetRunResultForContextChange,
                () => RefreshCommandState(refreshReplaceReadiness: false),
                OutputDelivery));
        Replace.PropertyChanged += Replace_OnPropertyChanged;
        foreach (MergeIssueProjection projection in new[] { Merge.Issues.Projection, Replace.Issues.Projection })
        {
            projection.PropertyChanged += (_, _) => NotifyCompositionActionRailVisibilityChanged();
        }
        SelectedLanguage = language == ShellLanguage.ChineseTraditional ? "Traditional Chinese" : "English";
        Reports = new ReportPresentationViewModel(() => Text, Replace.CloseSelectionForRun);
        Reports.PropertyChanged += Reports_OnPropertyChanged;
        WorkflowSession = new WorkflowSessionPresentationViewModel(
            _compositionServices,
            () => Text,
            Merge,
            Replace,
            ApplyWorkflowContext,
            Reports.SetShellToast,
            RecordSystemActivity,
            () => RefreshCommandState(refreshReplaceReadiness: false),
            () => ExpandInputDetailsByDefault,
            new WorkflowSessionStateBindings(
                () => SelectedPage,
                IsCompositionRunInProgress,
                ActiveRunShowsNumberSelector,
                GetDisplayedDeviceIc,
                GetDisplayedDeviceNumber,
                GetDisplayedDeviceContextRefreshSummary,
                ResetRunResultForContextChange,
                () => RefreshCommandState(),
                () => RefreshCommandState(),
                NotifyRunContextChanged));
        WorkflowSession.PropertyChanged += WorkflowSession_OnPropertyChanged;
        Settings.ReapplyEventBufferFormatAsync = Merge.ReapplyAbMergeConfigurationAsync;
        RunSession = new CompositionRunPresentationViewModel(
            language,
            new CompositionRunStateBindings(
                () => Text,
                () => WorkflowSession.SelectedIc,
                () => WorkflowSession.SelectedNumber,
                GetDisplayedRunOwner,
                () => Merge.RunStates.Concat(Replace.RunStates),
                () => WorkflowSession.DeviceContextRefreshSummary,
                () => IsReducedMotionEnabled,
                () => Reports,
                TryShowBuildCompleted,
                BuildResult.RetainLatestCommittedOutput,
                () => RefreshCommandState(),
                NotifyShellRunStateChanged,
                () => WorkflowSession.SelectedFileChanges));
        RunSession.PropertyChanged += RunSession_OnPropertyChanged;
        MessageCenter = new MessageCenterViewModel(
            () => Text,
            _systemInformationService,
            hostServices.ExternalEnvironmentLoader,
            systemDiagnosticsExporter ?? hostServices.SystemDiagnosticsExporter,
            Reports,
            MessageCenterDiagnosticsChanged,
            RefreshRuntimeReadinessAfterPublicationAsync);
        MessageCenter.PropertyChanged += MessageCenter_OnPropertyChanged;
        ApplyTextResources(language, notify: false);
        RelayCommand CreateCatalogCommand(Action execute, params string[] workflowIds)
        {
            return new RelayCommand(execute, () => WorkflowSession.IsCanonicalCatalogReady &&
                WorkflowSession.HasPublishedWorkflowAuthoringChoices(workflowIds));
        }
        OpenSettingsCommand = new RelayCommand(OpenSettings);
        CloseSettingsCommand = new RelayCommand(CloseSettings);
        ShowHexEditorCommand = new RelayCommand(ShowHexEditor);
        RequestHexEditorSaveCommand = new RelayCommand(RequestHexEditorSave, CanRequestHexEditorSave);
        RequestHexEditorUndoCommand = new RelayCommand(RequestHexEditorUndo, CanRequestHexEditorUndo);
        RequestHexEditorRedoCommand = new RelayCommand(RequestHexEditorRedo, CanRequestHexEditorRedo);
        Navigation = new ShellNavigationViewModel(new ShellNavigationBindings(
            () => SelectedPage, () => Text, HasPageSelectedFiles,
            WorkflowSession.InvalidateFirmwareNumberMismatch, WorkflowSession.ClearSelectedInputs,
            ApplySelectedPage, PageLabel, NotifyCompositionActionRailVisibilityChanged));
        ShowHomeCommand = new RelayCommand(() => Navigation.NavigateToPage(ShellPage.Home));
        ShowMergeCommand = CreateCatalogCommand(
            () => Navigation.NavigateToPage(ShellPage.Merge),
            [.. WorkflowPageModeCatalog.ForPage(ShellPage.Merge)]);
        ShowReplaceCommand = CreateCatalogCommand(
            () => Navigation.NavigateToPage(ShellPage.Replace),
            [.. WorkflowPageModeCatalog.ForPage(ShellPage.Replace)]);
        BeginCtrlRamReplaceFromHomeCommand = CreateCatalogCommand(
            () => WorkflowSession.BeginWorkflowContext(ShellPage.Replace, CtrlRamReplaceMode, showNumber: true), CtrlRamReplaceMode);
        BeginGeneralReplaceFromHomeCommand = CreateCatalogCommand(
            () => WorkflowSession.BeginWorkflowContext(ShellPage.Replace, GeneralReplaceMode, showNumber: true), GeneralReplaceMode);
        BeginNormalMergeFromHomeCommand = CreateCatalogCommand(
            () => WorkflowSession.BeginWorkflowContext(ShellPage.Merge, NormalMergeMode, showNumber: false), NormalMergeMode);
        BeginAbMergeFromHomeCommand = CreateCatalogCommand(
            () => WorkflowSession.BeginWorkflowContext(ShellPage.Merge, AbCodeMergeMode, showNumber: false),
            AbCodeMergeMode);
        BeginGeneralMergeFromHomeCommand = CreateCatalogCommand(
            () => WorkflowSession.BeginWorkflowContext(ShellPage.Merge, GeneralMergeMode, showNumber: false), GeneralMergeMode);
        RevealFileCommand = new RelayCommand<string>(RevealFile);
        PropertyChanged += MainWindowViewModel_OnPropertyChanged;
        _isInitializing = false;
        IcFiles = new IcFileStatePresentationViewModel(this, hostServices.IcFileStateSession);
        Settings.SupportMatrix.RefreshIcFiles(IcFiles);
        OutputDelivery.IcFiles = IcFiles;
    }
}
