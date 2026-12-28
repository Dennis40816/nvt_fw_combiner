using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Approved notices keep report state, technical context and activity severity.</summary>
public sealed class ApprovedNoticeMessageTests
{
    /// <summary>Error-report creation retains the source name and the approved bilingual notification.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ErrorReportToastKeepsSource(bool chinese)
    {
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        var reports = new ReportPresentationViewModel(() => ShellTextResources.For(language), static () => { });
        reports.LoadReportError("source.json", "Original load failure");

        Assert.Equal(reports.Text.Format("ReportIssueToast", "source.json"), reports.ReportToastText);
        Assert.True(reports.HasReportToast);
        Assert.True(reports.HasLoadedReport);
        Assert.True(reports.LoadedReport.HasPrimaryIssue);
        Assert.Contains("Original load failure", reports.LoadedReport.PrimaryIssue.CodeBlock, StringComparison.Ordinal);
    }

    /// <summary>Save notifications retain destination and exception details without changing the report outcome.</summary>
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(true, false)]
    public void SaveToastKeepsReportAndTechnicalDetail(bool chinese, bool saved)
    {
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        var reports = new ReportPresentationViewModel(() => ShellTextResources.For(language), static () => { });
        string json = ReportJsonSamples.Succeeded();
        reports.LoadReportJson(json, "source.json");
        ReportReviewViewModel original = reports.LoadedReport;

        ShowSaveToast(reports, saved);

        string title = chinese ? "報告" : "Report";
        string detail = saved ? reports.Text.Format("ReportSavedWithCleanupWarning", "destination.json")
            : reports.Text.Format("ReportSaveFailedDestinationToast", "destination.json");
        Assert.Equal(detail, reports.ReportToastText);
        Assert.Equal(new ToastModel(title, detail), reports.ReportToast);
        Assert.Equal($"{title}. {detail}", reports.ReportToast.AccessibleName);
        Assert.Equal(json, reports.LoadedReportJson);
        Assert.Same(original, reports.LoadedReport);
        Assert.Equal(0, reports.LoadedReport.BlockingIssueCount);
        Assert.True(reports.HasReportToast);
    }

    /// <summary>Context-selection notifications retain the discarded file name in the existing toast detail.</summary>
    [Theory]
    [InlineData(false, "The previous BIN was not kept for this IC. Select a compatible BIN.")]
    [InlineData(true, "此 IC 未保留先前的 BIN。請選擇相容的 BIN。")]
    public void SelectionToastKeepsFileName(bool chinese, string expected)
    {
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        Assert.Equal(expected + Environment.NewLine + "previous.bin",
            ShellTextResources.For(language).FormatFirmwareSelectionNotRetainedToast("previous.bin"));
    }

    /// <summary>Copy failure retains the original report and displays the approved recovery instruction.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CopyToastKeepsReport(bool chinese)
    {
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        var text = ShellTextResources.For(language);
        var reports = new ReportPresentationViewModel(() => text, static () => { });
        reports.LoadReportJson(ReportJsonSamples.Succeeded(), "source.json");
        ReportReviewViewModel original = reports.LoadedReport;

        reports.SetShellToast(text.ReportCopyFailedTitle, text.ReportCopyFailedDetail);

        Assert.Equal(text.Get("ReportCopyFailedDetail"), reports.ReportToastText);
        Assert.Equal(new ToastModel(text.Get("ReportCopyFailedTitle"), text.Get("ReportCopyFailedDetail")), reports.ReportToast);
        Assert.Same(original, reports.LoadedReport);
        Assert.Equal(0, reports.LoadedReport.BlockingIssueCount);
    }

    /// <summary>Activity titles preserve the severity, importance and context supplied by Application.</summary>
    [Theory]
    [InlineData(false, "activity.composition.preview-failed", SystemActivitySeverity.Warning, "Preview needs attention.\nOpen Run reports for details.")]
    [InlineData(true, "activity.composition.preview-failed", SystemActivitySeverity.Warning, "預覽需要確認。\n請開啟「執行報告」查看詳細內容。")]
    [InlineData(false, "activity.composition.preview-failed", SystemActivitySeverity.Error, "Preview needs attention.\nOpen Run reports for details.")]
    [InlineData(true, "activity.composition.preview-failed", SystemActivitySeverity.Error, "預覽需要確認。\n請開啟「執行報告」查看詳細內容。")]
    [InlineData(false, "activity.composition.build-failed", SystemActivitySeverity.Error, "Build failed.\nOpen Run reports for details.")]
    [InlineData(true, "activity.composition.build-failed", SystemActivitySeverity.Error, "建置失敗。\n請開啟「執行報告」查看詳細內容。")]
    [InlineData(false, "activity.diagnostic.export-failed", SystemActivitySeverity.Error, "System activity could not be exported.\nDestination: workflow\nSelect Export and choose another local folder.")]
    [InlineData(true, "activity.diagnostic.export-failed", SystemActivitySeverity.Error, "系統活動無法匯出。\n目的地：workflow\n請按「匯出」並選擇另一個本機資料夾。")]
    public void ActivitySentenceKeepsSeverity(bool chinese, string code,
        SystemActivitySeverity severity, string expected)
    {
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        var activity = new SystemActivityEntry(1, DateTimeOffset.UnixEpoch,
            new SystemActivityDraft(code, SystemActivityImportance.Important,
                SystemActivityCategory.Composition, severity, "workflow", "NT51929"));
        var text = ShellTextResources.For(language);

        Assert.Equal(expected, text.GetSystemActivityTitle(activity));
        Assert.Equal(severity, activity.Severity);
        Assert.Equal(SystemActivityImportance.Important, activity.Importance);
        Assert.Equal("workflow · NT51929", text.GetSystemActivityDetail(activity));
        Assert.Equal(severity == SystemActivitySeverity.Error
            ? language == ShellLanguage.ChineseTraditional ? "錯誤" : "Error"
            : language == ShellLanguage.ChineseTraditional ? "警告" : "Warning", text.GetSystemActivityStatus(activity.Severity));
    }

    /// <summary>Export failure uses the same approved sentence for the status and activity surfaces.</summary>
    [Theory]
    [InlineData(false, "System activity could not be exported.\nSelect Export and choose another local folder.")]
    [InlineData(true, "系統活動無法匯出。\n請按「匯出」並選擇另一個本機資料夾。")]
    public void ExportFailureUsesApprovedSentence(bool chinese, string expected)
    {
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        Assert.Equal(expected, ShellTextResources.For(language).DiagnosticsExportFailedLabel);
    }

    /// <summary>Unresolved diagnostic activation keeps its existing generic title.</summary>
    [Theory]
    [InlineData(false, "System issue found")]
    [InlineData(true, "發現系統問題")]
    public void DiagnosticActivationRemainsUnchanged(bool chinese, string expected)
    {
        ShellLanguage language = chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        var activity = new SystemActivityEntry(1, DateTimeOffset.UnixEpoch,
            new SystemActivityDraft(SystemActivityCodes.DiagnosticActivated, SystemActivityImportance.Important,
                SystemActivityCategory.Diagnostics, SystemActivitySeverity.Warning, "opaque-diagnostic-code"));
        Assert.Equal(expected, ShellTextResources.For(language).GetSystemActivityTitle(activity));
        Assert.Equal(SystemActivitySeverity.Warning, activity.Severity);
    }

    /// <summary>Exercises the existing save notification entry points with identical technical context.</summary>
    private static void ShowSaveToast(ReportPresentationViewModel reports, bool saved)
    {
        if (saved)
        {
            reports.NotifyReportSaved("destination.json", bestEffortProviderWrite: true);
        }
        else
        {
            reports.NotifyReportSaveFailed("destination.json");
        }
    }
}
