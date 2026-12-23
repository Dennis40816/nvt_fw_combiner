using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.UiSmoke.Tests.ReportControlTestHost;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>A launch whose inputs cannot be applied keeps the stored report history.</summary>
public sealed class StartupInputFailureHistoryTests
{
    /// <summary>A full stored history survives startup and the launch failure is shown.</summary>
    /// <param name="historyLoadSuperseded">A newer report action, such as the file picker, wins over the history load.</param>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedStartupInputsKeepStoredHistoryAndShowTheFailure(bool historyLoadSuperseded)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        using var workspace = TempWorkspace.Create("startup-input-failure-history");
        ReportPresentationViewModel? reports = null;
        PresentationHostServices services = await CreateServicesAsync(workspace, beforeHistoryRead: () =>
        {
            if (historyLoadSuperseded)
            {
                _ = reports?.BeginReportProjection();
            }
        });
        string historyPath = ReportHistoryFileStore.PathIn(services.LocalStateDirectory);
        // Twelve entries fill the history: one more entry would drop a stored report.
        string[] names = [.. Enumerable.Range(0, 12).Select(index => $"previous-{index}.json")];
        await ReportHistoryFileStore.SaveAsync(services.LocalFiles, historyPath,
            names.Select(name => new ReportHistorySnapshot(name, ReportJsonSamples.Succeeded(runId: name), string.Empty)),
            cancellationToken);
        UiLaunchOptions options = UiLaunchOptions.Parse(["--workflow", "standard-merge", "--ic", "NT00000",
            "--ic-num", "single", "--dp", workspace.PathFor("dp.bin"), "--tp", workspace.PathFor("tp.bin")]);
        Assert.True(options.HasStartupInputs);
        using var window = new MainWindow(options, StartupTraceSession.Disabled, services,
            ShellPreferenceSnapshot.Default);
        reports = Assert.IsType<MainWindowViewModel>(window.DataContext).Reports;
        window.Show();
        try
        {
            await window.StartupWork.WaitAsync(TimeSpan.FromSeconds(60), cancellationToken);
            Dispatcher.UIThread.RunJobs();
        }
        finally { await CloseAndFlushAsync(window); }

        (IReadOnlyList<ReportHistorySnapshot> stored, string? readError) =
            await ReportHistoryFileStore.LoadAsync(services.LocalFiles, historyPath, cancellationToken);
        Assert.Null(readError);
        Assert.Equal(names, stored.Select(entry => entry.SourceName));
        // The failure is not a history entry. A superseded load leaves the list unloaded.
        Assert.Equal(historyLoadSuperseded ? 0 : names.Length, reports.ReportHistoryCount);
        Assert.Contains("NT00000",
            historyLoadSuperseded ? reports.ReportLoadFailureReason : reports.LoadedReport.PrimaryIssue?.CodeBlock,
            StringComparison.Ordinal);
    }
}
