using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;
using Nvt.Core.Launcher.Transport;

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
        Assert.False(BuildOutcomeTests.HasCompletionToast(shell));
        await File.WriteAllBytesAsync(outputPath, [0x42, 0x17], TestContext.Current.CancellationToken);
        released.SetResult(CreateRunResult(succeeded: true, outputPath));
        _ = await run.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.True(shell.RunSession.ActiveRunCompletion.IsCompleted);
        Assert.False(shell.RunSession.IsRunInProgress);
        Assert.False(BuildOutcomeTests.HasCompletionToast(shell));
        Assert.False(shell.BuildResult.HasLatestCommittedOutput);
        GoldenAssert.AssertEqualsGolden((byte[])[0x42, 0x17], await File.ReadAllBytesAsync(outputPath,
            TestContext.Current.CancellationToken));
    }

    private sealed class FailingReceiptHandoff : IStableLauncherHandoff
    {
        public ValueTask<StableLauncherStartResult> TryStartLauncherAsync(CancellationToken cancellationToken)
        {
            return ValueTask.FromResult(new StableLauncherStartResult(StableLauncherStartOutcome.HandoffFailed));
        }
    }

    /// <summary>The normal run-result projection shows the shared toast for its committed output.</summary>
    [Fact]
    public async Task CompletedBuildProjectionShowsCompletionToast()
    {
        string outputPath = Path.Combine(Path.GetTempPath(), "output", "firmware.bin");
        CompositionRunResult result = CreateHistoricalReplaceInspectionResult();
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        await viewModel.RunSession.ProjectAndApplyRunResultAsync(
            viewModel.Replace.CaptureRunContext(viewModel.Replace.SelectedReplaceMode),
            WithCommittedOutputId(result, outputPath),
            build: true,
            TestContext.Current.CancellationToken);

        Assert.True(BuildOutcomeTests.HasCompletionToast(viewModel));
        Assert.Equal(outputPath, viewModel.BuildResult.LatestCommittedOutputPath);
        Assert.True(viewModel.BuildResult.HasLatestCommittedOutput);
    }

    /// <summary>A blocked Build opens its structured report immediately so the no-output reason is visible.</summary>
    [Theory]
    [InlineData("English", "Build did not finish.\nError report: available\nOpen Run reports to review the cause.")]
    [InlineData("Traditional Chinese", "建置未完成。\n錯誤報告：已產生\n請到「執行報告」查看原因。")]
    public async Task BlockedBuildProjectionOpensFailureReport(string language, string expectedToast)
    {
        CompositionRunResult result = CreateRunResult(
            succeeded: false,
            outputPath: null,
            [new CompositionIssue(
                "processor.tool.missing",
                "Combiner executable is not available.",
                "run-ctrlram-postbuild")]);
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.SelectedLanguage = language;

        await viewModel.RunSession.ProjectAndApplyRunResultAsync(
            viewModel.Replace.CaptureRunContext(viewModel.Replace.SelectedReplaceMode),
            result,
            build: true,
            TestContext.Current.CancellationToken);

        Assert.True(viewModel.Reports.IsReportModalOpen);
        Assert.False(BuildOutcomeTests.HasCompletionToast(viewModel));
        Assert.False(viewModel.RunSession.LastRunResult.Succeeded);
        Assert.Equal(expectedToast, viewModel.Reports.ReportToastText);
        Assert.Equal("build report", viewModel.Reports.LoadedReport.SourceName);
        Assert.Contains("Combiner executable is not available", Assert.Single(viewModel.Reports.LoadedReport.Issues).CodeBlock, StringComparison.Ordinal);
    }

    /// <summary>The Preview notification follows the shell language while the history source stays stable.</summary>
    [Theory]
    [InlineData("English", "Preview report ready.\nOpen Run reports to review it.")]
    [InlineData("Traditional Chinese", "預覽報告已就緒。\n請開啟「執行報告」查看。")]
    public async Task PreviewReportToastLocalizesTheAction(string language, string expectedToast)
    {
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel();
        shell.SelectedLanguage = language;
        await shell.RunSession.ProjectAndApplyRunResultAsync(
            shell.Replace.CaptureRunContext(shell.Replace.SelectedReplaceMode),
            CreateRunResult(succeeded: true, outputPath: null),
            build: false,
            TestContext.Current.CancellationToken);

        Assert.Equal(expectedToast, shell.Reports.ReportToastText);
        Assert.Equal("preview report", shell.Reports.LoadedReport.SourceName);
    }

    /// <summary>Exception notifications translate the action without changing the error report identity.</summary>
    [Theory]
    [InlineData("Build", "建置", "ui-build-error-")]
    [InlineData("Preview", "預覽", "ui-preview-error-")]
    public void RunErrorToastKeepsTheOriginalReportIdentity(string action, string label, string runIdPrefix)
    {
        ShellTextResources text = ShellTextResources.For(ShellLanguage.ChineseTraditional);
        var reports = new ReportPresentationViewModel(() => text, static () => { });
        reports.LoadRunErrorReport(action, "test-profile", "NT51926", "single", "Input unavailable.", new Dictionary<string, string>());

        Assert.Equal($"{label}未完成。\n錯誤報告：已產生\n請到「執行報告」查看原因。", reports.ReportToastText);
        Assert.StartsWith(runIdPrefix, reports.LoadedReport.RunId, StringComparison.Ordinal);
        Assert.Equal($"{action} 錯誤報告", reports.LoadedReport.SourceName);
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
                new Dictionary<string, string> { ["tp-input"] = Path.Combine("inputs", "panel.bin") }));

        Assert.True(viewModel.Reports.IsReportModalOpen);
        Assert.Equal("panel.bin" + Environment.NewLine + viewModel.Text.Get("ReportUnknownIssueHint"),
            viewModel.Reports.LoadedReport.PrimaryIssue.Detail);
        Assert.EndsWith("No exact CtrlRAM route.", Assert.Single(viewModel.Reports.LoadedReport.Issues).CodeBlock, StringComparison.Ordinal);
        Assert.Equal("Build did not finish.\nError report: available\nOpen Run reports to review the cause.", viewModel.Reports.ReportToastText);
        Assert.Equal("No output generated", viewModel.Reports.LoadedReport.OutcomeDetail);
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
            (_, _) => ValueTask.FromResult<CompositionRunOutcome>(new CompositionRefusal(
                [new CompositionIssue("AB_FORMAT_CHANGED", "The accepted format publication changed.")])),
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
                // The list also carries files the completion message does not name.
                new CompositionDeliveryArtifact(
                    "intermediate", "ab-dummy-dp", Path.Combine(Path.GetTempPath(), "output", "tpfw.bin"),
                    "tpfw.bin", "tp-hash"),
                new CompositionDeliveryArtifact(
                    "additional-delivery", "ab-a-flashcode", aFlashCodePath, "a.bin", "a-hash"),
            ]);

        Assert.True(viewModel.TryShowBuildCompleted(result, build: true));
        // Previously these names lived only in the panel, not in the shared toast.
        Assert.Equal(viewModel.Text.BuildCompletedTitle, viewModel.Reports.ShellToastTitle);
        Assert.Equal("ab.bin" + Environment.NewLine + "a.bin", viewModel.Reports.ReportToastText);
    }

    /// <summary>A failed second delivery keeps the primary artifact discoverable but never shows the all-success completion toast.</summary>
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
        Assert.False(BuildOutcomeTests.HasCompletionToast(viewModel));
        Assert.Equal(primaryPath, viewModel.BuildResult.LatestCommittedOutputPath);
    }

    /// <summary>Preview, blocked Build, and uncommitted success cannot claim that a BIN is ready.</summary>
    [Fact]
    public void CompletionToastRequiresSuccessfulCommittedBuild()
    {
        string outputPath = Path.Combine(Path.GetTempPath(), "output", "firmware.bin");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        Assert.False(viewModel.TryShowBuildCompleted(CreateRunResult(succeeded: true, outputPath), build: false));
        Assert.False(viewModel.TryShowBuildCompleted(CreateRunResult(succeeded: false, outputPath), build: true));
        Assert.False(viewModel.TryShowBuildCompleted(CreateRunResult(succeeded: true, outputPath: null), build: true));
        Assert.False(BuildOutcomeTests.HasCompletionToast(viewModel));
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
        // Completion must no longer hide the only output-folder action.
        Assert.True(viewModel.IsLatestOutputActionVisible);
        viewModel.Reports.DismissReportToastCommand.Execute(null);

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
                golden!.ReadExpectedOutput(golden.CaseByIc("51926", "nt51926-gen-flash")),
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
        Assert.Equal(viewModel.Text.FileRevealFailedTitle, viewModel.Reports.ShellToastTitle);
        Assert.Equal(viewModel.Text.FormatFileRevealFailedDetail("missing.bin"), viewModel.Reports.ReportToastText);
        Assert.DoesNotContain("firmware", viewModel.Reports.ReportToastText, StringComparison.Ordinal);
        Assert.Equal(@"C:\firmware\missing.bin", viewModel.Reports.ReportToast.Diagnostic);
    }

    /// <summary>A successful rail reveal forwards the exact path and retains it for later use.</summary>
    [Fact]
    public void BuildCompletedRevealSuccessRetainsLatestOutput()
    {
        const string outputPath = @"C:\output\generated.bin";
        var reveal = new RecordingFileRevealService(result: true);
        MainWindowViewModel viewModel = CreateFileRevealViewModel(reveal);
        Assert.True(viewModel.TryShowBuildCompleted(CreateRunResult(succeeded: true, outputPath), build: true));

        viewModel.BuildResult.RevealOutputCommand.Execute(null);

        Assert.Equal([outputPath], reveal.Paths);
        Assert.Equal(outputPath, viewModel.BuildResult.LatestCommittedOutputPath);
        Assert.True(HasCompletionToast(viewModel));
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
