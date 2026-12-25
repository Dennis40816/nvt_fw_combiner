using System.Text.Json;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Exercises Message Center diagnostics and typed Build availability.</summary>
public sealed partial class ShellNavigationSystemTests
{
    /// <summary>A diagnostics picker from a closed and reopened Message Center cannot export.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DiagnosticsPickerRejectsClosedAndReopenedContext(bool chinese)
    {
        StubCatalog catalog = new();
        SystemInformationService diagnostics = new(
            "0.10.3-test", catalog, catalog, CreateExternalEnvironmentLoader(),
            new StubRuntimeProbe(), new StubClock());
        var exporter = new CapturingDiagnosticsExporter();
        MainWindowViewModel shell = new(
            "test", "0.10.3-test", ShellLanguage.English,
            PresentationTestHost.CreateServices("0.10.3-test"),
            new DelegatingFirmwareInspection(TestHost.FirmwareInspectionExperience, batchReader: static (_, _, _) => []),
            systemInformationService: diagnostics,
            systemDiagnosticsExporter: exporter);
        MessageCenterViewModel viewModel = shell.MessageCenter;
        shell.SelectedLanguage = chinese ? "Traditional Chinese" : "English";
        viewModel.OpenCommand.Execute(null);
        var picker = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var modal = new MessageCenterModal { DataContext = viewModel };

        string? pickerLabel = null;
        Task exporting = modal.ExportWithPickerAsync(text =>
        {
            pickerLabel = text.ExportActivityLabel;
            return picker.Task;
        });
        // The old callback receives no language resources. Assert outside it: the export path catches
        // every exception from the picker.
        Assert.Equal(chinese ? "匯出" : "Export", pickerLabel);
        viewModel.CloseCommand.Execute(null);
        viewModel.OpenCommand.Execute(null);
        picker.SetResult("stale-diagnostics.json");
        await exporting;

        Assert.Null(exporter.Bundle);
        Assert.Equal(string.Empty, viewModel.ExportStatus);

        await modal.ExportWithPickerAsync(_ => Task.FromResult<string?>("current-diagnostics.json"));
        Assert.NotNull(exporter.Bundle);
        Assert.Equal(viewModel.Text.DiagnosticsExportedLabel, viewModel.ExportStatus);
    }

    /// <summary>A provider picker error is contained in the existing export status and can be retried.</summary>
    [AvaloniaFact]
    public async Task DiagnosticsPickerFailureIsVisibleAndRetryable()
    {
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel();
        MessageCenterViewModel viewModel = shell.MessageCenter;
        viewModel.OpenCommand.Execute(null);
        var modal = new MessageCenterModal { DataContext = viewModel };

        await modal.ExportWithPickerAsync(_ => Task.FromException<string?>(new IOException("picker failed")));

        Assert.Equal(viewModel.Text.DiagnosticsExportFailedLabel, viewModel.ExportStatus);
        await modal.ExportWithPickerAsync(_ => Task.FromResult<string?>(null));
        Assert.Equal(viewModel.Text.DiagnosticsExportFailedLabel, viewModel.ExportStatus);
    }

