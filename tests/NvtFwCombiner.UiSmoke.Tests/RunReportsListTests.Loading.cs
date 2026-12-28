using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Headless.XUnit;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.UiSmoke.Tests.ReportControlTestHost;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class RunReportsListTests
{
    /// <summary>The actual window loader preserves list/current state on cancel, failure and supersession.</summary>
    [AvaloniaTheory]
    [InlineData("cancel", false)]
    [InlineData("invalid", false)]
    [InlineData("invalid", true)]
    [InlineData("oversized", false)]
    [InlineData("superseded", false)]
    [InlineData("success", false)]
    [InlineData("success", true)]
    [InlineData("picker-failed", false)]
    [InlineData("picker-failed", true)]
    public async Task RunReportsHostLoaderKeepsOutcomeAndFocus(string scenario, bool chinese)
    {
        using var workspace = TempWorkspace.Create("run-report-import");
        PresentationHostServices services = await CreateServicesAsync(workspace);
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled, services, ShellPreferenceSnapshot.Default);
        var shell = (MainWindowViewModel)window.DataContext!;
        window.Show();
        try
        {
            await AwaitHistoryReadyAsync(window);
            shell.SelectedLanguage = chinese ? "Traditional Chinese" : "English";
            shell.MessageCenter.OpenRunReportsCommand.Execute(null);
            Render();
            Button load = window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "LoadRunReportButton");
            if (scenario == "success")
            {
                shell.Reports.LoadReportJson(ReportJsonSamples.Succeeded(runId: "previous-report"), "previous.json");
                Render();
                _ = window.GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("reportListRow")).Focus();
            }
            _ = load.Focus();
            string before = shell.Reports.LoadedReportJson;
            string json = scenario switch
            {
                "invalid" => "{",
                "oversized" => new string(' ', 10_485_761),
                _ => ReportJsonSamples.Succeeded(runId: "picked-report"),
            };
            var pending = new TaskCompletionSource<Stream>(TaskCreationOptions.RunContinuationsAsynchronously);
            using IStorageFile file = DispatchProxy.Create<IStorageFile, ReportStorageProxy>();
            ((ReportStorageProxy)file).Call = (method, _) => method switch
            {
                "get_Name" => "picked.json",
                "Dispose" => null,
                "OpenReadAsync" => scenario == "superseded" ? pending.Task :
                    Task.FromResult<Stream>(new MemoryStream(Encoding.UTF8.GetBytes(json))),
                _ => throw new NotSupportedException(method),
            };
            IStorageProvider picker = DispatchProxy.Create<IStorageProvider, ReportStorageProxy>();
            ((ReportStorageProxy)picker).Call = (method, args) =>
            {
                Assert.Equal(nameof(IStorageProvider.OpenFilePickerAsync), method);
                FilePickerOpenOptions options = Assert.IsType<FilePickerOpenOptions>(Assert.Single(args!));
                // Previously the English title includes JSON and the Chinese title remains English.
                Assert.Equal(chinese ? "載入執行報告" : "Load run report", options.Title);
                FilePickerFileType filter = Assert.Single(options.FileTypeFilter!);
                // The Chinese label fails before localization; the English label is a preservation check.
                Assert.Equal(chinese ? "執行報告 JSON" : "Run report JSON", filter.Name);
                // These guards already pass and ensure the text change preserves the picker contract.
                Assert.False(options.AllowMultiple);
                Assert.Equal<string>(["*.json"], filter.Patterns!);
                Assert.Equal<string>(["application/json"], filter.MimeTypes!);
                if (scenario == "picker-failed")
                {
                    throw new IOException("picker unavailable");
                }
                IReadOnlyList<IStorageFile> selected = scenario == "cancel" ? [] : [file];
                return Task.FromResult(selected);
            };
            Task loading = window.LoadReportJsonAsync(load, picker);
            if (scenario == "superseded")
            {
                before = ReportJsonSamples.Succeeded(runId: "newer-report");
                shell.Reports.LoadReportJson(before, "newer.json");
                pending.SetResult(new MemoryStream(Encoding.UTF8.GetBytes(json)));
            }
            await loading;
            Render();
            if (scenario is "invalid" or "oversized" or "picker-failed")
            {
                Assert.Equal(chinese ? "報告" : "Report", shell.Reports.ShellToastTitle);
                // Previously the primary text embedded the exception instead of the localized retry action.
                Assert.Equal(scenario == "picker-failed" ? shell.Text.ReportLoadFailedToast
                    : shell.Text.Format("ReportLoadFailedSourceToast", "picked.json"), shell.Reports.ReportToastText);
                Expander details = window.GetVisualDescendants().OfType<Expander>().Single(control => control.Name == "ReportLoadFailureDetails");
                details.IsExpanded = true;
                Render();
                // Previously there was no details area retaining the failure reason.
                TextBlock reason = Assert.Single(details.GetVisualDescendants().OfType<TextBlock>(), block =>
                    block.IsEffectivelyVisible && block.Classes.Contains("technicalDetail"));
                Assert.False(string.IsNullOrWhiteSpace(reason.Text));
                if (scenario == "picker-failed")
                {
                    Assert.Equal("picker unavailable", reason.Text);
                }
            }
            if (scenario == "success")
            {
                Assert.Equal(json, shell.Reports.LoadedReportJson);
                // Chinese fails before the toast translation; English already preserves this source filename.
                Assert.Equal(chinese ? "已載入報告：picked.json" : "Report loaded: picked.json", shell.Reports.ReportToastText);
                Assert.True(shell.Reports.IsReportModalOpen);
                Button close = Assert.IsType<Button>(window.FocusManager!.GetFocusedElement());
                Assert.Same(shell.Reports.CloseReportCommand, close.Command);
                shell.MessageCenter.OpenRunReportsCommand.Execute(null);
                Render();
                Assert.True(load.IsFocused);
            }
            else
            {
                Assert.Equal(before, shell.Reports.LoadedReportJson);
                Assert.False(shell.Reports.IsReportModalOpen);
                Assert.True(load.IsFocused);
                Assert.Equal(scenario == "superseded" ? 1 : 0, shell.Reports.ReportHistoryCount);
            }
            Assert.True(shell.MessageCenter.IsOpen);
        }
        finally { await CloseAndFlushAsync(window); }
    }

    /// <summary>Diagnostics export localizes every picker label while retaining the JSON and all-file filters.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DiagnosticsExportPickerUsesCurrentLanguage(bool chinese)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        FilePickerSaveOptions? captured = null;
        IStorageProvider picker = DispatchProxy.Create<IStorageProvider, ReportStorageProxy>();
        ((ReportStorageProxy)picker).Call = (method, args) =>
        {
            // Existing picker-shape guards already pass before localization.
            Assert.Equal(nameof(IStorageProvider.SaveFilePickerAsync), method);
            captured = Assert.IsType<FilePickerSaveOptions>(Assert.Single(args!));
            return Task.FromResult<IStorageFile?>(null);
        };

        using IStorageFile? file = await FirmwareFilePickerDialogs.PickDiagnosticsSaveFileAsync(picker, "activity.json", text);

        // Cancellation already returns null before localization and must remain unchanged.
        Assert.Null(file);

        FilePickerSaveOptions options = Assert.IsType<FilePickerSaveOptions>(captured);
        // Chinese fails against the old fixed English title; English preserves the existing title.
        Assert.Equal(chinese ? "匯出系統活動" : "Export system activity", options.Title);
        // The suggested name and filter count already pass and protect the unchanged export contract.
        Assert.Equal("activity.json", options.SuggestedFileName);
        Assert.Equal(2, options.FileTypeChoices!.Count);
        FilePickerFileType json = options.FileTypeChoices[0];
        FilePickerFileType all = options.FileTypeChoices[1];
        // Both Chinese file-type labels fail before localization; their English names remain unchanged.
        Assert.Equal(chinese ? "系統診斷 JSON" : "System diagnostics JSON", json.Name);
        Assert.Equal(chinese ? "所有檔案" : FilePickerFileTypes.All.Name, all.Name);
        // All filter-value assertions already pass and pin the complete original filtering behavior.
        Assert.Equal<string>(["*.json"], json.Patterns!);
        Assert.Equal<string>(["application/json"], json.MimeTypes!);
        Assert.Equal(FilePickerFileTypes.All.Patterns, all.Patterns);
        Assert.Equal(FilePickerFileTypes.All.MimeTypes, all.MimeTypes);
        Assert.Equal(FilePickerFileTypes.All.AppleUniformTypeIdentifiers, all.AppleUniformTypeIdentifiers);
    }

    /// <summary>Captures localized loaded-report feedback and the reports tab in both themes.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task LoadedReportToastIsVisibleInBothLanguagesAndThemes(bool chinese, bool dark)
    {
        using TempWorkspace workspace = TempWorkspace.Create("loaded-report-copy");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, 1440, 900, dark, chinese);
        host.Shell.Reports.LoadReportJson(ReportJsonSamples.Succeeded(runId: "loaded-report"), "saved-report.json");
        host.Render();
        // The old Chinese toast starts with Report loaded; English already passes and protects the filename.
        string expected = chinese ? "已載入報告：saved-report.json" : "Report loaded: saved-report.json";
        Assert.Contains(host.Window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsEffectivelyVisible && block.Text == expected);
        // The toast fades in for 200 ms; the picture is taken after it, not at a timing-dependent frame.
        await Task.Delay(TimeSpan.FromMilliseconds(400), TestContext.Current.CancellationToken);
        host.Render();
        host.Capture($"report-loaded-toast-{(dark ? "dark" : "light")}-{(chinese ? "zh" : "en")}");
        host.Shell.MessageCenter.OpenRunReportsCommand.Execute(null);
        host.Render();
        host.Capture($"message-center-reports-loaded-{(dark ? "dark" : "light")}-{(chinese ? "zh" : "en")}");
        // The report history panel shares the empty text with the Message Center table.
        host.Shell.Reports.ClearReportHistoryCommand.Execute(null);
        host.Shell.Reports.ConfirmReportHistoryDeletionCommand.Execute(null);
        host.Render();
        string emptyHistory = chinese
            ? "尚無報告。載入已儲存的報告後會顯示在這裡。"
            : "No reports yet. Load a saved report to see it here.";
        Assert.Contains(host.Window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsEffectivelyVisible && block.Text == emptyHistory);
        host.Capture($"report-history-empty-{(dark ? "dark" : "light")}-{(chinese ? "zh" : "en")}");
    }

    /// <summary>Load failure guidance and expandable original reasons remain readable after language changes and toast dismissal.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task LoadFailureKeepsOriginalReasonInDetails(bool chinese, bool dark)
    {
        using TempWorkspace workspace = TempWorkspace.Create("report-load-failure-details");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 980, 640, dark, chinese);
        string existingReport = ReportJsonSamples.Succeeded();
        host.Shell.Reports.LoadReportJson(existingReport, "retained.json");
        IReadOnlyList<ReportHistorySnapshot> history = host.Shell.Reports.ExportReportHistory();
        host.Shell.MessageCenter.OpenRunReportsCommand.Execute(null);
        host.Render();
        Button load = host.Window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "LoadRunReportButton");
        IStorageProvider picker = DispatchProxy.Create<IStorageProvider, ReportStorageProxy>();
        const string originalReason = "The selected report is locked by another process.";
        ((ReportStorageProxy)picker).Call = (_, _) => throw new IOException(originalReason);
        await host.Window.LoadReportJsonAsync(load, picker);
        host.Render();
        host.Capture($"report-load-failed-{(dark ? "dark" : "light")}-{(chinese ? "zh" : "en")}");
        Expander? details = host.Window.GetVisualDescendants().OfType<Expander>()
            .FirstOrDefault(control => control.Name == "ReportLoadFailureDetails");
        // The base has no disclosure. Keep its before capture independent of the assertions below.
        if (details is not null)
        {
            ToggleButton header = details.GetVisualDescendants().OfType<ToggleButton>().Single();
            _ = header.Focus(NavigationMethod.Tab);
            host.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            host.Window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        }
        host.Render();
        host.Capture($"report-load-failed-details-{(dark ? "dark" : "light")}-{(chinese ? "zh" : "en")}");

        // Previously no focusable disclosure exposed the original reason separately from the toast.
        Assert.NotNull(details);
        Assert.True(details.IsExpanded);
        // Preservation: failed import retains the current report and all prior history.
        Assert.Equal(existingReport, host.Shell.Reports.LoadedReportJson);
        Assert.Equal(history, host.Shell.Reports.ExportReportHistory());
        host.Shell.Reports.DismissReportToastCommand.Execute(null);
        for (int language = 0; language < 3; language++)
        {
            bool translatedChinese = language == 1 ? !chinese : chinese;
            host.Shell.SelectedLanguage = translatedChinese ? "Traditional Chinese" : "English";
            await (host.Shell.Reports.RelocalizationTask ?? Task.CompletedTask);
            host.Render();
            string expected = host.Shell.Text.ReportLoadFailedToast;
            // Previously the toast contained raw exception text and did not retranslate.
            Assert.Equal(expected, host.Shell.Reports.ReportToastText);
            Assert.Contains(host.Window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsEffectivelyVisible && block.Text == expected);
            // Previously dismissing the toast removed the only readable copy of the reason.
            Assert.Contains(details.GetVisualDescendants().OfType<TextBlock>(), block => block.IsEffectivelyVisible && block.Text == originalReason);
            Assert.Equal(host.Shell.Text.DetailLabel, details.Header);
            // Preservation: the guidance names the actual localized action.
            Assert.Contains(load.GetVisualDescendants().OfType<TextBlock>(), block => block.Text ==
                (translatedChinese ? "載入報告" : "Load report"));
        }
        host.Shell.Reports.LoadReportJson(ReportJsonSamples.Succeeded(), "retry.json");
        host.Render();
        // Preservation: a successful retry replaces the failure and leaves no stale reason on screen.
        Assert.False(details.IsEffectivelyVisible);
    }

    /// <summary>An error record keeps its existing outcome while its result and report title retranslate.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task ErrorRecordResultRetranslatesWithoutChangingOutcome(bool chinese, bool dark)
    {
        using TempWorkspace workspace = TempWorkspace.Create("report-error-result");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 1440, 900, dark, chinese);
        ReportPresentationViewModel reports = host.Shell.Reports;
        reports.LoadReportError("unreadable.json", "The report source is unavailable.");
        host.Shell.MessageCenter.OpenRunReportsCommand.Execute(null);
        host.Render();
        host.Capture($"report-load-error-result-{(dark ? "dark" : "light")}-{(chinese ? "zh" : "en")}");
        ReportTableText shortResult = Assert.Single(host.Window.GetVisualDescendants().OfType<ReportTableText>(), block =>
            block.IsEffectivelyVisible && block.Text == (chinese ? "載入失敗" : "Load failed"));
        Point middle = shortResult.TranslatePoint(
            new Point(shortResult.Bounds.Width / 2, shortResult.Bounds.Height / 2), host.Window)!.Value;
        host.Window.MouseMove(middle, RawInputModifiers.None);
        ToolTip.SetIsOpen(shortResult, true);
        // The tooltip fades in; the picture is taken after it, not at a timing-dependent frame.
        await Task.Delay(TimeSpan.FromMilliseconds(400), TestContext.Current.CancellationToken);
        host.Render();
        host.Capture($"report-load-error-tooltip-{(dark ? "dark" : "light")}-{(chinese ? "zh" : "en")}");
        ToolTip.SetIsOpen(shortResult, false);
        host.Window.MouseMove(new Point(4, 4), RawInputModifiers.None);
        reports.ShowReportCommand.Execute(null);
        host.Render();
        host.Capture($"report-load-error-view-{(dark ? "dark" : "light")}-{(chinese ? "zh" : "en")}");
        reports.CloseReportCommand.Execute(null);
        host.Shell.MessageCenter.OpenRunReportsCommand.Execute(null);
        host.Render();
        bool blocking = reports.LoadedReport.HasPrimaryIssue;
        bool warning = reports.LoadedReport.HasWarnings;
        bool unknown = reports.LoadedReport.IsOutcomeUnknown;
        ReportLineViewModel issue = reports.LoadedReport.PrimaryIssue;
        for (int language = 0; language < 3; language++)
        {
            bool translatedChinese = language == 1 ? !chinese : chinese;
            host.Shell.SelectedLanguage = translatedChinese ? "Traditional Chinese" : "English";
            await (reports.RelocalizationTask ?? Task.CompletedTask);
            host.Render();
            string expected = reports.Text.Get("ReportLoadFailedStatus");
            // Previously the action/history status was always Load failed and empty-JSON errors never retranslated.
            Assert.Equal(expected, reports.ReportActionStatus);
            Assert.Equal(expected, reports.LoadedReport.Status);
            Assert.Equal(expected, Assert.Single(reports.ReportHistoryEntries).Status);
            Assert.Equal(expected, reports.LoadedReport.OutcomeTitle);
            // The narrow result column showed the full sentence cut off. It now shows a short label with the sentence as its tooltip.
            ReportTableText cell = Assert.Single(host.Window.GetVisualDescendants().OfType<ReportTableText>(), block =>
                block.IsEffectivelyVisible && block.Text == (translatedChinese ? "載入失敗" : "Load failed"));
            Assert.DoesNotContain(cell.TextLayout.TextLines, line => line.HasCollapsed);
            Assert.Equal(string.Join("\n", expected, reports.Text.Format("ReportSourceFacts", "unreadable.json"), reports.Text.Get("ReportLoadHint")), ToolTip.GetTip(cell));
            // Previously the Chinese report title was also fixed English; English is a preservation check.
            Assert.Equal(reports.Text.Get("ReportLoadFailedStatus"), reports.LoadedReport.Title);
            // Preservation: localization cannot change the original error judgment, reason or raw payload.
            Assert.Equal(blocking, reports.LoadedReport.HasPrimaryIssue);
            Assert.Equal(warning, reports.LoadedReport.HasWarnings);
            Assert.Equal(unknown, reports.LoadedReport.IsOutcomeUnknown);
            Assert.Equal(issue.Title, reports.LoadedReport.PrimaryIssue.Title);
            Assert.Equal(issue.CodeBlock, reports.LoadedReport.PrimaryIssue.CodeBlock);
            Assert.Equal(reports.Text.Format("ReportSourceFacts", "unreadable.json") + "\n" + reports.Text.Get("ReportLoadHint"),
                reports.LoadedReport.PrimaryIssue.Detail);
            Assert.Equal(string.Empty, reports.LoadedReportJson);
        }
        reports.LoadReportJson(ReportJsonSamples.Succeeded(), "later.json");
        host.Shell.SelectedLanguage = chinese ? "English" : "Traditional Chinese";
        await (reports.RelocalizationTask ?? Task.CompletedTask);
        // Previously an older error was skipped by JSON relocalization and kept its old-language status.
        Assert.Equal(reports.Text.Get("ReportLoadFailedStatus"),
            reports.ReportHistoryEntries.Single(entry => entry.SourceName == "unreadable.json").Status);
        // Preservation: an ordinary result shows its own status and adds no tooltip wording.
        ReportHistoryEntryViewModel succeeded = reports.ReportHistoryEntries.Single(entry => entry.SourceName == "later.json");
        Assert.Equal(succeeded.Status, succeeded.ResultLabel);
        Assert.Null(succeeded.ResultDetail);
    }

    /// <summary>Expanded failure details leave the last table row reachable and storage on the fixed title.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task LongHistoryWithFailureDetailsKeepsTheTableAndStorageReachable(bool chinese, bool dark)
    {
        using TempWorkspace workspace = TempWorkspace.Create("report-load-failure-long-history");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 980, 640, dark, chinese);
        for (int index = 1; index <= 12; index++)
        {
            host.Shell.Reports.LoadReportJson(ReportJsonSamples.Succeeded(runId: $"run-{index}"), $"run-{index}.json");
        }

        host.Shell.MessageCenter.OpenRunReportsCommand.Execute(null);
        host.Shell.Reports.NotifyReportLoadFailed(string.Join(
            Environment.NewLine, Enumerable.Repeat("The selected report is locked by another process.", 20)));
        host.Shell.Reports.DismissReportToastCommand.Execute(null);
        host.Render();
        Expander details = host.Window.GetVisualDescendants().OfType<Expander>().Single(control => control.Name == "ReportLoadFailureDetails");
        details.IsExpanded = true;
        host.Render();
        Control content = host.Window.GetVisualDescendants().OfType<Control>().Single(control => control.Name == "MessageCenterContent");
        TextBlock title = Assert.Single(content.GetVisualDescendants().OfType<TextBlock>(), block =>
            block.IsEffectivelyVisible && block.Text == host.Shell.Text.RunReportsLabel);
        Assert.DoesNotContain(content.GetVisualDescendants().OfType<TextBlock>(), block =>
            block.IsEffectivelyVisible && block.Text == host.Shell.Reports.RunReportSummary);
        RunReportsTable table = Assert.Single(content.GetVisualDescendants().OfType<RunReportsTable>());
        ScrollViewer? page = table.FindAncestorOfType<ScrollViewer>();
        Assert.NotNull(page);
        page.ScrollToEnd();
        table.FindControl<ScrollViewer>("ReportListScroll")!.ScrollToEnd();
        host.Render();
        host.Capture($"report-load-failed-long-history-{(dark ? "dark" : "light")}-{(chinese ? "zh" : "en")}");

        Assert.True(page.Extent.Height > page.Viewport.Height);
        Assert.Equal(host.Shell.Reports.ReportHistoryStorageSummary, ToolTip.GetTip(title));
        Button last = Assert.Single(table.GetVisualDescendants().OfType<Button>(), button =>
            button.Classes.Contains("reportListRow") && ReferenceEquals(button.DataContext, host.Shell.Reports.RunReportEntries[^1]));
        Point bottom = last.TranslatePoint(new Point(0, last.Bounds.Height), content)!.Value;
        Assert.InRange(bottom.Y, 0, content.Bounds.Height);
    }

    /// <summary>A pending picker cannot import into a replaced or dismissed report context.</summary>
    [AvaloniaTheory]
    [InlineData("context")]
    [InlineData("reopen")]
    [InlineData("newer-report")]
    [InlineData("close")]
    public async Task ReportPickerDropsStaleSelection(string change)
    {
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            PresentationTestHost.CreateServices("0.10.5"), ShellPreferenceSnapshot.Default);
        window.Show();
        await AwaitHistoryReadyAsync(window);
        var shell = (MainWindowViewModel)window.DataContext!;
        shell.MessageCenter.OpenRunReportsCommand.Execute(null);
        var selected = new TaskCompletionSource<IReadOnlyList<IStorageFile>>(TaskCreationOptions.RunContinuationsAsynchronously);
        int reads = 0;
        using IStorageFile file = DispatchProxy.Create<IStorageFile, ReportStorageProxy>();
        ((ReportStorageProxy)file).Call = (method, _) => method switch
        {
            "get_Name" => "stale.json",
            "Dispose" => null,
            "OpenReadAsync" => Read(),
            _ => throw new NotSupportedException(method),
        };
        Task<Stream> Read()
        {
            reads++;
            return Task.FromResult<Stream>(new MemoryStream(Encoding.UTF8.GetBytes(
                ReportJsonSamples.Succeeded(runId: "stale"))));
        }
        IStorageProvider picker = DispatchProxy.Create<IStorageProvider, ReportStorageProxy>();
        ((ReportStorageProxy)picker).Call = (_, _) => selected.Task;
        Task loading = window.LoadReportJsonAsync(null, picker);
        switch (change)
        {
            case "context": window.DataContext = PresentationTestHost.CreateViewModel(); break;
            case "reopen":
                shell.MessageCenter.CloseCommand.Execute(null);
                shell.MessageCenter.OpenRunReportsCommand.Execute(null);
                break;
            case "newer-report":
                shell.Reports.LoadReportJson(ReportJsonSamples.Succeeded(runId: "newer"), "newer.json");
                break;
            case "close": window.Close(); break;
            default: throw new ArgumentOutOfRangeException(nameof(change));
        }
        string before = shell.Reports.LoadedReportJson;
        selected.SetResult([file]);
        await loading;
        Assert.Equal(0, reads);
        Assert.Equal(before, shell.Reports.LoadedReportJson);
        Assert.False(shell.Reports.IsReportModalOpen);
        await CloseAndFlushAsync(window);
    }

    /// <summary>Dispatches proxy calls through the configured test callback.</summary>
    [SuppressMessage("Performance", "CA1852:Seal internal types", Justification = "DispatchProxy generates a runtime subclass.")]
    internal class ReportStorageProxy : DispatchProxy
    {
        internal Func<string, object?[]?, object?> Call { get; set; } = (_, _) => throw new NotSupportedException();
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            return Call(targetMethod!.Name, args);
        }
    }
}
