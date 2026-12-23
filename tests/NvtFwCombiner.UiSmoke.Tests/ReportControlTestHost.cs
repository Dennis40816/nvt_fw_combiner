using Avalonia.Controls;
using Avalonia.Threading;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Real Report window lifecycle with isolated local state for control regressions.</summary>
internal static class ReportControlTestHost
{
    internal static async Task AwaitHistoryReadyAsync(MainWindow window)
    {
        // Wait for the real startup restore before seeding or clicking through its blocking overlay.
        ShellPreloadSession session = Assert.IsType<ShellPreloadSession>(window.FindControl<Border>("OptionalPreloadStatusHost")!.DataContext);
        TaskCompletionSource restored = new(TaskCreationOptions.RunContinuationsAsynchronously);
        void Observe(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
        {
            if (session.Stage(ShellPreloadSession.HistoryStageId).State is
                ShellPreloadStageState.Succeeded or ShellPreloadStageState.Failed or ShellPreloadStageState.Cancelled)
            {
                _ = restored.TrySetResult();
            }
        }
        session.PropertyChanged += Observe;
        try
        {
            Observe(null, new(null));
            // History settles inside StartupWork. Startup that ends first (for example after a failed catalog)
            // can no longer restore history, so the assertion below fails at once with the stage state.
            // The time limit only stops a hung startup. Each window starts on the one headless UI thread
            // that all running tests share, so under machine load this takes longer than 10 seconds.
            _ = await Task.WhenAny(restored.Task, window.StartupWork)
                .WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);
            Assert.Equal(ShellPreloadStageState.Succeeded, session.Stage(ShellPreloadSession.HistoryStageId).State);
            Dispatcher.UIThread.RunJobs();
            Assert.False(window.FindControl<ContentControl>("CatalogLoadingSurfaceHost")!.IsVisible);
        }
        finally
        {
            session.PropertyChanged -= Observe;
        }
    }

    internal static async Task CloseAndFlushAsync(Window window)
    {
        TaskCompletionSource closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        window.Closed += (_, _) => closed.TrySetResult();
        window.Close();
        if (window.DataContext is MainWindowViewModel shell && shell.Navigation.IsExitConfirmationOpen)
        {
            shell.Navigation.ConfirmNavigationAndClearCommand.Execute(null);
        }
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    internal static async Task<PresentationHostServices> CreateServicesAsync(
        TempWorkspace workspace, IFileRevealService? fileReveal = null,
        CompositionHostServices? compositionHost = null, string? writableFile = null,
        Action? beforeHistoryRead = null)
    {
        // Report and preference writes stay confined to the selected host's isolated local-state directory.
        // A test that saves a document names that one file in writableFile.
        PresentationHostServices services = await Task.Run(
            () => compositionHost is null
                ? PresentationTestHost.CreateServices("ui-smoke", static authoring => authoring, workspace.Root)
                : PresentationTestHost.CreateServices("ui-smoke", compositionHost, static authoring => authoring),
            TestContext.Current.CancellationToken);
        return new(services.Composition, fileReveal ?? services.FileReveal, services.SupportMatrix,
            services.SystemInformation, services.SystemDiagnosticsExporter, services.RawBinaryEditorFileSessions,
            services.CanonicalCatalogLoader, services.ExternalEnvironmentLoader,
            new ReportStateOnlyFiles(services.LocalFiles, services.LocalStateDirectory, writableFile, beforeHistoryRead),
            services.LocalStateDirectory);
    }

    private sealed class ReportStateOnlyFiles(ILocalFileStore inner, string localStateDirectory, string? writableFile,
        Action? beforeHistoryRead) : ILocalFileStore
    {
        private string Admit(string path)
        {
            // Fail closed: these UI tests may touch only their own Report/preferences state.
            Assert.True(path == ReportHistoryFileStore.PathIn(localStateDirectory) ||
                path == ShellPreferenceFileStore.PathIn(localStateDirectory) || path == writableFile);
            return path;
        }

        public ValueTask<T> ReadAsync<T>(string path, long maximumBytes, Func<Stream, CancellationToken, ValueTask<T>> project, CancellationToken cancellationToken)
        {
            if (path == ReportHistoryFileStore.PathIn(localStateDirectory))
            {
                beforeHistoryRead?.Invoke();
            }

            return inner.ReadAsync(Admit(path), maximumBytes, project, cancellationToken);
        }

        public ValueTask<string> ReadTextAsync(string path, long maximumBytes, CancellationToken cancellationToken, Action<LocalFileReadProgress>? progress = null)
        {
            return inner.ReadTextAsync(Admit(path), maximumBytes, cancellationToken, progress);
        }

        public ValueTask<string> ReadTextAsync(Func<CancellationToken, ValueTask<Stream>> openReadAsync, long maximumBytes, CancellationToken cancellationToken)
        {
            return inner.ReadTextAsync(openReadAsync, maximumBytes, cancellationToken);
        }

        public ValueTask WriteAsync(string path, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
        {
            return inner.WriteAsync(Admit(path), bytes, cancellationToken);
        }

        public ValueTask<LocalFileDestinationInfo> InspectDestinationAsync(string path, CancellationToken cancellationToken)
        {
            return inner.InspectDestinationAsync(Admit(path), cancellationToken);
        }

        public ValueTask WriteAsync(string path, ReadOnlyMemory<byte> bytes,
            LocalFileWriteOptions options, CancellationToken cancellationToken)
        {
            return options.RequireExistingParent ? inner.WriteAsync(Admit(path), bytes, options, cancellationToken)
                : WriteAsync(path, bytes, options.Mode, cancellationToken);
        }

        public ValueTask<bool> RefersToSameFileAsync(string first, string second, CancellationToken cancellationToken)
        {
            return inner.RefersToSameFileAsync(Admit(first), Admit(second), cancellationToken);
        }

        public ValueTask WriteAsync(string path, ReadOnlyMemory<byte> bytes,
            LocalFileWriteMode mode, CancellationToken cancellationToken)
        {
            return mode == LocalFileWriteMode.ReplaceExisting ? WriteAsync(path, bytes, cancellationToken)
                : inner.WriteAsync(Admit(path), bytes, mode, cancellationToken);
        }
    }
}