    /// <summary>An I/O completion from before close cannot publish status into the reopened modal.</summary>
    [AvaloniaFact]
    public async Task DiagnosticsExportCompletionRejectsReopenedContext()
    {
        var reload = new BlockingReloadCatalog();
        SystemInformationService diagnostics = new(
            "0.10.3-test", new StubCatalog(), reload, CreateExternalEnvironmentLoader(),
            new StubRuntimeProbe(), new StubClock());
        var exporter = new DelayedDiagnosticsExporter();
        MainWindowViewModel shell = new(
            "test", "0.10.3-test", ShellLanguage.English,
            PresentationTestHost.CreateServices("0.10.3-test"),
            new DelegatingFirmwareInspection(TestHost.FirmwareInspectionExperience, batchReader: static (_, _, _) => []),
            systemInformationService: diagnostics,
            systemDiagnosticsExporter: exporter);
        MessageCenterViewModel viewModel = shell.MessageCenter;
        viewModel.OpenCommand.Execute(null);

        Task refresh = viewModel.RefreshCommand.ExecuteAsync(null);
        try
        {
            await reload.ReloadEntered.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            MessageCenterActivityItem blocker = Assert.Single(viewModel.ActivityItems);
            viewModel.ShowErrorActivityCommand.Execute(null);
            Assert.Equal(blocker, Assert.Single(viewModel.ActivityItems));
            viewModel.ShowWarningActivityCommand.Execute(null);
            Assert.Empty(viewModel.ActivityItems);

            Task exporting = viewModel.ExportAsync("diagnostics.json", TestContext.Current.CancellationToken);
            SystemDiagnosticsBundle bundle = await exporter.Entered.Task.WaitAsync(
                TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.Equal(["catalog.invalid"], bundle.Current.CatalogIssueCodes);
            Assert.Equal(Assert.Single(bundle.Current.ActiveDiagnostics),
                Assert.Single(bundle.Activities, entry => entry.Code == SystemActivityCodes.DiagnosticActivated).Diagnostic);
            Assert.Contains(bundle.Activities, entry => entry.Code == SystemActivityCodes.DiagnosticsRefreshRequested);

            viewModel.CloseCommand.Execute(null);
            viewModel.OpenCommand.Execute(null);
            viewModel.ShowImportantActivityCommand.Execute(null);
            exporter.Release.SetResult();
            await exporting;
            Assert.True(exporter.Completed);
            Assert.Equal(string.Empty, viewModel.ExportStatus);
            Assert.DoesNotContain(diagnostics.Activity, entry => entry.Code == SystemActivityCodes.DiagnosticsExported);
        }
        finally
        {
            reload.ReleaseReload.SetResult();
            await refresh;
        }
        _ = Assert.Single(viewModel.ActivityItems);
    }

    private sealed class DelayedDiagnosticsExporter : Application.Ports.ISystemDiagnosticsExporter
    {
        internal TaskCompletionSource<SystemDiagnosticsBundle> Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal bool Completed { get; private set; }

        public async ValueTask ExportAsync(SystemDiagnosticsBundle bundle, string destinationPath,
            CancellationToken cancellationToken)
        {
            Entered.SetResult(bundle);
            await Release.Task.WaitAsync(cancellationToken);
            Completed = true;
        }
    }

    /// <summary>A typed external discovery failure becomes a warning without escaping the refresh command.</summary>
    [Fact]
    public async Task ExternalEnvironmentFailureRemainsVisibleAndRetryable()
    {
        var loader = new ExternalProcessorEnvironmentLoader(static (_, _) =>
            ValueTask.FromException<ExternalProcessorRuntimeEnvironment>(
                new InvalidDataException("invalid manifest")));
        StubCatalog catalog = new();
        var diagnostics = new SystemInformationService(
            "0.10.5-test",
            catalog,
            catalog,
            loader,
            new StubRuntimeProbe(),
            new StubClock());
        var text = ShellTextResources.For(ShellLanguage.English);
        var viewModel = new MessageCenterViewModel(
            () => text,
            diagnostics,
            loader,
            new CapturingDiagnosticsExporter(),
            new ReportPresentationViewModel(() => text, static () => { }),
            static _ => { });

        await viewModel.RefreshCommand.ExecuteAsync(null);

        MessageCenterDiagnosticItem warning = Assert.Single(viewModel.ActiveDiagnostics);
        Assert.Equal(SystemDiagnosticCodes.ExternalProcessorEnvironmentUnavailable, warning.Code);
        Assert.Contains("Unavailable", viewModel.ExternalEnvironmentSummary, StringComparison.Ordinal);
        Assert.False(viewModel.IsGlobalBuildBlocked);
        Assert.False(viewModel.IsRefreshInProgress);
    }

    /// <summary>An explicit operator refresh supersedes startup discovery and publishes its own generation.</summary>
    [Fact]
    public async Task ExplicitRefreshSupersedesStartupExternalEnvironmentLoad()
    {
        var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseSecond = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int attempts = 0;
        var loader = new ExternalProcessorEnvironmentLoader(async (progress, cancellationToken) =>
        {
            int attempt = Interlocked.Increment(ref attempts);
            progress(0, 1);
            if (attempt == 1)
            {
                firstStarted.SetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }
            secondStarted.SetResult();
            await releaseSecond.Task.WaitAsync(cancellationToken);
            progress(1, 1);
            return new ExternalProcessorRuntimeEnvironment(
                null,
                UnusedReadinessProvider.Instance,
                0);
        });
        StubCatalog catalog = new();
        var diagnostics = new SystemInformationService(
            "0.10.5-test",
            catalog,
            catalog,
            loader,
            new StubRuntimeProbe(),
            new StubClock());
        var text = ShellTextResources.For(ShellLanguage.English);
        var viewModel = new MessageCenterViewModel(
            () => text,
            diagnostics,
            loader,
            new CapturingDiagnosticsExporter(),
            new ReportPresentationViewModel(() => text, static () => { }),
            static _ => { });
        var startupProgress = new List<(long Completed, long Total)>();

        Task startup =
            viewModel.RefreshExternalEnvironmentAfterStartupAsync(
                (completed, total) => startupProgress.Add((completed, total)),
                TestContext.Current.CancellationToken);
        await firstStarted.Task.WaitAsync(
            TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Task refresh = viewModel.RefreshCommand.ExecuteAsync(null);
        await secondStarted.Task.WaitAsync(
            TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        _ = await Assert.ThrowsAsync<ShellPreloadSupersededException>(() => startup);
        Assert.True(viewModel.IsRefreshInProgress);
        Assert.Equal(text.RefreshingDiagnosticsLabel, viewModel.RefreshActionLabel);
        Assert.Contains("Loading", viewModel.ExternalEnvironmentSummary, StringComparison.Ordinal);
        releaseSecond.SetResult();
        await refresh;

        Assert.Equal([(0L, 1L)], startupProgress);
        Assert.Equal(2, attempts);
        Assert.Equal(ExternalProcessorEnvironmentState.Current, loader.Current.State);
        Assert.False(viewModel.IsRefreshInProgress);
        Assert.Contains("generation 1", viewModel.ExternalEnvironmentSummary, StringComparison.Ordinal);
    }

    /// <summary>Cold catalog state owns the badge/global Build blocker and refresh clears it without a report.</summary>
    [Fact]
    public async Task MessageCenterKeepsSystemLifecycleSeparateFromRunReports()
    {
        StubCatalog catalog = new();
        SystemInformationService diagnostics = new(
            "0.10.3-test",
            catalog,
            catalog,
            CreateExternalEnvironmentLoader(),
            new StubRuntimeProbe(),
            new StubClock());
        var exporter = new CapturingDiagnosticsExporter();
        PresentationHostServices services = PresentationTestHost.CreateServices("0.10.3-test");
        MainWindowViewModel viewModel = new(
            "test",
            "0.10.3-test",
            ShellLanguage.English,
            services,
            new DelegatingFirmwareInspection(
                TestHost.FirmwareInspectionExperience,
                batchReader: static (_, _, _) => []),
            systemInformationService: diagnostics,
            systemDiagnosticsExporter: exporter);
        _ = PresentationTestHost.PublishCanonicalCatalog(services, viewModel);

        Assert.Equal(1, viewModel.MessageCenter.ActiveBadgeCount);
        Assert.NotNull(viewModel.MessageCenter.GlobalBuildBlocker);
        Assert.Empty(viewModel.Reports.ReportHistoryEntries);
        Assert.Contains("The capability catalog is unavailable.", viewModel.MergeBuildBlockerText,
            StringComparison.Ordinal);

        viewModel.MessageCenter.OpenCommand.Execute(null);
        viewModel.MessageCenter.ShowRunReportsCommand.Execute(null);
        Assert.True(viewModel.MessageCenter.IsOpen);
        Assert.True(viewModel.MessageCenter.IsRunReportsSelected);
        Assert.Same(viewModel.Reports, viewModel.MessageCenter.Reports);

        await viewModel.MessageCenter.RefreshCommand.ExecuteAsync(null);

        Assert.Equal(0, viewModel.MessageCenter.ActiveBadgeCount);
        Assert.Null(viewModel.MessageCenter.GlobalBuildBlocker);
        Assert.Equal(
            CapabilityActionReadinessIssueCodes.InputPending,
            viewModel.Merge.PrimaryBuildBlocker?.Code);
        Assert.Equal(
            CapabilityActionReadinessIssueCodes.InputPending,
            viewModel.Replace.PrimaryBuildBlocker?.Code);
        Assert.Empty(viewModel.Reports.ReportHistoryEntries);
        Assert.Contains(diagnostics.CreateBundle().Activities, activity =>
            activity.Code == SystemActivityCodes.DiagnosticResolved &&
            activity.SubjectId == SystemDiagnosticCodes.CapabilityCatalogUnavailable);
    }

    /// <summary>Shell selection operations publish path-free Debug activity through the sole service.</summary>
    [Fact]
    public void ShellNavigationAndContextSelectionAreRecordedAsUserActivity()
    {
        StubCatalog catalog = new();
        SystemInformationService diagnostics = new(
            "0.10.6-test",
            catalog,
            catalog,
            CreateExternalEnvironmentLoader(),
            new StubRuntimeProbe(),
            new StubClock());
        PresentationHostServices services = PresentationTestHost.CreateServices("0.10.6-test");
        MainWindowViewModel viewModel = new(
            "test",
            "0.10.6-test",
            ShellLanguage.English,
            services,
            new DelegatingFirmwareInspection(
                TestHost.FirmwareInspectionExperience,
                batchReader: static (_, _, _) => []),
            systemInformationService: diagnostics,
            systemDiagnosticsExporter: new CapturingDiagnosticsExporter());
        _ = PresentationTestHost.PublishCanonicalCatalog(services, viewModel);

        viewModel.ShowMergeCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51928";
        viewModel.WorkflowSession.SelectedIc = "NT51950";
        viewModel.Merge.SelectedMergeMode = ExperienceIds.AbMerge;
        viewModel.OpenSettingsCommand.Execute(null);

        Assert.Contains(diagnostics.Activity, activity =>
            activity.Code == SystemActivityCodes.UserNavigated && activity.SubjectId == "Merge");
        _ = Assert.Single(diagnostics.Activity, activity =>
            activity.Code == SystemActivityCodes.IcSelected && activity.SubjectId == "NT51950");
        Assert.Contains(diagnostics.Activity, activity =>
            activity.Code == SystemActivityCodes.ModeSelected && activity.SubjectId == ExperienceIds.AbMerge);
        Assert.Contains(diagnostics.Activity, activity => activity.Code == SystemActivityCodes.SettingsOpened);
    }

    /// <summary>Home confirmation records only actual context changes; passive restoration stays silent.</summary>
    [Fact]
    public void HomeContextConfirmationRecordsEachActualSelectionExactlyOnce()
    {
        StubCatalog catalog = new();
        SystemInformationService diagnostics = new(
            "0.10.6-test",
            catalog,
            catalog,
            CreateExternalEnvironmentLoader(),
            new StubRuntimeProbe(),
            new StubClock());
        PresentationHostServices services = PresentationTestHost.CreateServices("0.10.6-test");
        MainWindowViewModel viewModel = new(
            "test",
            "0.10.6-test",
            ShellLanguage.English,
            services,
            new DelegatingFirmwareInspection(
                TestHost.FirmwareInspectionExperience,
                batchReader: static (_, _, _) => []),
            systemInformationService: diagnostics,
            systemDiagnosticsExporter: new CapturingDiagnosticsExporter());
        _ = PresentationTestHost.PublishCanonicalCatalog(services, viewModel);

        viewModel.BeginCtrlRamReplaceFromHomeCommand.Execute(null);
        viewModel.WorkflowSession.WorkflowContextSetup.SelectedIc = "NT51927";
        viewModel.WorkflowSession.WorkflowContextSetup.SelectedNumberChoice =
            viewModel.WorkflowSession.WorkflowContextSetup.NumberChoices.Single(choice =>
                choice.Token == "3");
        viewModel.WorkflowSession.ConfirmWorkflowContextCommand.Execute(null);

        viewModel.ShowHomeCommand.Execute(null);
        viewModel.BeginCtrlRamReplaceFromHomeCommand.Execute(null);
        viewModel.WorkflowSession.ConfirmWorkflowContextCommand.Execute(null);
        viewModel.ShowMergeCommand.Execute(null);
        viewModel.ShowReplaceCommand.Execute(null);

        _ = Assert.Single(diagnostics.Activity, activity =>
            activity.Code == SystemActivityCodes.IcSelected &&
            activity.SubjectId == "NT51927");
        _ = Assert.Single(diagnostics.Activity, activity =>
            activity.Code == SystemActivityCodes.NumberSelected &&
            activity.SubjectId == "3" &&
            activity.ContextId == "NT51927");
    }

    /// <summary>Build and catalog projections use approved localized instructions without changing availability.</summary>
    [Fact]
    public async Task BuildBlockerAndDiagnosticsUseLocalizedUiProjections()
    {
        StubCatalog catalog = new();
        SystemInformationService diagnostics = new(
            "0.10.3-test",
            catalog,
            catalog,
            CreateExternalEnvironmentLoader(),
            new StubRuntimeProbe(),
            new StubClock());
        PresentationHostServices services = PresentationTestHost.CreateServices("0.10.3-test");
        MainWindowViewModel viewModel = new(
            "test",
            "0.10.3-test",
            ShellLanguage.ChineseTraditional,
            services,
            new DelegatingFirmwareInspection(
                TestHost.FirmwareInspectionExperience,
                batchReader: static (_, _, _) => []),
            systemInformationService: diagnostics,
            systemDiagnosticsExporter: new CapturingDiagnosticsExporter());
        _ = PresentationTestHost.PublishCanonicalCatalog(services, viewModel);
        viewModel.MessageCenter.OpenCommand.Execute(null);

        Assert.True(viewModel.MessageCenter.IsOpen);
        Assert.True(viewModel.MessageCenter.IsSystemInformationSelected);
        MessageCenterDiagnosticItem item = Assert.Single(viewModel.MessageCenter.ActiveDiagnostics);
        Assert.Equal("功能目錄無法使用。\n目前沒有有效的目錄快照；Build 需要有效快照。\n請在「系統活動」按「重新整理」。", item.Message);
        Assert.Empty(item.Action);
        Assert.Equal(SystemDiagnosticSeverity.Blocking, item.Severity);
        Assert.Contains("1 個目前診斷", viewModel.MessageCenter.MessageCenterAccessibleName,
            StringComparison.Ordinal);

        await viewModel.MessageCenter.RefreshCommand.ExecuteAsync(null);

        Assert.Contains("Build 所需條件尚未就緒。\n請確認工作流程選擇及必要輸入。", viewModel.MergeBuildBlockerText,
            StringComparison.Ordinal);
        Assert.False(viewModel.Merge.CanBuildMerge);

        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, args) => changed.Add(args.PropertyName);
        viewModel.SelectedLanguage = "English";
        viewModel.SelectedLanguage = "Traditional Chinese";

        Assert.Contains(nameof(MainWindowViewModel.MergeBuildBlockerText), changed);
        Assert.Contains(nameof(MainWindowViewModel.ReplaceBuildBlockerText), changed);
        Assert.Contains("Build 所需條件尚未就緒。\n請確認工作流程選擇及必要輸入。", viewModel.MergeBuildBlockerText,
            StringComparison.Ordinal);
    }

    /// <summary>Only a changed publication token requests structured-session rebinding.</summary>
    [Fact]
    public async Task RefreshCallbackDistinguishesSameTokenLkgFromFreshPublication()
    {
        CanonicalSupportMatrixSnapshot first = Matrix("catalog:first");
        bool[] sameTokenCallbacks = await CaptureRefreshCallbacksAsync(new SequencedCatalog(
            Result(CanonicalSupportMatrixCatalogState.Current, first),
            Result(
                CanonicalSupportMatrixCatalogState.LastKnownGood,
                first,
                new CapabilityCatalogIssue("catalog.reload.failed", "private", null))));
        bool[] freshTokenCallbacks = await CaptureRefreshCallbacksAsync(new SequencedCatalog(
            Result(CanonicalSupportMatrixCatalogState.Current, first),
            Result(CanonicalSupportMatrixCatalogState.Current, Matrix("catalog:second"))));

        Assert.Equal([false, false], sameTokenCallbacks);
        Assert.Equal([false, true], freshTokenCallbacks);
    }

    /// <summary>A same-token LKG warning preserves an already verified Standard Merge session.</summary>
    [Fact]
    public async Task SameTokenLkgReloadRetainsVerifiedStandardMergeSession()
    {
        using var golden = StandardMergeGoldenManifest.Load();
        JsonElement goldenCase = golden.CaseByIc("51926", "nt51926-gen-flash");
        CanonicalSupportMatrixSnapshot current = Matrix("catalog:retained");
        var catalog = new SequencedCatalog(
            Result(CanonicalSupportMatrixCatalogState.Current, current),
            Result(
                CanonicalSupportMatrixCatalogState.LastKnownGood,
                current,
                new CapabilityCatalogIssue("catalog.reload.failed", "private", null)));
        var reader = new BlockingInspectionReader(
            (BuiltInFirmwareInspection)TestHost.FirmwareInspectionExperience);
        MainWindowViewModel viewModel = CreateDiagnosticsViewModel(
            catalog,
            (_, inputs) => reader.ObserveBatch(inputs));
        viewModel.ShowMergeCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51926";
        await viewModel.WorkflowSession.SetSlotFileAsync(
            CompositionSlotIds.MergeDp,
            golden.ManifestPath(goldenCase.GetProperty("inputs").GetProperty("dp-input")),
            TestContext.Current.CancellationToken);
        await viewModel.WorkflowSession.SetSlotFileAsync(
            CompositionSlotIds.MergeTp,
            golden.ManifestPath(goldenCase.GetProperty("inputs").GetProperty("tp-input")),
            TestContext.Current.CancellationToken);
        Assert.True(viewModel.Merge.CanBuildMerge);
        int inspectionBatchCount = reader.BatchCount;

        await viewModel.MessageCenter.RefreshCommand.ExecuteAsync(null);

        Assert.Equal(inspectionBatchCount, reader.BatchCount);
        Assert.True(viewModel.Merge.CanBuildMerge);
        Assert.All(viewModel.Merge.MergeSlots.Where(static slot => !slot.IsOptional), static slot =>
            Assert.Contains(
                slot.SemanticState,
                new[] { FirmwareSlotSemanticState.Verified, FirmwareSlotSemanticState.Warning }));
        Assert.Equal(
            CanonicalSupportMatrixCatalogState.LastKnownGood,
            viewModel.MessageCenter.Current.CatalogState);
    }

    /// <summary>A fresh token fail-closes CtrlRAM Replace until automatic reinspection republishes readiness.</summary>
    [Fact]
    public async Task FreshTokenReloadReinspectsVerifiedCtrlRamReplaceBeforeBuildReturns()
    {
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-ui-message-center-rebind");
        PresentationHostServices services = PresentationTestHost.CreateServices(
            "0.10.6-message-center-rebind-test");
        var reader = new BlockingInspectionReader(
            (BuiltInFirmwareInspection)services.Composition.FirmwareInspection);
        var viewModel = new MainWindowViewModel(
            "test",
            "0.10.6-message-center-rebind-test",
            ShellLanguage.English,
            services,
            new DelegatingFirmwareInspection(
                services.Composition.FirmwareInspection,
                batchReader: reader.Read));
        _ = PresentationTestHost.PublishCanonicalCatalog(services, viewModel);
        ResolutionToken originalToken = services.Composition.Capabilities
            .GetSelectorPublication().ResolutionToken;
        viewModel.WorkflowSession.SelectedIc = "NT51950";
        OpenReplace(viewModel, ExperienceIds.CtrlRamReplace);
        viewModel.SetSlotFile(
            CompositionSlotIds.ReplaceBase,
            workspace.Write("reference.bin", ReadCtrlRamReference()));
        viewModel.SetSlotFile(
            "replace-ctrlram-normal",
            workspace.Write("initial-code.bin", ReadCtrlRamNormalSource()));
        Assert.True(viewModel.Replace.CanBuildReplace);
        reader.BlockNextBatch();

        await viewModel.MessageCenter.RefreshCommand.ExecuteAsync(null);
        ResolutionToken refreshedToken = services.Composition.Capabilities
            .GetSelectorPublication().ResolutionToken;
        Assert.NotEqual(originalToken, refreshedToken);
        Assert.Equal(refreshedToken.Value, viewModel.MessageCenter.Current.PublicationToken);
        try
        {
            await reader.InspectionEntered.Task.WaitAsync(
                TimeSpan.FromSeconds(5),
                TestContext.Current.CancellationToken);
            Assert.False(viewModel.Replace.CanBuildReplace);
            Assert.True(CurrentInspection(viewModel).IsRunning);
        }
        finally
        {
            reader.ReleaseInspection.SetResult();
        }

        await CurrentInspection(viewModel).ActiveTask;
        Assert.True(viewModel.Replace.CanBuildReplace, viewModel.Replace.ReplaceReadinessStatus);
    }

    /// <summary>The icon rotates while the catalog is busy. Reduced motion keeps the same accessible progress.</summary>
    [AvaloniaFact]
    public async Task MessageCenterRefreshAnimatesOnlyWhileBusyAndMotionIsEnabled()
    {
        var catalog = new BlockingReloadCatalog();
        MainWindowViewModel shell = await Task.Run(() => CreateDiagnosticsViewModel(catalog, null), TestContext.Current.CancellationToken);
        shell.IsReducedMotionEnabled = false;
        MessageCenterViewModel center = shell.MessageCenter;
        center.OpenCommand.Execute(null);
        var modal = new MessageCenterModal { DataContext = center };
        var window = new Window { DataContext = shell, Content = modal, Width = 980, Height = 640 };
        window.Show();
        try
        {
            Button button = Assert.Single(modal.GetVisualDescendants().OfType<Button>(), item => item.Command == center.RefreshCommand);
            Avalonia.Controls.Shapes.Path icon = Assert.IsType<Avalonia.Controls.Shapes.Path>(button.Content);
            RotateTransform rotation = Assert.IsType<RotateTransform>(icon.RenderTransform);
            Task refresh = center.RefreshCommand.ExecuteAsync(null);
            try
            {
                await catalog.ReloadEntered.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
                for (int tick = 0; tick < 40 && rotation.Angle == 0; tick++)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(50), TestContext.Current.CancellationToken);
                    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                    Dispatcher.UIThread.RunJobs();
                }
                Assert.NotEqual(0, rotation.Angle);
                Assert.DoesNotContain(modal.GetVisualDescendants().OfType<TextBlock>(),
                    block => block.IsEffectivelyVisible && block.Text == shell.Text.RefreshingDiagnosticsLabel);
                shell.IsReducedMotionEnabled = true;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(0, rotation.Angle);
                Assert.Equal(shell.Text.RefreshingDiagnosticsLabel, AutomationProperties.GetName(button));
                Assert.Equal(shell.Text.RefreshingDiagnosticsLabel, ToolTip.GetTip(button));
                // Without the animation the progress must stay visible as text.
                _ = Assert.Single(modal.GetVisualDescendants().OfType<TextBlock>(),
                    block => block.IsEffectivelyVisible && block.Text == shell.Text.RefreshingDiagnosticsLabel);
                shell.IsReducedMotionEnabled = false;
            }
            finally
            {
                catalog.ReleaseReload.SetResult();
                await refresh;
            }
            Assert.Equal(shell.Text.RefreshDiagnosticsLabel, AutomationProperties.GetName(button));
            Assert.Equal(0, rotation.Angle);
        }
        finally { window.Close(); }
    }

