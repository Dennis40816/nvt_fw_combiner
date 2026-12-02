using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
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
                Assert.Equal("Report", shell.Reports.ShellToastTitle);
                Assert.StartsWith(chinese ? "無法載入報告：" : "Report could not be loaded: ",
                    shell.Reports.ReportToastText, StringComparison.Ordinal);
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

    [SuppressMessage("Performance", "CA1852:Seal internal types", Justification = "DispatchProxy generates a runtime subclass.")]
    private class ReportStorageProxy : DispatchProxy
    {
        internal Func<string, object?[]?, object?> Call { get; set; } = (_, _) => throw new NotSupportedException();
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            return Call(targetMethod!.Name, args);
        }
    }
}
