using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.UiSmoke.Tests.ReportControlTestHost;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>A launch whose inputs cannot be applied keeps the stored report history.</summary>
public sealed class StartupInputFailureHistoryTests
{
    /// <summary>With no history to open, the visible toast names the rejected argument and all valid replacements.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task EmptyHistoryShowsRejectedAbMergeChoiceInToast(bool rejectNumber, bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-startup-choice");
        string ic = rejectNumber ? "NT51929" : "NT99999";
        string number = rejectNumber ? IcNumberSelectionTokens.Cascade : IcNumberSelectionTokens.SingleChip;
        UiLaunchOptions options = UiLaunchOptions.Parse(["--workflow", ExperienceIds.AbMerge, "--ic", ic,
            "--ic-num", number, "--dp", workspace.PathFor("dp.bin"), "--tp-a", workspace.PathFor("a.bin"),
            "--tp-b", workspace.PathFor("b.bin")]);
        Assert.Empty(options.Issues);
        using MainWindow window = new(options, StartupTraceSession.Disabled, await CreateServicesAsync(workspace),
            ShellPreferenceSnapshot.Default with { Language = chinese ? "Traditional Chinese" : "English" });
        MainWindowViewModel shell = Assert.IsType<MainWindowViewModel>(window.DataContext);
        window.Show();
        try
        {
            await AwaitHistoryReadyAsync(window);
            window.UpdateLayout();
            Assert.Empty(shell.Reports.ReportHistoryEntries);
            ContentControl toast = window.FindControl<ContentControl>("ReportToastHost")!;
            TextBlock detail = Assert.Single(toast.GetVisualDescendants().OfType<TextBlock>(),
                block => block.IsEffectivelyVisible && block.Classes.Contains("detailText"));
            Assert.NotNull(detail.Text);
            string[] lines = detail.Text.Split('\n');
            ShellTextResources text = ShellTextResources.For(
                chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
            string choices = rejectNumber ? IcNumberSelectionTokens.SingleChip
                : string.Join(", ", shell.WorkflowSession.GetPublishedWorkflowIcChoices(ExperienceIds.AbMerge));
            Assert.NotEmpty(choices);
            Assert.Equal(3, lines.Length);
            Assert.Equal(text.Get("ReportStartupInputFailed"), lines[0]);
            Assert.EndsWith((chinese ? "：" : ": ") + (rejectNumber ? number : ic), lines[1], StringComparison.Ordinal);
            Assert.Contains(choices, lines[2], StringComparison.Ordinal);
        }
        finally { await CloseAndFlushAsync(window); }
    }

    /// <summary>A full stored history survives startup and the launch failure is shown.</summary>
    /// <param name="historyLoadSuperseded">A newer report action, such as the file picker, wins over the history load.</param>
    /// <param name="storedReportUnreadable">One stored report cannot be opened, which the history load also reports.</param>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task FailedStartupInputsKeepStoredHistoryAndShowTheFailure(
        bool historyLoadSuperseded, bool storedReportUnreadable)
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
            names.Select(name => new ReportHistorySnapshot(name,
                storedReportUnreadable && name == names[0] ? "not a report" : ReportJsonSamples.Succeeded(runId: name),
                string.Empty)),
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
        // The history load drops a report it cannot open. The launch failure drops nothing else.
        Assert.Equal(storedReportUnreadable ? names[1..] : names, stored.Select(entry => entry.SourceName));
        // The failure is not a history entry. A superseded load leaves the list unloaded.
        int readable = storedReportUnreadable ? names.Length - 1 : names.Length;
        Assert.Equal(historyLoadSuperseded ? 0 : readable, reports.ReportHistoryCount);
        Assert.StartsWith("The startup settings could not be applied.", reports.ReportToastText, StringComparison.Ordinal);
        // Both failures stay visible: the unreadable report keeps its own notice.
        if (storedReportUnreadable)
        {
            Assert.StartsWith("A saved report could not be opened.", reports.ReportLoadFailureText, StringComparison.Ordinal);
        }
        else if (historyLoadSuperseded)
        {
            Assert.Equal("The startup settings could not be applied.", reports.ReportLoadFailureText);
        }
        Assert.Contains("NT00000",
            historyLoadSuperseded ? reports.ReportLoadFailureReason : reports.LoadedReport.PrimaryIssue?.CodeBlock,
            StringComparison.Ordinal);
    }
}