    /// <summary>Refresh publishes the localized action name even when an observer fails.</summary>
    [Fact]
    public async Task RefreshCommandPublishesVisibleProgressUntilReloadCompletes()
    {
        var catalog = new BlockingReloadCatalog();
        MainWindowViewModel viewModel = CreateDiagnosticsViewModel(
            catalog,
            firmwareInspectionObserver: null);
        viewModel.PropertyChanged +=
            static (_, _) => throw new InvalidOperationException("Shell observer failed.");
        viewModel.MessageCenter.PropertyChanged +=
            static (_, _) => throw new InvalidOperationException("Diagnostics observer failed.");
        Task refresh = viewModel.MessageCenter.RefreshCommand.ExecuteAsync(null);
        Task startupRefresh = Task.CompletedTask;
        try
        {
            await catalog.ReloadEntered.Task.WaitAsync(
                TimeSpan.FromSeconds(5),
                TestContext.Current.CancellationToken);
            Assert.True(viewModel.MessageCenter.IsRefreshInProgress);
            Assert.Equal(
                viewModel.Text.RefreshingDiagnosticsLabel,
                viewModel.MessageCenter.RefreshActionLabel);
            startupRefresh = viewModel.MessageCenter.RefreshAfterStartupAsync(
                TestContext.Current.CancellationToken);
            Assert.False(startupRefresh.IsCompleted);
        }
        finally
        {
            catalog.ReleaseReload.SetResult();
        }

        await Task.WhenAll(refresh, startupRefresh);
        Assert.False(viewModel.MessageCenter.IsRefreshInProgress);
        Assert.Equal(
            viewModel.Text.RefreshDiagnosticsLabel,
            viewModel.MessageCenter.RefreshActionLabel);
    }

