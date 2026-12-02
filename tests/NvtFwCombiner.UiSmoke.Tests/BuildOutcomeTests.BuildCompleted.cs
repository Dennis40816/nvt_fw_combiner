using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.VersionManagement;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class BuildOutcomeTests
{
    /// <summary>A committed output remains on disk when its receipt arrives after failed-handoff recovery.</summary>
    [AvaloniaFact]
    public async Task LateBuildReceiptAfterFailedHandoffRecoveryIsDiscarded()
    {
        using var workspace = TempWorkspace.Create("w6a-late-build-receipt");
        string outputPath = workspace.PathFor("committed.bin");
        PresentationHostServices original = PresentationTestHost.CreateServices("0.10.5");
        var services = new PresentationHostServices(
            original.Composition, original.FileReveal, original.SupportMatrix,
            original.SystemInformation, original.SystemDiagnosticsExporter,
            original.RawBinaryEditorFileSessions, original.CanonicalCatalogLoader,
            original.ExternalEnvironmentLoader, original.LocalFiles, original.LocalStateDirectory,
            versionManagement: null, managedApplicationStartup: null,
            stableLauncherHandoff: new FailingReceiptHandoff());
        using var window = new MainWindow(
            UiLaunchOptions.Empty, StartupTraceSession.Disabled, services, ShellPreferenceSnapshot.Default);
        window.Show();
        await ReportControlTestHost.AwaitHistoryReadyAsync(window);
        await window.StartupWork;
        MainWindowViewModel shell = Assert.IsType<MainWindowViewModel>(window.DataContext);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var released = new TaskCompletionSource<CompositionRunResult>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        Task<UiRunResultViewModel?> run = shell.RunSession.RunCompositionAsync(
            shell.Replace.CaptureRunContext(shell.Replace.SelectedReplaceMode),
            build: true,
            async (_, _) =>
            {
                _ = entered.TrySetResult();
                return await released.Task;
            },
            (_, _) => { });
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        window.CloseDeadlineFactory = _ => Task.CompletedTask;
        window.RequestStableLauncherRestart();
        window.Close();
        await window.CloseAttempt.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Equal(WindowClosePhase.Open, window.ClosePhase);
        Assert.True(window.IsEnabled);
        Assert.False(shell.BuildResult.IsOpen);
        await File.WriteAllBytesAsync(outputPath, [0x42, 0x17], TestContext.Current.CancellationToken);
        released.SetResult(CreateRunResult(succeeded: true, outputPath));
        _ = await run.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.True(shell.RunSession.ActiveRunCompletion.IsCompleted);
        Assert.False(shell.RunSession.IsRunInProgress);
        Assert.False(shell.BuildResult.IsOpen);
        Assert.False(shell.BuildResult.HasLatestCommittedOutput);
        Assert.Equal([0x42, 0x17], await File.ReadAllBytesAsync(outputPath,
            TestContext.Current.CancellationToken));
    }

    private sealed class FailingReceiptHandoff : IStableLauncherHandoff
    {
        public ValueTask<StableLauncherStartResult> TryStartLauncherAsync(CancellationToken cancellationToken)
        {
            return ValueTask.FromResult(new StableLauncherStartResult(StableLauncherStartOutcome.HandoffFailed));
        }
    }

    /// <summary>A successful Build leaves the page usable and shows its notice above Build in wide and narrow layouts.</summary>
    [AvaloniaTheory]
    [InlineData(false, 1280)]
    [InlineData(false, 940)]
    [InlineData(true, 1280)]
    [InlineData(true, 940)]
    public async Task SuccessfulBuildShowsInlineNoticeAboveBuildWithoutOpeningAModal(bool replace, int width)
    {
        using var workspace = TempWorkspace.Create("build-completed-notice");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, width, 800);
        host.Window.WindowState = WindowState.Normal;
        MainWindowViewModel shell = host.Shell;
        if (replace)
        {
            OpenReplace(shell, ExperienceIds.CtrlRamReplace);
        }
        host.Render();
        Assert.DoesNotContain(host.Window.GetVisualDescendants().OfType<BuildCompletedNotice>(),
            notice => notice.IsEffectivelyVisible);
        CompositionRunContext context = replace
            ? shell.Replace.CaptureRunContext(shell.Replace.SelectedReplaceMode, build: true)
            : shell.Merge.CaptureRunContext(shell.Merge.SelectedMergeMode, build: true);
        CompositionRunResult completed = WithCommittedOutputId(
            CreateHistoricalReplaceInspectionResult(), workspace.PathFor("firmware.bin"));

        UiRunResultViewModel? result = await shell.RunSession.RunCompositionAsync(
            context, build: true, (_, _) => ValueTask.FromResult(completed), (_, _) => { });
        host.Render();

        Assert.NotNull(result);
        Assert.True(result.Succeeded);
        Assert.True(shell.BuildResult.IsOpen);
        Assert.True(shell.IsCompositionActionRailVisible);
        Assert.False(shell.IsLatestOutputActionVisible);
        Assert.DoesNotContain(host.Window.GetVisualDescendants().OfType<Control>(), control =>
            control.IsEffectivelyVisible && control.GetType().Name.EndsWith("Modal", StringComparison.Ordinal));
        Assert.DoesNotContain(host.Window.GetVisualDescendants().OfType<ContentControl>(), control =>
            control.IsEffectivelyVisible && control.Name?.EndsWith("ModalHost", StringComparison.Ordinal) == true);
        BuildCompletedNotice notice = Assert.Single(host.Window.GetVisualDescendants().OfType<BuildCompletedNotice>(),
            control => control.IsEffectivelyVisible);
        Button build = host.Window.BuildPart<Button>(replace ? "Replace" : "Merge", "BuildButton");
        Assert.True(build.IsEffectivelyVisible);
        Rect noticeBounds = new(notice.TranslatePoint(default, host.Window)!.Value, notice.Bounds.Size);
        Rect buildBounds = new(build.TranslatePoint(default, host.Window)!.Value, build.Bounds.Size);
        Assert.True(noticeBounds.Width > 0 && noticeBounds.Height > 0);
        Assert.InRange(noticeBounds.Left, 0, host.Window.ClientSize.Width);
        Assert.InRange(noticeBounds.Top, 0, host.Window.ClientSize.Height);
        Assert.True(noticeBounds.Right <= host.Window.ClientSize.Width);
        Assert.True(noticeBounds.Bottom <= buildBounds.Top);
        Assert.True(buildBounds.Bottom <= host.Window.ClientSize.Height);
        Assert.True(noticeBounds.Left < buildBounds.Right && buildBounds.Left < noticeBounds.Right);
        // Open folder ends where the close button ends and has the standard action size.
        Button[] actions = [.. notice.GetVisualDescendants().OfType<Button>()];
        Button close = Assert.Single(actions, static control => control.Classes.Contains("closeButton"));
        Button folder = Assert.Single(actions, static control => control.Classes.Contains("secondary"));
        Assert.Equal(close.TranslatePoint(new Point(close.Bounds.Width, 0), host.Window)!.Value.X,
            folder.TranslatePoint(new Point(folder.Bounds.Width, 0), host.Window)!.Value.X, tolerance: 0.5);
        Assert.Equal(36, folder.Bounds.Height);
        Assert.True(folder.Bounds.Width >= 88);
        Assert.Same(host.Window.BuildPart<Button>(replace ? "Replace" : "Merge", "LatestOutputButton").Command,
            folder.Command);

        shell.BuildResult.CloseCommand.Execute(null);

        Assert.True(shell.IsLatestOutputActionVisible);
    }

    /// <summary>The normal run-result projection shows the notice for its committed output.</summary>
    [Fact]
    public async Task CompletedBuildProjectionShowsOutputNotice()
    {
        string outputPath = Path.Combine(Path.GetTempPath(), "output", "firmware.bin");
        CompositionRunResult result = CreateHistoricalReplaceInspectionResult();
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        await viewModel.RunSession.ProjectAndApplyRunResultAsync(
            viewModel.Replace.CaptureRunContext(viewModel.Replace.SelectedReplaceMode),
            WithCommittedOutputId(result, outputPath),
            build: true,
            TestContext.Current.CancellationToken);

        Assert.True(viewModel.BuildResult.IsOpen);
        Assert.Equal(outputPath, viewModel.BuildResult.OutputPath);
        Assert.Equal(outputPath, viewModel.BuildResult.LatestCommittedOutputPath);
        Assert.True(viewModel.BuildResult.HasLatestCommittedOutput);
    }

    /// <summary>A blocked Build opens its structured report immediately so the no-output reason is visible.</summary>
    [Fact]
    public async Task BlockedBuildProjectionOpensFailureReport()
    {
        CompositionRunResult result = CreateRunResult(
            succeeded: false,
            outputPath: null,
            [new CompositionIssue(
                "processor.tool.missing",
                "Combiner executable is not available.",
                "run-ctrlram-postbuild")]);
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        await viewModel.RunSession.ProjectAndApplyRunResultAsync(
            viewModel.Replace.CaptureRunContext(viewModel.Replace.SelectedReplaceMode),
            result,
            build: true,
            TestContext.Current.CancellationToken);

        Assert.True(viewModel.Reports.IsReportModalOpen);
        Assert.False(viewModel.BuildResult.IsOpen);
        Assert.False(viewModel.RunSession.LastRunResult.Succeeded);
        Assert.Contains("Combiner executable is not available", viewModel.RunSession.LastRunResult.Detail, StringComparison.Ordinal);
    }

    /// <summary>A blocked Preview retains the report toast without treating its expected lack of committed output as Build failure.</summary>
    [Fact]
    public async Task BlockedPreviewDoesNotAutoOpenFailureReport()
    {
        CompositionRunResult result = CreateRunResult(
            succeeded: false,
            outputPath: null,
            [new CompositionIssue(
                "processor.tool.missing",
                "Combiner executable is not available.",
                "run-ctrlram-postbuild")]);
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        await viewModel.RunSession.ProjectAndApplyRunResultAsync(
            viewModel.Replace.CaptureRunContext(viewModel.Replace.SelectedReplaceMode),
            result,
            build: false,
            TestContext.Current.CancellationToken);

        Assert.False(viewModel.Reports.IsReportModalOpen);
        Assert.True(viewModel.Reports.HasReportToast);
    }

    /// <summary>A Build exception also opens the structured UI error report produced by the workflow callback.</summary>
    [Fact]
    public async Task BuildExceptionOpensFailureReport()
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        _ = await viewModel.RunSession.RunCompositionAsync(
                    viewModel.Replace.CaptureRunContext(viewModel.Replace.SelectedReplaceMode),
            build: true,
            (_, _) => throw new InvalidOperationException("No exact CtrlRAM route."),
            (action, message) => viewModel.Reports.LoadRunErrorReport(
                action,
                "nt51926-ctrlram-replace-workbench",
                "NT51926",
                "single",
                message,
                new Dictionary<string, string>()));

        Assert.True(viewModel.Reports.IsReportModalOpen);
        Assert.Equal("No exact CtrlRAM route.", Assert.Single(viewModel.Reports.LoadedReport.Issues).Detail);
        Assert.Equal("No output", viewModel.RunSession.LastRunResult.Output);
    }

    /// <summary>An AB pre-run refusal is a blocked action, not an execution report.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PreRunRefusalDoesNotCreateFailureReport(bool build)
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        string previousJson = ReportJsonSamples.Succeeded(runId: "previous-run");
        viewModel.Reports.LoadReportJson(previousJson, "previous.json");
        ReportReviewViewModel previousReport = viewModel.Reports.LoadedReport;
        ReportHistoryEntryViewModel[] previousHistory = [.. viewModel.Reports.ReportHistoryEntries];
        bool previousToast = viewModel.Reports.HasReportToast;
        int reportLoads = 0;

        _ = await viewModel.RunSession.RunCompositionAsync(
                    viewModel.Replace.CaptureRunContext(viewModel.Replace.SelectedReplaceMode),
            build,
            (_, _) => throw new CompositionPreRunRefusalException(
                [new CompositionIssue("AB_FORMAT_CHANGED", "The accepted format publication changed.")]),
            (_, _) => reportLoads++);

        Assert.Equal(0, reportLoads);
        Assert.False(viewModel.Reports.IsReportModalOpen);
        Assert.Equal(previousToast, viewModel.Reports.HasReportToast);
        Assert.Same(previousReport, viewModel.Reports.LoadedReport);
        Assert.Equal(previousJson, viewModel.Reports.LoadedReportJson);
        Assert.Equal(previousHistory, viewModel.Reports.ReportHistoryEntries);
        Assert.Equal(build ? "Build blocked" : "Preview blocked", viewModel.RunSession.LastRunResult.Title);
        Assert.Equal("AB_FORMAT_CHANGED: The accepted format publication changed.", viewModel.RunSession.LastRunResult.Detail);
        Assert.Equal("No output", viewModel.RunSession.LastRunResult.Output);
        Assert.False(viewModel.RunSession.LastRunResult.Succeeded);
    }

    /// <summary>A committed Build shows a notice while dismiss retains the latest-output shortcut.</summary>
    [Fact]
    public void CommittedBuildShowsOutputNotice()
    {
        string outputPath = Path.Combine(Path.GetTempPath(), "output", "firmware.bin");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        Assert.True(viewModel.TryShowBuildCompleted(CreateRunResult(succeeded: true, outputPath), build: true));
        Assert.True(viewModel.BuildResult.IsOpen);
        Assert.Equal(outputPath, viewModel.BuildResult.OutputPath);
        Assert.Equal(outputPath, viewModel.BuildResult.LatestCommittedOutputPath);

        viewModel.BuildResult.CloseCommand.Execute(null);

        Assert.False(viewModel.BuildResult.IsOpen);
        Assert.Equal(string.Empty, viewModel.BuildResult.OutputPath);
        Assert.Equal(outputPath, viewModel.BuildResult.LatestCommittedOutputPath);
        Assert.True(viewModel.BuildResult.HasLatestCommittedOutput);
    }

    /// <summary>Completion shows the already-delivered A FlashCode rather than offering a second post-Build export action.</summary>
    [Fact]
    public void CompletedBuildShowsAlreadyDeliveredAFlashCode()
    {
        string primaryPath = Path.Combine(Path.GetTempPath(), "output", "ab.bin");
        string aFlashCodePath = Path.Combine(Path.GetTempPath(), "output", "a.bin");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        CompositionRunResult result = WithDelivery(
            CreateRunResult(succeeded: true, primaryPath),
            [
                new CompositionDeliveryArtifact(
                    "ab-a-flashcode",
                    aFlashCodePath,
                    "a.bin",
                    0x40000,
                    new ByteRange(0, 0x40000),
                    "a-hash"),
            ]);

        Assert.True(viewModel.TryShowBuildCompleted(result, build: true));
        Assert.True(viewModel.BuildResult.HasAdditionalOutput);
        Assert.Equal(aFlashCodePath, viewModel.BuildResult.AdditionalOutputPath);
        Assert.Equal("a.bin", viewModel.BuildResult.AdditionalOutputDisplayName);
    }

    /// <summary>A failed second delivery keeps the primary artifact discoverable but never shows the all-success completion notice.</summary>
    [Fact]
    public void PartialDeliveryDoesNotClaimBuildCompletion()
    {
        string primaryPath = Path.Combine(Path.GetTempPath(), "output", "ab.bin");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        CompositionRunResult result = WithDelivery(
            CreateRunResult(succeeded: true, primaryPath),
            [],
            isDeliveryComplete: false,
            deliveryFailureMessage: "A FlashCode delivery failed.");

        Assert.False(viewModel.TryShowBuildCompleted(result, build: true));
        Assert.False(viewModel.BuildResult.IsOpen);
        Assert.Equal(primaryPath, viewModel.BuildResult.LatestCommittedOutputPath);
    }

    /// <summary>Preview, blocked Build, and uncommitted success cannot claim that a BIN is ready.</summary>
    [Fact]
    public void OutputNoticeRequiresSuccessfulCommittedBuild()
    {
        string outputPath = Path.Combine(Path.GetTempPath(), "output", "firmware.bin");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        Assert.False(viewModel.TryShowBuildCompleted(CreateRunResult(succeeded: true, outputPath), build: false));
        Assert.False(viewModel.TryShowBuildCompleted(CreateRunResult(succeeded: false, outputPath), build: true));
        Assert.False(viewModel.TryShowBuildCompleted(CreateRunResult(succeeded: true, outputPath: null), build: true));
        Assert.False(viewModel.BuildResult.IsOpen);
        Assert.False(viewModel.BuildResult.HasLatestCommittedOutput);
    }

    /// <summary>The latest-output shortcut is scoped to composition pages and survives later failed runs.</summary>
    [Fact]
    public void LatestOutputActionTracksCommittedOutputAndCompositionPage()
    {
        string outputPath = Path.Combine(Path.GetTempPath(), "output", "firmware.bin");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        OpenReplace(viewModel, ExperienceIds.CtrlRamReplace);

        Assert.False(viewModel.IsLatestOutputActionVisible);
        Assert.True(viewModel.TryShowBuildCompleted(CreateRunResult(succeeded: true, outputPath), build: true));
        Assert.True(viewModel.IsCompositionActionRailVisible);
        Assert.False(viewModel.IsLatestOutputActionVisible);
        viewModel.BuildResult.Close();

        Assert.True(viewModel.IsCompositionActionRailVisible);
        Assert.True(viewModel.IsLatestOutputActionVisible);
        Assert.False(viewModel.TryShowBuildCompleted(CreateRunResult(succeeded: false, outputPath: "another.bin"), build: true));
        Assert.Equal(outputPath, viewModel.BuildResult.LatestCommittedOutputPath);

        viewModel.ShowHomeCommand.Execute(null);

        Assert.False(viewModel.IsLatestOutputActionVisible);
    }

    /// <summary>Every blocking shell surface suppresses and restores the action rail with bindable notifications.</summary>
    [Theory]
    [InlineData("replace-selection")]
    [InlineData("ctrlram-version")]
    [InlineData("workflow-context")]
    [InlineData("firmware-ic-mismatch")]
    [InlineData("firmware-number-mismatch")]
    [InlineData("navigation-clear")]
    [InlineData("report")]
    [InlineData("hex-insert")]
    [InlineData("hex-save")]
    public async Task EveryBlockingSurfaceSuppressesAndRestoresTheCompositionActionRail(string surface)
    {
        ArgumentNullException.ThrowIfNull(surface);
        using StandardMergeGoldenManifest? golden = surface == "ctrlram-version"
            ? StandardMergeGoldenManifest.Load()
            : null;
        using TempWorkspace? workspace = surface == "ctrlram-version"
            ? TempWorkspace.Create("nvt-fw-combiner-ui-rail-blocking-surface")
            : null;
        MainWindowViewModel viewModel = surface == "ctrlram-version"
            ? CreateCtrlRamVersionReadyViewModel(
                golden!.ReadExpectedOutput(golden.CaseByIc("51926")),
                workspace!)
            : PresentationTestHost.CreateViewModel();
        if (surface != "ctrlram-version")
        {
            OpenReplace(viewModel, ExperienceIds.CtrlRamReplace);
        }

        Assert.True(viewModel.IsCompositionActionRailVisible);
        var notifications = new List<string?>();
        viewModel.PropertyChanged += (_, args) => notifications.Add(args.PropertyName);

        await SetBlockingSurfaceOpenAsync(viewModel, surface);

        Assert.True(IsBlockingSurfaceOpen(viewModel, surface));
        Assert.False(viewModel.IsCompositionActionRailVisible);
        Assert.Contains(nameof(MainWindowViewModel.IsCompositionActionRailVisible), notifications);
        Assert.Contains(nameof(MainWindowViewModel.IsLatestOutputActionVisible), notifications);

        notifications.Clear();
        SetBlockingSurfaceClosed(viewModel, surface);

        Assert.False(IsBlockingSurfaceOpen(viewModel, surface));
        Assert.True(viewModel.IsCompositionActionRailVisible);
        Assert.Contains(nameof(MainWindowViewModel.IsCompositionActionRailVisible), notifications);
        Assert.Contains(nameof(MainWindowViewModel.IsLatestOutputActionVisible), notifications);
    }

    /// <summary>The general reveal command forwards source and generated paths without rewriting them.</summary>
    [Theory]
    [InlineData(@"C:\firmware\selected source.bin")]
    [InlineData(@"C:\output\generated.bin")]
    public void RevealFileCommandForwardsExactPath(string filePath)
    {
        var reveal = new RecordingFileRevealService(result: true);
        MainWindowViewModel viewModel = CreateFileRevealViewModel(reveal);

        viewModel.RevealFileCommand.Execute(filePath);

        Assert.Equal([filePath], reveal.Paths);
    }

    private static async Task SetBlockingSurfaceOpenAsync(MainWindowViewModel viewModel, string surface)
    {
        switch (surface)
        {
            case "replace-selection":
                viewModel.Replace.ShowReplaceSelectionCommand.Execute(null);
                break;
            case "ctrlram-version":
                Assert.True(await viewModel.Replace.TryOpenCtrlRamFirmwareVersionModalAsync(TestContext.Current.CancellationToken));
                break;
            case "workflow-context":
                viewModel.WorkflowSession.IsWorkflowContextModalOpen = true;
                break;
            case "firmware-ic-mismatch":
                viewModel.WorkflowSession.IsFirmwareIcMismatchModalOpen = true;
                break;
            case "firmware-number-mismatch":
                viewModel.WorkflowSession.IsFirmwareNumberMismatchModalOpen = true;
                break;
            case "navigation-clear":
                viewModel.Navigation.IsNavigationClearConfirmationOpen = true;
                break;
            case "report":
                viewModel.Reports.LoadReportJson(ReportJsonSamples.Succeeded(runId: "rail-blocking-surface"), "report.json");
                viewModel.Reports.ShowReportCommand.Execute(null);
                break;
            case "hex-insert":
                viewModel.HexEditorWorkspace.IsInsertBytesPromptOpen = true;
                break;
            case "hex-save":
                viewModel.HexEditorWorkspace.IsSaveConfirmationOpen = true;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(surface), surface, "Unknown blocking surface.");
        }
    }

    private static void SetBlockingSurfaceClosed(MainWindowViewModel viewModel, string surface)
    {
        switch (surface)
        {
            case "replace-selection":
                viewModel.Replace.CloseReplaceSelectionCommand.Execute(null);
                break;
            case "ctrlram-version":
                viewModel.Replace.CloseCtrlRamFirmwareVersionModal();
                break;
            case "workflow-context":
                viewModel.WorkflowSession.CancelWorkflowContextCommand.Execute(null);
                break;
            case "firmware-ic-mismatch":
                viewModel.WorkflowSession.DismissFirmwareIcMismatchCommand.Execute(null);
                break;
            case "firmware-number-mismatch":
                viewModel.WorkflowSession.DismissFirmwareNumberMismatchCommand.Execute(null);
                break;
            case "navigation-clear":
                viewModel.Navigation.CancelNavigationClearCommand.Execute(null);
                break;
            case "report":
                viewModel.Reports.CloseReportCommand.Execute(null);
                break;
            case "hex-insert":
                viewModel.HexEditorWorkspace.CancelInsertBytesCommand.Execute(null);
                break;
            case "hex-save":
                viewModel.HexEditorWorkspace.CancelSaveCommand.Execute(null);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(surface), surface, "Unknown blocking surface.");
        }
    }

    private static bool IsBlockingSurfaceOpen(MainWindowViewModel viewModel, string surface)
    {
        return surface switch
        {
            "replace-selection" => viewModel.Replace.IsReplaceSelectionModalOpen,
            "ctrlram-version" => viewModel.Replace.IsCtrlRamFirmwareVersionModalOpen,
            "workflow-context" => viewModel.WorkflowSession.IsWorkflowContextModalOpen,
            "firmware-ic-mismatch" => viewModel.WorkflowSession.IsFirmwareIcMismatchModalOpen,
            "firmware-number-mismatch" => viewModel.WorkflowSession.IsFirmwareNumberMismatchModalOpen,
            "navigation-clear" => viewModel.Navigation.IsNavigationClearConfirmationOpen,
            "report" => viewModel.Reports.IsReportModalOpen,
            "hex-insert" => viewModel.HexEditorWorkspace.IsInsertBytesPromptOpen,
            "hex-save" => viewModel.HexEditorWorkspace.IsSaveConfirmationOpen,
            _ => throw new ArgumentOutOfRangeException(nameof(surface), surface, "Unknown blocking surface."),
        };
    }

    /// <summary>A failed source-file reveal reports the localized visible toast.</summary>
    [Fact]
    public void RevealFileFailureShowsVisibleToast()
    {
        var reveal = new RecordingFileRevealService(result: false);
        MainWindowViewModel viewModel = CreateFileRevealViewModel(reveal);

        viewModel.RevealFileCommand.Execute(@"C:\firmware\missing.bin");

        Assert.True(viewModel.Reports.HasReportToast);
        Assert.Equal("File unavailable", viewModel.Reports.ShellToastTitle);
        Assert.False(string.IsNullOrWhiteSpace(viewModel.Reports.ReportToastText));
    }

    /// <summary>A successful Build-output reveal closes the notice after forwarding the exact path.</summary>
    [Fact]
    public void BuildCompletedRevealSuccessClosesNotice()
    {
        const string outputPath = @"C:\output\generated.bin";
        var reveal = new RecordingFileRevealService(result: true);
        MainWindowViewModel viewModel = CreateFileRevealViewModel(reveal);
        Assert.True(viewModel.TryShowBuildCompleted(CreateRunResult(succeeded: true, outputPath), build: true));

        viewModel.BuildResult.RevealOutputCommand.Execute(null);

        Assert.Equal([outputPath], reveal.Paths);
        Assert.False(viewModel.BuildResult.IsOpen);
        Assert.Equal(string.Empty, viewModel.BuildResult.OutputPath);
    }

    /// <summary>A failed Build-output reveal keeps the notice open with its specific inline error.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void BuildCompletedRevealFailureKeepsNoticeOpen(bool useFolderAction)
    {
        const string outputPath = @"C:\output\generated.bin";
        var reveal = new RecordingFileRevealService(result: false);
        MainWindowViewModel viewModel = CreateFileRevealViewModel(reveal);
        Assert.True(viewModel.TryShowBuildCompleted(CreateRunResult(succeeded: true, outputPath), build: true));
        var notice = new BuildCompletedNotice { DataContext = viewModel };
        var window = new Window { Width = 360, Height = 500, Content = notice };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            Assert.False(viewModel.BuildResult.HasOpenFolderError);
            Button action = Assert.Single(notice.GetVisualDescendants().OfType<Button>(), button =>
                ReferenceEquals(button.Command, viewModel.BuildResult.RevealOutputCommand) &&
                button.Classes.Contains("fileRevealAction") != useFolderAction);
            Assert.True(action.Focus(NavigationMethod.Tab));
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal([outputPath], reveal.Paths);
            Assert.True(viewModel.BuildResult.IsOpen);
            Assert.True(viewModel.BuildResult.HasOpenFolderError);
            Assert.Equal(viewModel.Text.BuildCompletedOpenFolderError, viewModel.BuildResult.OpenFolderError);
            TextBlock error = Assert.Single(notice.GetVisualDescendants().OfType<TextBlock>(), control =>
                control.Text == viewModel.Text.BuildCompletedOpenFolderError);
            Assert.True(error.IsEffectivelyVisible);
        }
        finally
        {
            window.Close();
        }
    }

    private MainWindowViewModel CreateFileRevealViewModel(IFileRevealService fileRevealService)
    {
        PresentationHostServices services = PresentationTestHost.CreateServices("test-app");
        var viewModel = new MainWindowViewModel(
            "test-shell",
            "test-app",
            ShellLanguage.English,
            services,
            new DelegatingFirmwareInspection(TestHost.FirmwareInspectionExperience),
            fileRevealService);
        return PresentationTestHost.PublishCanonicalCatalog(services, viewModel);
    }

    internal static CompositionRunResult CreateRunResult(
        bool succeeded,
        string? outputPath,
        IReadOnlyList<CompositionIssue>? issues = null)
    {
        DateTimeOffset timestamp = new(2026, 7, 1, 0, 0, 0, TimeSpan.Zero);
        ReadOnlyMemory<byte> outputBytes = succeeded
            ? new byte[] { 0x01, 0x02, 0x03, 0x04 }
            : ReadOnlyMemory<byte>.Empty;
        var report = new CompositionRunReport(
            "ui-smoke-run",
            "test-profile",
            "1.0.0",
            "NT51927",
            "ctrlram-replace",
            "ctrlram-replace",
            CompositionKind.Replace,
            timestamp,
            timestamp,
            [],
            [],
            [],
            issues ?? [],
            new OutputArtifactSummary(
                succeeded ? "firmware.bin" : "No output",
                outputBytes.Length,
                succeeded ? "hash" : "empty-hash",
                committed: succeeded && outputPath is not null));
        return new CompositionRunResult(
            succeeded
                ? CompositionExecutionStatus.Succeeded
                : CompositionExecutionStatus.Failed,
            outputBytes,
            report,
            outputPath,
            inspectionOutputSpaceId: null,
            inspectionReferenceSpaceId: null,
            inspectionReferenceBytes: null,
            inspectionOutputBytes: null,
            outcomeStatus: succeeded ? "Succeeded" : "Blocked");
    }

    private static CompositionRunResult WithCommittedOutputId(
        CompositionRunResult source,
        string committedOutputId)
    {
        return CloneRunResult(source, committedOutputId, source.Report);
    }

    private static CompositionRunResult WithDelivery(
        CompositionRunResult source,
        IReadOnlyList<CompositionDeliveryArtifact> deliveryArtifacts,
        bool isDeliveryComplete = true,
        string? deliveryFailureMessage = null)
    {
        return CloneRunResult(
            source,
            source.CommittedOutputId,
            source.Report,
            deliveryArtifacts,
            isDeliveryComplete,
            deliveryFailureMessage);
    }

    private sealed class RecordingFileRevealService(bool result) : IFileRevealService
    {
        public List<string?> Paths { get; } = [];

        public bool TryRevealFile(string? filePath)
        {
            Paths.Add(filePath);
            return result;
        }
    }
}
