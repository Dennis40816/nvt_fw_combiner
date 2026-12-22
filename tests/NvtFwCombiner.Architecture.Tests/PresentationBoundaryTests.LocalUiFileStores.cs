namespace NvtFwCombiner.Architecture.Tests;

public sealed partial class PresentationBoundaryTests
{
    /// <summary>Verifies local UI state and report inputs share one bounded platform file adapter.</summary>
    [Fact]
    public void LocalUiFileStoresShareOneBoundedPlatformAdapter()
    {
        string adapter = ReadText("src/NvtFwCombiner.Infrastructure/Files/LocalFileStore.cs");
        string mainWindow = ReadText("src/NvtFwCombiner.Presentation.Avalonia/MainWindow.axaml.cs");
        string startupFactory = ReadText(
            "src/NvtFwCombiner.Presentation.Avalonia/MainWindow.StartupFactory.cs");
        string reportInput = ReadText("src/NvtFwCombiner.Presentation.Avalonia/MainWindow.Report.cs");
        string history = ReadText("src/NvtFwCombiner.Presentation.Avalonia/ReportHistoryFileStore.cs");
        string historyProjection = ReadText(
            "src/NvtFwCombiner.Presentation.Avalonia/ViewModels/ReportPresentationViewModel.History.cs");
        string bootstrap = ReadText("src/NvtFwCombiner.Bootstrap/CompositionHostServices.cs");
        string construction = ReadText(
            "src/NvtFwCombiner.Presentation.Avalonia/ViewModels/MainWindowViewModel.Construction.cs");
        string settings = ReadText(
            "src/NvtFwCombiner.Presentation.Avalonia/ViewModels/MainWindowViewModel.Settings.cs");
        string context = ReadText(
            "src/NvtFwCombiner.Presentation.Avalonia/ViewModels/MainWindowViewModel.Context.cs");
        string navigation = ReadText(
            "src/NvtFwCombiner.Presentation.Avalonia/ViewModels/MainWindowViewModel.Navigation.cs");
        string stores = history +
            ReadText("src/NvtFwCombiner.Presentation.Avalonia/ShellPreferenceFileStore.cs");

        AssertContainsAll(bootstrap, "LocalFiles = localFiles ?? new LocalFileStore();",
            "public static ILocalFileStore CreateLocalFileStore()");
        AssertContainsAll(adapter, "FileShare.Read | FileShare.Delete",
            "using Nvt.Core.IO;", "using AtomicFileWriteScope writeScope = AtomicFileWriteScope.Open(fullPath)",
            "writeScope.WriteAsync(bytes, cancellationToken)",
            "writeScope.WriteAsync(bytes, overwrite: options.Mode == LocalFileWriteMode.ReplaceExisting,");
        AssertContainsAll(reportInput, "MaximumStandaloneReportBytes = 10L * 1024 * 1024");
        AssertDoesNotContainAny(reportInput, "File.ReadAllText", "ReadToEndAsync", "Task.Run");
        AssertContainsAll(history, "MaximumHistoryFileBytes = 64L * 1024 * 1024",
            "ReportPresentationViewModel.TryRetainHistoryBytes", "EntryTooLargeToPersist",
            "OmitDerivableReportHistoryMetadata", "RemoveAt(retained.Count - 1)");
        AssertContainsAll(historyProjection, "MaximumReportHistoryStorageBytes = 16L * 1024 * 1024",
            "TryRetainHistoryBytes(ref retainedBytes", "CreateReportHistorySnapshot(report, snapshot.ReportJson).Metadata == snapshot.Metadata");
        AssertContainsAll(stores, "internal const long MaximumPreferencesFileBytes = 64L * 1024;",
            "MaximumPreferencesFileBytes,");
        AssertDoesNotContainAny(stores, "File.", "JsonSerializerOptions");
        AssertDoesNotContainAny(ReadPresentationSources(), "DllImport(", "LibraryImport(");
        AssertContainsAll(stores, "using static Nvt.Core.Persistence.LocalJsonDocument;",
            "DeserializeAsync<", "CreateOptions()");
        AssertContainsAll(mainWindow, "_reportHistoryPersistence.Queue", "_shellPreferencePersistence.Queue",
            "e.Cancel = true", "IsEnabled = false", "CloseAttempt = RunCloseAttemptAsync();");
        string lifetime = ReadText(
            "src/NvtFwCombiner.Presentation.Avalonia/MainWindow.Lifetime.cs");
        AssertContainsAll(lifetime, "viewModel.RunSession.CancelActiveRun();",
            "viewModel.RunSession.RevokeActiveRun();", "Task.WhenAll(",
            "WaitWithinCloseDeadlineAsync(work)", "WaitWithinCloseDeadlineAsync(completion)",
            "_reportHistoryPersistence.CompleteAsync()",
            "_shellPreferencePersistence.CompleteAsync()");
        AssertContainsAll(lifetime, "CloseDeadlineFactory(TimeSpan.FromSeconds(5))",
            "Task.WhenAny(work, CloseDeadlineFactory");
        Assert.True(lifetime.IndexOf("_preloadSession.StopAcceptingAndRevoke();", StringComparison.Ordinal) <
            lifetime.IndexOf("WaitWithinCloseDeadlineAsync(work)", StringComparison.Ordinal));
        Assert.True(lifetime.IndexOf("WaitWithinCloseDeadlineAsync(work)", StringComparison.Ordinal) <
            lifetime.IndexOf("_reportHistoryPersistence.CompleteAsync()", StringComparison.Ordinal));
        AssertDoesNotContainAny(mainWindow, "ShellPreferenceFileStore.LoadInto(viewModel)",
            "ReportHistoryFileStore.Save(viewModel)", "ShellPreferenceFileStore.Save(viewModel)");
        AssertContainsAll(startupFactory,
            "ShellTextResources.LanguageFromPreference(startupPreferences.Language)");
        AssertContainsAll(construction, "private readonly bool _isInitializing = true;",
            "_isInitializing = false;");
        AssertDoesNotContainAny(construction, "RefreshContextState();", "RefreshSettingsState();");
        AssertContainsAll(navigation, "_deferredState.EnsureSettings(RefreshSettingsState)");
        AssertContainsAll(context, "WorkflowSession.EnsureWorkflowLoaded()");
        AssertContainsAll(settings, "if (!_isInitializing)");
        AssertContainsAll(mainWindow, "using Nvt.Core.Persistence;",
            "LatestSnapshotPersistenceCoordinator<IReadOnlyList<ReportHistorySnapshot>>",
            "LatestSnapshotPersistenceCoordinator<ShellPreferenceSnapshot>");
    }
}