    /// <summary>Diagnostics export consumes only the System Information bundle and never creates report history.</summary>
    [Fact]
    public async Task DiagnosticsExportDoesNotCreateBuildReport()
    {
        StubCatalog catalog = new();
        SystemInformationService diagnostics = new(
            "0.10.3-test",
            catalog,
            catalog,
            CreateExternalEnvironmentLoader(),
            new StubRuntimeProbe(),
            new StubClock());
        var exporter = new CapturingDiagnosticsExporter();
        MainWindowViewModel viewModel = new(
            "test",
            "0.10.3-test",
            ShellLanguage.English,
            PresentationTestHost.CreateServices("0.10.3-test"),
            new DelegatingFirmwareInspection(
                TestHost.FirmwareInspectionExperience,
                batchReader: static (_, _, _) => []),
            systemInformationService: diagnostics,
            systemDiagnosticsExporter: exporter);

        await viewModel.MessageCenter.ExportAsync(
            "ignored.json",
            TestContext.Current.CancellationToken);

        Assert.NotNull(exporter.Bundle);
        Assert.Equal(SystemDiagnosticsBundle.CurrentSchemaVersion, exporter.Bundle.SchemaVersion);
        Assert.Empty(viewModel.Reports.ReportHistoryEntries);
        Assert.False(viewModel.Reports.HasLoadedReport);
    }

