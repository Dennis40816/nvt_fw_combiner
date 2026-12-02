using System.Globalization;
using NvtFwCombiner.Application.Diagnostics;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Localizes stable Application activity entries without owning history state.</summary>
internal static class SystemActivityText
{
    internal static string FormatSessionActivitySummary(this ShellTextResources text, int count)
    {
        return Pick(text, $"{count} events", $"{count} 個事件");
    }

    internal static string GetSystemActivityCategory(
        this ShellTextResources text,
        SystemActivityCategory category)
    {
        return category switch
        {
            SystemActivityCategory.Session => Pick(text, "Session", "工作階段"),
            SystemActivityCategory.Diagnostics => Pick(text, "Diagnostics", "診斷"),
            SystemActivityCategory.Navigation => Pick(text, "Navigation", "導覽"),
            SystemActivityCategory.Workflow => Pick(text, "Workflow", "工作流程"),
            SystemActivityCategory.Input => Pick(text, "Input", "輸入"),
            SystemActivityCategory.Composition => Pick(text, "Composition", "合成"),
            _ => throw new ArgumentOutOfRangeException(nameof(category), category, null),
        };
    }

    internal static string GetSystemActivityStatus(
        this ShellTextResources text,
        SystemActivitySeverity severity)
    {
        return severity switch
        {
            SystemActivitySeverity.Information => Pick(text, "Info", "資訊"),
            SystemActivitySeverity.Success => Pick(text, "Completed", "已完成"),
            SystemActivitySeverity.Warning => Pick(text, "Warning", "警告"),
            SystemActivitySeverity.Error => Pick(text, "Error", "錯誤"),
            _ => throw new ArgumentOutOfRangeException(nameof(severity), severity, null),
        };
    }

    internal static string GetSystemActivityTitle(
        this ShellTextResources text,
        SystemActivityEntry activity,
        bool showDebug = true)
    {
        ArgumentNullException.ThrowIfNull(activity);
        return activity.Code switch
        {
            SystemActivityCodes.ApplicationStarted => Pick(text, "Application started", "應用程式已啟動"),
            SystemActivityCodes.StartupReady => Pick(text, "Application ready", "應用程式已就緒"),
            SystemActivityCodes.DiagnosticActivated when activity.Diagnostic is not null => Pick(text,
                "A system issue was found. Select Refresh to check it again.",
                "發現系統問題。請按「重新整理」再次檢查。"),
            SystemActivityCodes.DiagnosticActivated => Pick(text, "System issue found", "發現系統問題"),
            SystemActivityCodes.DiagnosticResolved => Pick(text, "System issue resolved", "系統問題已解除"),
            SystemActivityCodes.SystemRefreshed => Pick(text, "System information refreshed", "系統資訊已重新整理"),
            SystemActivityCodes.UserNavigated => Pick(text, "Page changed", "已切換頁面"),
            SystemActivityCodes.SettingsOpened => Pick(text, "Settings opened", "已開啟設定"),
            SystemActivityCodes.ModeSelected => Pick(text, "Mode selected", "已選擇模式"),
            SystemActivityCodes.IcSelected => Pick(text, "IC selected", "已選擇 IC"),
            SystemActivityCodes.NumberSelected => Pick(text, "IC number selected", "已選擇 IC 數量"),
            SystemActivityCodes.InputSelected => Pick(text, "Input file selected", "已選擇輸入檔案"),
            SystemActivityCodes.PreviewStarted => Pick(text, "Preview started", "預覽已開始"),
            SystemActivityCodes.BuildStarted => Pick(text, "Build started", "Build 已開始"),
            SystemActivityCodes.PreviewCompleted => Pick(text, "Preview completed", "預覽已完成"),
            SystemActivityCodes.BuildCompleted => Pick(text, "Build completed", "Build 已完成"),
            SystemActivityCodes.PreviewFailed => Pick(text, "Preview needs attention. Open Run reports for details.", "Preview 需要確認。請開啟「執行報告」查看詳細內容。"),
            SystemActivityCodes.BuildFailed => Pick(text, "Build failed. Open Run reports for details.", "Build 失敗。請開啟「執行報告」查看詳細內容。"),
            SystemActivityCodes.DiagnosticsRefreshRequested => Pick(text, "Refresh requested", "已要求重新整理"),
            SystemActivityCodes.DiagnosticsExported => Pick(text, "System activity exported", "系統活動已匯出"),
            SystemActivityCodes.DiagnosticsExportFailed => text.DiagnosticsExportFailedLabel,
            _ => showDebug ? activity.Code : string.Empty,
        };
    }

    internal static string GetSystemActivityDetail(
        this ShellTextResources text,
        SystemActivityEntry activity)
    {
        ArgumentNullException.ThrowIfNull(activity);
        if (activity.Code == SystemActivityCodes.StartupReady &&
            long.TryParse(activity.SubjectId, NumberStyles.None, CultureInfo.InvariantCulture, out long milliseconds))
        {
            string duration = milliseconds.ToString("N0", CultureInfo.InvariantCulture);
            return Pick(
                text,
                $"Startup time: {duration} ms",
                $"啟動時間：{duration} 毫秒");
        }

        string tokens = string.Join(" · ", new[] { activity.SubjectId, activity.ContextId }
            .Where(static value => !string.IsNullOrWhiteSpace(value)));
        return tokens;
    }

    private static string Pick(
        ShellTextResources text,
        string english,
        string traditionalChinese)
    {
        return text.Language == ShellLanguage.ChineseTraditional
            ? traditionalChinese
            : english;
    }
}
