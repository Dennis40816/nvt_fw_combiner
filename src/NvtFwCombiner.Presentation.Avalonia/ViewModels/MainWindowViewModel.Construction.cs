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
    private const string NormalMergeMode = ExperienceIds.StandardMerge;
    private const string AbCodeMergeMode = ExperienceIds.AbMerge;
    private const string GeneralMergeMode = ExperienceIds.GeneralMerge;
    private readonly PresentationCompositionServices _compositionServices;
    private readonly DeferredShellState _deferredState = new();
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
        _rawBinaryEditorFileSessions = hostServices.RawBinaryEditorFileSessions;
        _systemInformationService = systemInformationService ?? hostServices.SystemInformation;
        ShellVersion = shellVersion;
        AppVersion = appVersion;
        Settings = new SettingsViewModel(
            appVersion,
            supportMatrixQuery ?? hostServices.SupportMatrix,
            () => Text,
            hostServices.VersionManagement,
            hostServices.EventBufferFormatConfigurationSessionFactory,
            hostServices.ToolchainRuntimeConfigurationSessionFactory,
            hostServices)
        {
            ToolchainAppliedAsync = ReloadRuntimeEnvironmentAndRefreshReadinessAsync,
            ConfirmRestartAsync = () => LoadedHexEditorWorkspace?.CanDiscardChangesAsync() ?? Task.FromResult(true),
        };
        Settings.EventBufferFormatCloseAccepted += Settings_EventBufferFormatCloseAccepted;
        Settings.ReportUiFailure = ReportUiEventFailure;
        OutputDelivery = new OutputDeliveryConfirmationViewModel(
            _compositionServices.OutputNaming, () => Text,
            id => Merge!.Issues.LocationName(id), hostServices.VendorOptionsSession);
        OutputDelivery.PropertyChanged += OutputDelivery_OnPropertyChanged;
        BuildResult = new BuildResultViewModel(fileRevealService ?? hostServices.FileReveal, NotifyFileRevealFailed);
        BuildResult.PropertyChanged += BuildResult_OnPropertyChanged;
        bool Running()
        {
            return RunSession!.IsRunInProgress;
        }

        bool Loaded()
        {
            return WorkflowSession!.IsWorkflowLoaded;
        }

        void Reset(CompositionRunContext context)
        {
            RunSession!.ResetRunResultForContextChange(context);
        }

        Merge = new MergePresentationViewModel(_compositionServices, () => Text,
            new MergeStateBindings(
                () => WorkflowSession!.GetWorkflowPageIc(WorkflowInspectionOwner.Merge),
                () => WorkflowSession!.GetWorkflowPageNumber(WorkflowInspectionOwner.Merge),
                () => WorkflowSession!.DeviceContextRefreshSummary,
                (icId, workflowId) => WorkflowSession!.IsPublishedWorkflowAuthorable(icId, workflowId),
                icId => WorkflowSession!.GetPublishedAbMergeTopologyChoices(icId),
                Running,
                () => SelectedPage == ShellPage.Merge,
                () => WorkflowSession!.IsAbDummyDpTransitionInProgress,
                IsGlobalBuildBlocked,
                Loaded,
                () => WorkflowSession!.IsLoadingWorkflow,
                static slot => slot.InspectedFileLength,
                () => Reports!,
                RunCompositionAsync,
                PublishLastRunResult,
                () => WorkflowSession!.RefreshNumberChoicesForSelectedIc(),
                () => WorkflowSession!.PublishAcceptedMergeSharedContext(),
                () => WorkflowSession!.RefreshRetainedMergeFirmwareInspectionsIfStaleAsync(),
                (path, cancellationToken) => WorkflowSession!.SetAbSameTpFileAsync(path, cancellationToken),
                (enabled, cancellationToken) => WorkflowSession!.SetAbDummyDpModeAsync(enabled, cancellationToken),
                Reset,
                () => RefreshCommandState(),
                OutputDelivery), hostServices.LocalFiles, hostServices.UserScriptRunPreparation);
        Merge.PropertyChanged += Merge_OnPropertyChanged;
        Replace = new ReplacePresentationViewModel(_compositionServices,
            new ReplaceStateBindings(
                () => Text,
                () => WorkflowSession!.GetWorkflowPageIc(WorkflowInspectionOwner.Replace),
                () => WorkflowSession!.GetWorkflowPageNumber(WorkflowInspectionOwner.Replace),
                () => WorkflowSession!.DeviceContextRefreshSummary,
                (icId, workflowId) => WorkflowSession!.IsPublishedWorkflowAuthorable(icId, workflowId),
                Running,
                IsGlobalBuildBlocked,
                Loaded,
                () => Replace!.ReplaceBaseSlot.CurrentInspectionProjection,
                () => Reports!,
                RunCompositionAsync,
                (context, readiness, build) =>
                    RunSession!.ShowActionReadiness(context, readiness, build),
                () => WorkflowSession!.ApplyAcceptedReplaceModeContext(),
                () => WorkflowSession!.RefreshSelectedReplaceFirmwareInspectionsAsync(),
                Reset,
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
                Running,
                () => RunSession!.ActiveRunShowsNumberSelector,
                () => RunSession!.DisplayedDeviceIc,
                () => RunSession!.DisplayedDeviceNumber,
                () => RunSession!.DisplayedDeviceContextRefreshSummary,
                Reset,
                () => RefreshCommandState(),
                () => RefreshCommandState(),
                () => RunSession!.NotifyContextChanged()));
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
        RequestHexEditorSaveCommand = CreateHexEditorShortcut(editor => editor.RequestSaveCommand);
        RequestHexEditorUndoCommand = CreateHexEditorShortcut(editor => editor.UndoCommand);
        RequestHexEditorRedoCommand = CreateHexEditorShortcut(editor => editor.RedoCommand);
        Navigation = new ShellNavigationViewModel(new ShellNavigationBindings(
            () => SelectedPage, () => Text, HasPageSelectedFiles,
            WorkflowSession.InvalidateFirmwareNumberMismatch, WorkflowSession.ClearSelectedInputs,
            ApplySelectedPage, PageLabel, NotifyCompositionActionRailVisibilityChanged, ConfirmationFiles));
        ShowHomeCommand = new RelayCommand(() => Navigation.NavigateToPage(ShellPage.Home));
        ShowMergeCommand = CreateCatalogCommand(
            () => Navigation.NavigateToPage(ShellPage.Merge),
            [.. WorkflowPageModeCatalog.ForPage(ShellPage.Merge)]);
        ShowReplaceCommand = CreateCatalogCommand(
            () => Navigation.NavigateToPage(ShellPage.Replace),
            [.. WorkflowPageModeCatalog.ForPage(ShellPage.Replace)]);
        BeginCtrlRamReplaceFromHomeCommand = CreateCatalogCommand(
            () => WorkflowSession.BeginWorkflowContext(ShellPage.Replace, CtrlRamReplaceMode, showNumber: true), CtrlRamReplaceMode);
        BeginNormalMergeFromHomeCommand = CreateCatalogCommand(
            () => WorkflowSession.BeginWorkflowContext(ShellPage.Merge, NormalMergeMode, showNumber: false), NormalMergeMode);
        BeginAbMergeFromHomeCommand = CreateCatalogCommand(
            () => WorkflowSession.BeginWorkflowContext(ShellPage.Merge, AbCodeMergeMode, showNumber: false),
            AbCodeMergeMode);
        BeginGeneralMergeFromHomeCommand = CreateCatalogCommand(
            () => WorkflowSession.BeginWorkflowContext(ShellPage.Merge, GeneralMergeMode, showNumber: false), GeneralMergeMode);
        RevealFileCommand = new RelayCommand<string>(BuildResult.RevealFile);
        PropertyChanged += MainWindowViewModel_OnPropertyChanged;
        _isInitializing = false;
    }
}