    private static async Task<bool[]> CaptureRefreshCallbacksAsync(SequencedCatalog catalog)
    {
        SystemInformationService diagnostics = new(
            "0.10.3-test",
            catalog,
            catalog,
            CreateExternalEnvironmentLoader(),
            new StubRuntimeProbe(),
            new StubClock());
        var text = ShellTextResources.For(ShellLanguage.English);
        var reports = new ReportPresentationViewModel(() => text, static () => { });
        var callbacks = new List<bool>();
        var viewModel = new MessageCenterViewModel(
            () => text,
            diagnostics,
            CreateExternalEnvironmentLoader(),
            new CapturingDiagnosticsExporter(),
            reports,
            callbacks.Add);

        await viewModel.RefreshCommand.ExecuteAsync(null);

        return [.. callbacks];
    }

    private static MainWindowViewModel CreateDiagnosticsViewModel(
        ICanonicalSupportMatrixQuery catalog,
        Action<
            string,
            IReadOnlyList<FirmwareInspectionSnapshotInput>>? firmwareInspectionObserver)
    {
        ICanonicalCapabilityCatalogReloader reloader = catalog as ICanonicalCapabilityCatalogReloader ??
            throw new ArgumentException("The diagnostic test catalog must support reload.", nameof(catalog));
        SystemInformationService diagnostics = new(
            "0.10.3-test",
            catalog,
            reloader,
            CreateExternalEnvironmentLoader(),
            new StubRuntimeProbe(),
            new StubClock());
        PresentationHostServices services = PresentationTestHost.CreateServices("0.10.3-test");
        var viewModel = new MainWindowViewModel(
            "test",
            "0.10.3-test",
            ShellLanguage.English,
            services,
            new DelegatingFirmwareInspection(
                services.Composition.FirmwareInspection,
                batchStarted: firmwareInspectionObserver),
            systemInformationService: diagnostics,
            systemDiagnosticsExporter: new CapturingDiagnosticsExporter());
        return PresentationTestHost.PublishCanonicalCatalog(services, viewModel);
    }

    private static ExternalProcessorEnvironmentLoader CreateExternalEnvironmentLoader()
    {
        return new ExternalProcessorEnvironmentLoader(Path.Combine(
            Path.GetTempPath(),
            $"nfc-ui-empty-external-environment-{Guid.NewGuid():N}"));
    }

    private static CanonicalSupportMatrixQueryResult Result(
        CanonicalSupportMatrixCatalogState state,
        CanonicalSupportMatrixSnapshot? matrix,
        params CapabilityCatalogIssue[] issues)
    {
        return new CanonicalSupportMatrixQueryResult(state, matrix, issues);
    }

    private static CanonicalSupportMatrixSnapshot Matrix(string token)
    {
        return new CanonicalSupportMatrixSnapshot(
            "canonical-capability-policy",
            "1.5.0",
            new string('a', 64),
            new ResolutionToken(token),
            [], new CapabilityCatalogSummary(0, 0, 0));
    }

}
