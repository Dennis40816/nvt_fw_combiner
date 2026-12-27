using System.Text;
using System.Text.Json;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class ReportReviewHistoryTests
{
    /// <summary>Verifies report history can reopen earlier reports without adding a new run.</summary>
    [Fact]
    public async Task ReportHistoryTracksSessionReportsAndReopensEarlierEntry()
    {
        string previewJson = ReportJsonSamples.Succeeded(
            runId: "preview-run",
            outputSize: 16,
            outputSha256: "abcdef0123456789abcdef");
        string buildJson = ReportJsonSamples.CtrlRamCommandSucceeded();
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        viewModel.Reports.LoadReportJson(previewJson, "preview-report.json");
        viewModel.Reports.LoadReportJson(buildJson, "build-report.json");

        Assert.True(viewModel.Reports.HasReportHistory);
        Assert.Equal(2, viewModel.Reports.ReportHistoryCount);
        Assert.Equal("2 report(s)", viewModel.Reports.RunReportSummary);
        Assert.Equal("nt51927-ctrlram-replace (NT51927)", viewModel.Reports.ReportHistoryEntries[0].Title);
        Assert.Equal("1 command", viewModel.Reports.ReportHistoryEntries[0].CommandSummary);
        Assert.Equal("nt51927-standard-merge-gen-flash (NT51927)", viewModel.Reports.ReportHistoryEntries[1].Title);
        Assert.Equal("abcdef0123456789...", viewModel.Reports.ReportHistoryEntries[1].OutputHash);

        viewModel.Reports.ShowReportHistoryCommand.Execute(null);

        Assert.True(viewModel.Reports.IsReportModalOpen);
        Assert.True(viewModel.Reports.IsReportHistoryViewOpen);
        Assert.False(viewModel.Reports.IsReportReviewViewOpen);

        await viewModel.Reports.OpenReportHistoryEntryAsyncCommand.ExecuteAsync(viewModel.Reports.ReportHistoryEntries[1]);

        Assert.True(viewModel.Reports.IsReportModalOpen);
        Assert.False(viewModel.Reports.IsReportHistoryViewOpen);
        Assert.True(viewModel.Reports.IsReportReviewViewOpen);
        Assert.False(viewModel.Reports.HasReportToast);
        Assert.Equal("preview-report.json", viewModel.Reports.LoadedReport.SourceName);
        Assert.Equal("nt51927-standard-merge-gen-flash (NT51927)", viewModel.Reports.LoadedReport.Title);
        Assert.Equal(previewJson, viewModel.Reports.LoadedReportJson);
        Assert.Equal(2, viewModel.Reports.ReportHistoryCount);

        viewModel.Reports.ShowReportHistoryCommand.Execute(null);
        viewModel.Reports.RemoveReportHistoryEntryCommand.Execute(viewModel.Reports.ReportHistoryEntries[0]);

        Assert.True(viewModel.Reports.HasReportHistory);
        Assert.Equal(1, viewModel.Reports.ReportHistoryCount);
        Assert.Equal("1 report(s)", viewModel.Reports.RunReportSummary);
        Assert.Equal("nt51927-standard-merge-gen-flash (NT51927)", Assert.Single(viewModel.Reports.ReportHistoryEntries).Title);

        viewModel.Reports.ClearReportHistoryCommand.Execute(null);

        Assert.True(viewModel.Reports.IsHistoryDeleteConfirmationOpen);
        Assert.Equal(1, viewModel.Reports.ReportHistoryCount);
        viewModel.Reports.CancelReportHistoryDeletionCommand.Execute(null);
        Assert.False(viewModel.Reports.IsHistoryDeleteConfirmationOpen);
        Assert.Equal(1, viewModel.Reports.ReportHistoryCount);
        viewModel.Reports.ClearReportHistoryCommand.Execute(null);
        viewModel.Reports.ConfirmReportHistoryDeletionCommand.Execute(null);

        Assert.False(viewModel.Reports.HasReportHistory);
        Assert.True(viewModel.Reports.IsReportHistoryEmpty);
        Assert.Equal(0, viewModel.Reports.ReportHistoryCount);
        Assert.Equal("0 report(s)", viewModel.Reports.RunReportSummary);
        Assert.False(viewModel.Reports.CanOpenReportHistory);
        Assert.False(viewModel.Reports.ShowReportHistoryCommand.CanExecute(null));
        Assert.False(viewModel.Reports.ClearReportHistoryCommand.CanExecute(null));
        Assert.True(viewModel.Reports.HasLoadedReport);
        Assert.Equal("preview-report.json", viewModel.Reports.LoadedReport.SourceName);
    }

    /// <summary>All history outcomes follow language changes in both directions.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReportHistoryRelocalizesAllOutcomesInBothDirections(bool warningLoaded)
    {
        using var uiThread = new UiThreadTestContext();
        await uiThread.InvokeAsync(async () =>
        {
            MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
            string cleanJson = ReportJsonSamples.Succeeded(runId: "clean-preview");
            string warningJson = ReportJsonSamples.CtrlRamWarning(runId: "warning-preview");
            viewModel.Reports.LoadReportJson(
                warningLoaded ? cleanJson : warningJson, "first-preview.json");
            viewModel.Reports.LoadReportJson(
                warningLoaded ? warningJson : cleanJson, "second-preview.json");
            string loadedJson = viewModel.Reports.LoadedReportJson;
            ReportHistorySnapshot[] original = [.. viewModel.Reports.ExportReportHistory()];
            int[] sequences =
                [.. viewModel.Reports.ReportHistoryEntries.Select(entry => entry.Sequence)];
            long storedBytes = viewModel.Reports.ReportHistoryTotalBytes;

            for (int pass = 0; pass < 2; pass++)
            {
                bool chinese = pass == 0;
                viewModel.SelectedLanguage = chinese ? "Traditional Chinese" : "English";
                Task relocalization = Assert.IsType<Task>(
                    viewModel.Reports.RelocalizationTask, exactMatch: false);
                await relocalization;
                viewModel.Reports.ShowReportHistoryCommand.Execute(null);

                Assert.True(viewModel.Reports.IsReportHistoryViewOpen);
                Assert.Equal(2, viewModel.Reports.ReportHistoryCount);
                Assert.Equal(sequences,
                    viewModel.Reports.ReportHistoryEntries.Select(entry => entry.Sequence));
                Assert.Equal(storedBytes, viewModel.Reports.ReportHistoryTotalBytes);
                Assert.Equal(loadedJson, viewModel.Reports.LoadedReportJson);
                for (int index = 0; index < original.Length; index++)
                {
                    ReportHistoryEntryViewModel entry =
                        viewModel.Reports.ReportHistoryEntries[index];
                    string expected = entry.ReportJson == warningJson
                        ? chinese ? "成功 · 警告數：1" : "Succeeded · warnings: 1"
                        : chinese ? "成功" : "Succeeded";
                    Assert.Equal(expected, entry.Status);
                    Assert.Equal(original[index].ReportJson, entry.ReportJson);
                    Assert.Equal(original[index].SourceName, entry.SourceName);
                    Assert.Equal(original[index].OutputArtifactPath, entry.ArtifactPath);
                }
                Assert.Equal(viewModel.Reports.ReportHistoryEntries[0].Status,
                    viewModel.Reports.LoadedReport.Status);
            }
        });
    }

    private static readonly bool[] ChineseThenEnglish = [true, false];

    /// <summary>The original JSON stays available after restoring pre-rename history.</summary>
    [Fact]
    public async Task CustomizedMergeRestoresLegacyReportAndCachedHistoryWithoutChangingRawEvidence()
    {
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel();
        string json = ReportJsonSamples.Succeeded(
            profileId: "nt51929-general-merge-logical-candidate", icId: "NT51929",
            modeId: "general-merge", experienceId: "general-merge");
        ReportHistoryMetadataSnapshot metadata = ReportHistoryMetadataSnapshot.Empty with
        {
            ExperienceId = "general-merge",
            ModeId = "general-merge",
            Context = "Merge / general-merge / NT51929",
            IssueCount = 0,
        };
        var saved = new ReportHistorySnapshot("legacy.json", json, "", metadata);
        _ = await shell.Reports.LoadReportHistoryAsync(
            _ => Task.FromResult<IReadOnlyList<ReportHistorySnapshot>>([saved]), TestContext.Current.CancellationToken);

        Assert.Equal("customized-merge", shell.Reports.LoadedReport.ExperienceId);
        Assert.Equal("customized-merge", shell.Reports.LoadedReport.ModeId);
        Assert.Equal("nt51929-customized-merge-logical-candidate", shell.Reports.LoadedReport.ProfileId);
        ReportHistoryEntryViewModel entry = Assert.Single(shell.Reports.ReportHistoryEntries);
        Assert.Equal("Customized Merge", entry.RunType);
        Assert.Contains("customized-merge", entry.Context, StringComparison.Ordinal);
        Assert.Equal(json, entry.ReportJson);
    }

    /// <summary>History types follow language changes even when the current error report has no JSON.</summary>
    [Fact]
    public async Task HistoryTypesRelocalizeWithoutCurrentReportJson()
    {
        using var uiThread = new UiThreadTestContext();
        await uiThread.InvokeAsync(async () =>
        {
            MainWindowViewModel shell = PresentationTestHost.CreateViewModel();
            System.Text.Json.Nodes.JsonNode root = System.Text.Json.Nodes.JsonNode.Parse(ReportJsonSamples.Succeeded())!;
            root["ExperienceId"] = "customized-merge";
            root["ModeId"] = "customized-merge";
            shell.Reports.LoadReportJson(root.ToJsonString(), "customized.json");
            shell.Reports.LoadReportError("unreadable.json", "load failure");
            ReportHistorySnapshot[] original = [.. shell.Reports.ExportReportHistory()];
            long bytes = shell.Reports.ReportHistoryTotalBytes;
            Assert.Empty(shell.Reports.LoadedReportJson);

            foreach (bool chinese in ChineseThenEnglish)
            {
                shell.SelectedLanguage = chinese ? "Traditional Chinese" : "English";
                await Assert.IsType<Task>(shell.Reports.RelocalizationTask, exactMatch: false);
                ReportHistoryEntryViewModel entry = Assert.Single(shell.Reports.RunReportEntries,
                    item => item.SourceName == "customized.json");
                Assert.Equal("Customized Merge", entry.RunType);
                Assert.Equal(chinese ? "載入失敗" : "Load failed",
                    Assert.Single(shell.Reports.RunReportEntries, item => item.SourceName == "unreadable.json").ResultLabel);
                Assert.Equal(original, shell.Reports.ExportReportHistory());
                Assert.Equal(bytes, shell.Reports.ReportHistoryTotalBytes);
                Assert.Empty(shell.Reports.LoadedReportJson);
            }
        });
    }

    /// <summary>A blocked build is recorded as having no artifact, not as a zero-byte output file.</summary>
    [Fact]
    public void ReportHistoryDistinguishesMissingOutputFromZeroByteArtifact()
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        viewModel.Reports.LoadReportJson(ReportJsonSamples.CtrlRamCommandIssue(), "blocked-report.json");

        ReportHistoryEntryViewModel entry = Assert.Single(viewModel.Reports.ReportHistoryEntries);
        Assert.Equal("No output generated", entry.Output);
        Assert.Equal("No output hash", entry.OutputHash);
    }

    /// <summary>Oversized history remains intact until its cleanup is confirmed.</summary>
    [Fact]
    public void ReportHistoryFlagsOversizedStorageForConfirmedCleanup()
    {
        string json = ReportJsonSamples.Succeeded();
        string paddedJson = json.Insert(json.LastIndexOf('}'), $",\"Padding\":\"{new string('A', 1024 * 1024)}\"");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        viewModel.Reports.LoadReportJson(paddedJson, "large-report.json");
        viewModel.Reports.ShowReportHistoryCommand.Execute(null);

        Assert.True(viewModel.Reports.IsReportHistoryViewOpen);
        Assert.True(viewModel.Reports.HasReportHistoryStorageWarning);
        Assert.Contains("MB", viewModel.Reports.ReportHistoryStorageSummary, StringComparison.Ordinal);
        Assert.Contains("Clear all", viewModel.Reports.ReportHistoryStorageWarning, StringComparison.Ordinal);

        viewModel.Reports.ClearReportHistoryCommand.Execute(null);

        Assert.True(viewModel.Reports.IsHistoryDeleteConfirmationOpen);
        Assert.True(viewModel.Reports.HasReportHistoryStorageWarning);
        _ = Assert.Single(viewModel.Reports.ExportReportHistory());
        viewModel.Reports.CancelReportHistoryDeletionCommand.Execute(null);
        Assert.False(viewModel.Reports.IsHistoryDeleteConfirmationOpen);
        Assert.True(viewModel.Reports.HasReportHistoryStorageWarning);
        _ = Assert.Single(viewModel.Reports.ExportReportHistory());
        viewModel.Reports.ClearReportHistoryCommand.Execute(null);
        viewModel.Reports.ConfirmReportHistoryDeletionCommand.Execute(null);

        Assert.False(viewModel.Reports.HasReportHistoryStorageWarning);
        Assert.Equal("0 B stored locally", viewModel.Reports.ReportHistoryStorageSummary);
        Assert.Empty(viewModel.Reports.ExportReportHistory());
    }

    /// <summary>Large local reports keep the newest review without allowing older history to exceed its byte budget.</summary>
    [Fact]
    public void ReportHistoryKeepsNewestEntryWithinStorageBudget()
    {
        int paddingLength = checked((int)(ReportPresentationViewModel.MaximumReportHistoryStorageBytes / 2) + 1024);
        string firstBase = ReportJsonSamples.Succeeded(runId: "first-large");
        string secondBase = ReportJsonSamples.Succeeded(runId: "second-large");
        string first = firstBase.Insert(
            firstBase.LastIndexOf('}'),
            $",\"Padding\":\"{new string('A', paddingLength)}\"");
        string second = secondBase.Insert(
            secondBase.LastIndexOf('}'),
            $",\"Padding\":\"{new string('B', paddingLength)}\"");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        viewModel.Reports.LoadReportJson(first, "first-large.json");
        viewModel.Reports.LoadReportJson(second, "second-large.json");

        ReportHistoryEntryViewModel entry = Assert.Single(viewModel.Reports.ReportHistoryEntries);
        Assert.Equal("second-large.json", entry.SourceName);
        Assert.Equal(second, entry.ReportJson);
    }

    /// <summary>Persistence and restore both budget UTF-8 payloads newest first.</summary>
    [Fact]
    public void ReportHistoryReloadKeepsNewestReportsWithinUtf8Budget()
    {
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-history-budget");
        string path = workspace.PathFor("report-history.v1.json");
        const int halfBudget = 8 * 1024 * 1024;
        static ReportHistorySnapshot CreateHalfBudgetSnapshot(string runId)
        {
            string artifact = $"C:/輸出/{runId}.bin";
            string json = ReportJsonSamples.Succeeded(runId: runId);
            json = json.Insert(json.LastIndexOf('}'), ",\"Padding\":\"\"");
            int bytes = halfBudget - Encoding.UTF8.GetByteCount(artifact) - Encoding.UTF8.GetByteCount(json);
            string padding = new string('界', bytes / 3) + new string('A', bytes % 3);
            return new($"{runId}.json", json.Insert(json.LastIndexOf('"'), padding), artifact);
        }

        ReportHistorySnapshot latest = CreateHalfBudgetSnapshot("latest");
        ReportHistorySnapshot previous = CreateHalfBudgetSnapshot("previous");
        ReportHistorySnapshot oldest = new("oldest.json", ReportJsonSamples.Succeeded(runId: "oldest"), string.Empty);
        ReportHistorySnapshot[] snapshots = [latest, previous, oldest];
        ReportHistoryTestStore.Save(path, snapshots);
        IReadOnlyList<ReportHistorySnapshot> stored = ReportHistoryTestStore.Load(path);
        string[] expectedOrder = [latest.SourceName, previous.SourceName];
        Assert.Equal(expectedOrder, stored.Select(snapshot => snapshot.SourceName));

        foreach (IReadOnlyList<ReportHistorySnapshot> input in new[] { stored, snapshots })
        {
            MainWindowViewModel shell = PresentationTestHost.CreateViewModel();
            LoadHistory(shell, input);

            Assert.Equal(expectedOrder, shell.Reports.ReportHistoryEntries.Select(entry => entry.SourceName));
            Assert.Equal(2L * halfBudget, shell.Reports.ReportHistoryTotalBytes);
            Assert.Equal("latest", shell.Reports.LoadedReport.RunId);
            Assert.Equal(latest.ReportJson, shell.Reports.LoadedReportJson);
            Assert.Equal(latest.OutputArtifactPath, shell.Reports.LoadedReport.OutputArtifactPath);
        }
    }

    /// <summary>Successful JSON projection supplies the history size without a second full JSON scan.</summary>
    [Fact]
    public void ReportHistoryReusesProjectedUtf8ByteCount()
    {
        string json = ReportJsonSamples.Succeeded(runId: "多位元組-report");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        viewModel.Reports.LoadReportJson(json, "report.json");

        long expected = Encoding.UTF8.GetByteCount(json);
        Assert.Equal(expected, viewModel.Reports.LoadedReport.ReportJsonUtf8ByteCount);
        Assert.Equal(expected, Assert.Single(viewModel.Reports.ReportHistoryEntries).StoredByteCount);
    }

    /// <summary>Verifies persisted report history snapshots restore report metadata and artifact path context.</summary>
    [Fact]
    public void ReportHistorySnapshotsRestoreAcrossViewModels()
    {
        string json = ReportJsonSamples.Succeeded(
            profileId: "nt51927-ctrlram-replace",
            modeId: "ctrlram-replace",
            experienceId: "ctrlram-replace",
            compositionKind: "Replace",
            runId: "persisted-build-run",
            startedAtUtc: "2026-07-01T00:05:00Z",
            outputFileName: "build.bin",
            outputSize: 32,
            committed: true,
            outputSha256: "0123456789abcdef012345");
        ReportHistorySnapshot snapshot = new(
            "build-report.json",
            json,
            "C:/nfc/output/build.bin");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        LoadHistory(viewModel, [snapshot]);

        Assert.True(viewModel.Reports.HasLoadedReport);
        Assert.True(viewModel.Reports.CanOpenReport);
        Assert.False(viewModel.Reports.HasReportToast);
        Assert.Equal("Open report", viewModel.Reports.ReportActionLabel);
        Assert.Equal("Succeeded", viewModel.Reports.ReportActionStatus);
        Assert.Equal("build-report.json", viewModel.Reports.LoadedReport.SourceName);
        Assert.True(viewModel.Reports.LoadedReport.HasOutputArtifactPath);
        Assert.Equal("C:/nfc/output/build.bin", viewModel.Reports.LoadedReport.OutputArtifactPath);
        Assert.Equal("C:/nfc/output/build.bin", Assert.Single(viewModel.Reports.ReportHistoryEntries).ArtifactPath);

        IReadOnlyList<ReportHistorySnapshot> exported = viewModel.Reports.ExportReportHistory();
        ReportHistorySnapshot exportedSnapshot = Assert.Single(exported);
        Assert.Equal("build-report.json", exportedSnapshot.SourceName);
        Assert.Equal(json, exportedSnapshot.ReportJson);
        Assert.Equal("C:/nfc/output/build.bin", exportedSnapshot.OutputArtifactPath);
        Assert.Equal("nt51927-ctrlram-replace (NT51927)", exportedSnapshot.Metadata.Title);
        Assert.Equal("Succeeded", exportedSnapshot.Metadata.Status);
        Assert.Equal("Replace / ctrlram-replace / NT51927", exportedSnapshot.Metadata.Context);
        Assert.Equal("0123456789abcdef...", exportedSnapshot.Metadata.OutputHash);
        Assert.Equal("persisted-build-run", exportedSnapshot.Metadata.RunId);
        Assert.Equal("0 inputs / 0 steps / 0 mutations", exportedSnapshot.Metadata.EvidenceSummary);

        MainWindowViewModel restoredViewModel = PresentationTestHost.CreateViewModel();
        LoadHistory(restoredViewModel, exported);

        Assert.Equal("nt51927-ctrlram-replace (NT51927)", restoredViewModel.Reports.LoadedReport.Title);
        Assert.Equal("C:/nfc/output/build.bin", restoredViewModel.Reports.LoadedReport.OutputArtifactPath);
        Assert.Equal(1, restoredViewModel.Reports.ReportHistoryCount);
    }

    /// <summary>A slow startup history load cannot replace a report published by a newer UI action.</summary>
    [Fact]
    public async Task DeferredReportHistoryLoadRejectsStalePublication()
    {
        string startupJson = ReportJsonSamples.Succeeded(runId: "startup-history-run");
        string userJson = ReportJsonSamples.Succeeded(runId: "newer-user-run");
        var pending = new TaskCompletionSource<IReadOnlyList<ReportHistorySnapshot>>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        Task<ReportPublicationResult> load = viewModel.Reports.LoadReportHistoryAsync(
            _ => pending.Task,
            CancellationToken.None);
        viewModel.Reports.LoadReportJson(userJson, "user-report.json");
        pending.SetResult([new ReportHistorySnapshot("startup.json", startupJson, string.Empty)]);

        Assert.Equal(ReportPublicationOutcome.Superseded, (await load).Outcome);
        Assert.Equal("newer-user-run", viewModel.Reports.LoadedReport.RunId);
        Assert.Equal(userJson, viewModel.Reports.LoadedReportJson);
        Assert.Equal("user-report.json", Assert.Single(viewModel.Reports.ReportHistoryEntries).SourceName);

        using var session = new ShellPreloadSession(
            static _ => { },
            ShellTextResources.For(ShellLanguage.English));
        session.AdoptReadyCatalog();
        await session.RunOptionalStagesAsync(
            new(
                static () => { },
                token => Task.Run(() => MainWindow.RequireStartupPublication(new(
                    ReportPublicationOutcome.Superseded)), token),
                null,
                static _ => Task.CompletedTask,
                static (progress, _, _) =>
                {
                    progress(1, 1);
                    return Task.CompletedTask;
                }),
            TestContext.Current.CancellationToken);
        Assert.Equal(ShellPreloadStageState.Cancelled,
            session.Stage(ShellPreloadSession.HistoryStageId).State);
    }

    /// <summary>The production startup path publishes the same latest report and compact history semantics.</summary>
    [Fact]
    public async Task DeferredReportHistoryLoadPublishesPreparedState()
    {
        string startupJson = ReportJsonSamples.Succeeded(runId: "prepared-startup-run");
        var snapshot = new ReportHistorySnapshot(
            "prepared-startup.json",
            startupJson,
            "C:/output/prepared.bin");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.Reports.ReportHistoryEntries.CollectionChanged +=
            static (_, _) => throw new InvalidOperationException("History observer failed.");
        viewModel.Reports.PropertyChanged +=
            static (_, _) => throw new InvalidOperationException("Report observer failed.");

        ReportPublicationResult result = await viewModel.Reports.LoadReportHistoryAsync(
            _ => Task.FromResult<IReadOnlyList<ReportHistorySnapshot>>([snapshot]),
            CancellationToken.None);

        Assert.Equal(ReportPublicationOutcome.Published, result.Outcome);
        Assert.Equal("prepared-startup-run", viewModel.Reports.LoadedReport.RunId);
        Assert.Equal(startupJson, viewModel.Reports.LoadedReportJson);
        ReportHistoryEntryViewModel entry = Assert.Single(viewModel.Reports.ReportHistoryEntries);
        Assert.Equal("prepared-startup.json", entry.SourceName);
        Assert.NotEqual(ReportHistoryMetadataSnapshot.Empty, entry.ToSnapshot().Metadata);
    }

    /// <summary>Closing or cancelling startup prevents a pending history worker from publishing partial state.</summary>
    [Fact]
    public async Task DeferredReportHistoryCancellationPublishesNothing()
    {
        string startupJson = ReportJsonSamples.Succeeded(runId: "cancelled-startup-run");
        var pending = new TaskCompletionSource<IReadOnlyList<ReportHistorySnapshot>>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var cancellation = new CancellationTokenSource();
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        Task<ReportPublicationResult> load = viewModel.Reports.LoadReportHistoryAsync(
            _ => pending.Task,
            cancellation.Token);
        cancellation.Cancel();
        pending.SetResult([new ReportHistorySnapshot("cancelled.json", startupJson, string.Empty)]);

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => load);
        Assert.Empty(viewModel.Reports.ReportHistoryEntries);
        Assert.False(viewModel.Reports.HasLoadedReport);
        Assert.Equal(string.Empty, viewModel.Reports.LoadedReportJson);
    }

    /// <summary>A slow explicit startup report cannot replace a report published by a newer UI action.</summary>
    [Fact]
    public async Task DeferredReportSourceLoadRejectsStalePublication()
    {
        string startupJson = ReportJsonSamples.Succeeded(runId: "startup-explicit-run");
        string userJson = ReportJsonSamples.Succeeded(runId: "newer-explicit-user-run");
        var pending = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        Task<ReportPublicationResult> load = viewModel.Reports.LoadReportFileAsync(
            async _ => CreateFileSnapshot(await pending.Task),
            "startup-report.json",
            CancellationToken.None);
        viewModel.Reports.LoadReportJson(userJson, "user-report.json");
        pending.SetResult(startupJson);

        Assert.Equal(ReportPublicationOutcome.Superseded, (await load).Outcome);
        Assert.Equal("newer-explicit-user-run", viewModel.Reports.LoadedReport.RunId);
        Assert.Equal(userJson, viewModel.Reports.LoadedReportJson);
        Assert.Equal("user-report.json", Assert.Single(viewModel.Reports.ReportHistoryEntries).SourceName);

        using var session = new ShellPreloadSession(
            static _ => { },
            ShellTextResources.For(ShellLanguage.English),
            includeStartupReport: true);
        session.AdoptReadyCatalog();
        await session.RunOptionalStagesAsync(
            new(
                static () => { },
                static _ => Task.CompletedTask,
                static (_, token) => Task.Run(() => MainWindow.RequireStartupPublication(new(
                    ReportPublicationOutcome.Superseded)), token),
                static _ => Task.CompletedTask,
                static (progress, _, _) =>
                {
                    progress(1, 1);
                    return Task.CompletedTask;
                }),
            TestContext.Current.CancellationToken);
        Assert.Equal(ShellPreloadStageState.Cancelled,
            session.Stage(ShellPreloadSession.ReportStageId).State);
    }

    /// <summary>The production startup source path projects and publishes a current report normally.</summary>
    [Fact]
    public async Task DeferredReportSourceLoadPublishesCurrentReport()
    {
        string startupJson = ReportJsonSamples.Succeeded(runId: "current-explicit-startup-run");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        ReportPublicationResult result = await viewModel.Reports.LoadReportFileAsync(
            _ => ValueTask.FromResult(CreateFileSnapshot(startupJson)),
            "current-startup.json",
            CancellationToken.None);

        Assert.Equal(ReportPublicationOutcome.Published, result.Outcome);
        Assert.Equal("current-explicit-startup-run", viewModel.Reports.LoadedReport.RunId);
        Assert.Equal(startupJson, viewModel.Reports.LoadedReportJson);
        Assert.Equal("current-startup.json", Assert.Single(viewModel.Reports.ReportHistoryEntries).SourceName);
    }

    /// <summary>Source and parse failures report diagnostics without mutating report publication or history.</summary>
    [Fact]
    public async Task DeferredReportFailuresDoNotMutateReportState()
    {
        MainWindowViewModel sourceFailure = PresentationTestHost.CreateViewModel();

        ReportPublicationResult sourceResult = await sourceFailure.Reports.LoadReportFileAsync(
            _ => ValueTask.FromException<string>(
                new LocalFileReadException("startup storage unavailable")),
            "missing-startup.json",
            CancellationToken.None);

        Assert.Equal(ReportPublicationOutcome.Failed, sourceResult.Outcome);
        Assert.Equal("startup storage unavailable", sourceResult.Diagnostic);
        Assert.False(sourceFailure.Reports.HasLoadedReport);
        // The toast gives the retry action; the original reason stays readable in the report list details.
        Assert.Equal(sourceFailure.Text.Format("ReportLoadFailedSourceToast", "missing-startup.json"), sourceFailure.Reports.ReportToastText);
        Assert.Equal("startup storage unavailable", sourceFailure.Reports.ReportLoadFailureReason);
        Assert.Equal(string.Empty, sourceFailure.Reports.LoadedReportJson);
        Assert.Empty(sourceFailure.Reports.ReportHistoryEntries);

        MainWindowViewModel parseFailure = PresentationTestHost.CreateViewModel();
        ReportPublicationResult parseResult = await parseFailure.Reports.LoadReportFileAsync(
            _ => ValueTask.FromResult("{not-json"),
            "malformed-startup.json",
            CancellationToken.None);

        Assert.Equal(ReportPublicationOutcome.Failed, parseResult.Outcome);
        Assert.False(parseFailure.Reports.HasLoadedReport);
        Assert.NotEmpty(parseFailure.Reports.ReportToastText);
        Assert.Equal(string.Empty, parseFailure.Reports.LoadedReportJson);
        Assert.Empty(parseFailure.Reports.ReportHistoryEntries);
    }

    /// <summary>Verifies local report history persistence round-trips and fails closed for bad JSON.</summary>
    [Fact]
    public void ReportHistoryFileStoreRoundTripsSnapshots()
    {
        string json = ReportJsonSamples.Succeeded(
            runId: "persisted-preview-run",
            outputSize: 16,
            outputSha256: "abcdef0123456789abcdef");
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-report-history");
        string historyPath = workspace.PathFor(Path.Combine("state", "report-history.v1.json"));
        var metadata = new ReportHistoryMetadataSnapshot(
            "nt51927-standard-merge-gen-flash (NT51927)",
            "Succeeded",
            "Merge / standard-merge / NT51927",
            "preview.bin / 16 bytes",
            "abcdef0123456789...",
            "No external command",
            "No issue",
            "0 inputs / 0 steps / 0 mutations",
            "persisted-preview-run",
            "2026-07-01T00:00:00Z",
            "NT51927",
            "standard-merge",
            "standard-merge",
            "Merge");
        ReportHistorySnapshot snapshot = new(
            "preview-report.json",
            json,
            "C:/nfc/output/preview.bin",
            metadata);

        ReportHistoryTestStore.Save(historyPath, [snapshot]);

        IReadOnlyList<ReportHistorySnapshot> loaded = ReportHistoryTestStore.Load(historyPath);
        ReportHistorySnapshot loadedSnapshot = Assert.Single(loaded);
        Assert.Equal("preview-report.json", loadedSnapshot.SourceName);
        Assert.Equal(json, loadedSnapshot.ReportJson);
        Assert.Equal("C:/nfc/output/preview.bin", loadedSnapshot.OutputArtifactPath);
        Assert.Equal(metadata, loadedSnapshot.Metadata);

        string legacyJson = $$"""
            {
              "SchemaVersion": 1,
              "Entries": [
                {
                  "SourceName": "legacy-report.json",
                  "ReportJson": {{JsonSerializer.Serialize(json)}},
                  "OutputArtifactPath": ""
                }
              ]
            }
            """;
        File.WriteAllText(historyPath, legacyJson);

        ReportHistorySnapshot legacySnapshot = Assert.Single(ReportHistoryTestStore.Load(historyPath));
        Assert.Equal("legacy-report.json", legacySnapshot.SourceName);
        Assert.Equal(ReportHistoryMetadataSnapshot.Empty, legacySnapshot.Metadata);

        File.WriteAllText(historyPath, "{not valid json");

        Assert.Empty(ReportHistoryTestStore.Load(historyPath));
    }

    /// <summary>Metadata-backed history stays compact and materializes only the entry opened for review.</summary>
    [Fact]
    public async Task ReportHistoryDefersOlderReviewMaterialization()
    {
        string latestJson = ReportJsonSamples.Succeeded(runId: "latest-run");
        string deferredJson = ReportJsonSamples.CtrlRamWarning(runId: "deferred-run");
        ReportHistoryMetadataSnapshot latestMetadata = ReportHistoryMetadataSnapshot.Empty with
        {
            Title = "Latest report",
            Status = "Succeeded",
            RunId = "latest-run",
        };
        ReportHistoryMetadataSnapshot deferredMetadata = ReportHistoryMetadataSnapshot.Empty with
        {
            Title = "Deferred report",
            Status = "Stored",
            RunId = "deferred-run",
        };
        ReportHistorySnapshot latest = new("latest.json", latestJson, string.Empty, latestMetadata);
        ReportHistorySnapshot deferred = new("deferred.json", deferredJson, "C:/output/deferred.bin", deferredMetadata);
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        LoadHistory(viewModel, [latest, deferred]);

        Assert.Equal(2, viewModel.Reports.ReportHistoryCount);
        Assert.Equal("latest-run", viewModel.Reports.LoadedReport.RunId);
        Assert.True(viewModel.Reports.ReportHistoryEntries[0].IsSuccess);
        ReportHistoryEntryViewModel deferredEntry = viewModel.Reports.ReportHistoryEntries[1];
        Assert.Equal("Deferred report", deferredEntry.Title);
        Assert.True(deferredEntry.IsWarning);
        Assert.Equal("1", deferredEntry.Issues);
        Assert.Equal(
            Encoding.UTF8.GetByteCount(deferredJson) + Encoding.UTF8.GetByteCount(deferred.OutputArtifactPath),
            deferredEntry.StoredByteCount);
        Assert.Same(deferred, deferredEntry.ToSnapshot());

        await viewModel.Reports.OpenReportHistoryEntryAsyncCommand.ExecuteAsync(deferredEntry);

        Assert.Equal(deferredJson, viewModel.Reports.LoadedReportJson);
        Assert.Equal("deferred-run", viewModel.Reports.LoadedReport.RunId);
        Assert.True(viewModel.Reports.LoadedReport.HasWarnings);
        Assert.NotEqual(deferredEntry.Title, viewModel.Reports.LoadedReport.Title);
        Assert.Equal(2, viewModel.Reports.ReportHistoryCount);
    }

    /// <summary>Stored success cannot keep an unreadable older report in the list.</summary>
    [Fact]
    public void ReportHistoryReloadSkipsUnreadableOlderSuccess()
    {
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-history-damaged");
        string path = workspace.PathFor("report-history.v1.json");
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel();
        shell.Reports.LoadReportJson(ReportJsonSamples.Succeeded(runId: "older"), "older.json");
        ReportHistorySnapshot older = Assert.Single(shell.Reports.ExportReportHistory());
        Assert.Equal("Succeeded", older.Metadata.Status);
        ReportHistorySnapshot damaged = new(older.SourceName, "[]", older.OutputArtifactPath, older.Metadata);
        ReportHistorySnapshot latest = new("latest.json", ReportJsonSamples.Succeeded(runId: "latest"), string.Empty);
        ReportHistoryTestStore.Save(path, [latest, damaged]);
        IReadOnlyList<ReportHistorySnapshot> stored = ReportHistoryTestStore.Load(path);
        Assert.Equal(older.Metadata, stored[1].Metadata);

        LoadHistory(shell, stored);

        Assert.Equal(latest.SourceName, Assert.Single(shell.Reports.ReportHistoryEntries).SourceName);
        Assert.Equal(latest.ReportJson, shell.Reports.LoadedReportJson);

        LoadHistory(shell, [stored[1]]);

        Assert.Equal(older.SourceName, Assert.Single(shell.Reports.ReportHistoryEntries).SourceName);
        Assert.Equal(shell.Text.Get("ReportLoadError"), shell.Reports.LoadedReport.Status);
        Assert.Equal(damaged.ReportJson, shell.Reports.LoadedReportJson);
    }

    /// <summary>A metadata-backed invalid latest report becomes a readable error instead of breaking restore.</summary>
    [Fact]
    public void ReportHistoryInvalidLatestShapeDegradesToError()
    {
        ReportHistoryMetadataSnapshot metadata = ReportHistoryMetadataSnapshot.Empty with
        {
            Title = "Invalid latest report",
            Status = "Stored",
        };
        ReportHistorySnapshot invalid = new("invalid-latest.json", "[]", string.Empty, metadata);
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        LoadHistory(viewModel, [invalid]);

        Assert.Equal(1, viewModel.Reports.ReportHistoryCount);
        Assert.Equal(viewModel.Text.Get("ReportLoadError"), viewModel.Reports.LoadedReport.Status);
        Assert.True(viewModel.Reports.LoadedReport.HasPrimaryIssue);
        Assert.Equal("[]", viewModel.Reports.LoadedReportJson);
    }

    /// <summary>A metadata-backed entry with malformed raw JSON is excluded during restore.</summary>
    [Fact]
    public void ReportHistoryMalformedMetadataBackedJsonIsExcluded()
    {
        ReportHistoryMetadataSnapshot metadata = ReportHistoryMetadataSnapshot.Empty with
        {
            Title = "Malformed report",
            Status = "Stored",
        };
        ReportHistorySnapshot malformed = new("malformed.json", "{not json", string.Empty, metadata);
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        LoadHistory(viewModel, [malformed]);

        Assert.Empty(viewModel.Reports.ReportHistoryEntries);
        Assert.False(viewModel.Reports.HasLoadedReport);
        Assert.Equal(string.Empty, viewModel.Reports.LoadedReportJson);
    }

    /// <summary>Unreadable nested rows retain raw evidence with Unknown rather than a fabricated parse issue.</summary>
    [Fact]
    public async Task ReportHistoryInvalidDeferredShapeDegradesOnOpen()
    {
        string latestJson = ReportJsonSamples.Succeeded(runId: "latest-safe-run");
        ReportHistoryMetadataSnapshot latestMetadata = ReportHistoryMetadataSnapshot.Empty with
        {
            Title = "Latest safe report",
            Status = "Succeeded",
        };
        ReportHistoryMetadataSnapshot invalidMetadata = ReportHistoryMetadataSnapshot.Empty with
        {
            Title = "Invalid deferred report",
            Status = "Stored",
        };
        ReportHistorySnapshot latest = new("latest-safe.json", latestJson, string.Empty, latestMetadata);
        ReportHistorySnapshot invalid = new(
            "invalid-deferred.json",
            /*lang=json,strict*/ "{\"Operations\":[0]}",
            string.Empty,
            invalidMetadata);
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();

        LoadHistory(viewModel, [latest, invalid]);

        Assert.Equal("latest-safe-run", viewModel.Reports.LoadedReport.RunId);
        ReportHistoryEntryViewModel invalidEntry = viewModel.Reports.ReportHistoryEntries[1];

        await viewModel.Reports.OpenReportHistoryEntryAsyncCommand.ExecuteAsync(invalidEntry);

        Assert.Equal("Unknown", viewModel.Reports.LoadedReport.Status);
        Assert.True(viewModel.Reports.LoadedReport.IsOutcomeUnknown);
        Assert.False(viewModel.Reports.LoadedReport.HasPrimaryIssue);
        Assert.Equal(invalid.ReportJson, viewModel.Reports.LoadedReportJson);
        Assert.Equal(2, viewModel.Reports.ReportHistoryCount);
    }

    private static string CreateFileSnapshot(string json)
    {
        return json;
    }

    private static void LoadHistory(
        MainWindowViewModel viewModel,
        IReadOnlyList<ReportHistorySnapshot> snapshots)
    {
        _ = viewModel.Reports.LoadReportHistoryAsync(
                _ => Task.FromResult(snapshots),
                CancellationToken.None)
            .GetAwaiter()
            .GetResult();
    }
}
