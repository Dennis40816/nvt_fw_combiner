using System.Globalization;
using NvtFwCombiner.Application.Diagnostics;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Localizes stable Application activity entries without owning history state.</summary>
internal static class SystemActivityText
{
    internal static string FormatSessionActivitySummary(this ShellTextResources text, int count)
    {
        return text.SelectLanguage($"{count} events", $"{count} 個事件");
    }

    internal static string GetSystemActivityCategory(
        this ShellTextResources text,
        SystemActivityCategory category)
    {
        return category switch
        {
            SystemActivityCategory.Session => text.SelectLanguage("Session", "工作階段"),
            SystemActivityCategory.Diagnostics => text.SelectLanguage("Diagnostics", "診斷"),
            SystemActivityCategory.Navigation => text.SelectLanguage("Navigation", "導覽"),
            SystemActivityCategory.Workflow => text.SelectLanguage("Workflow", "工作流程"),
            SystemActivityCategory.Input => text.SelectLanguage("Input", "輸入"),
            SystemActivityCategory.Composition => text.SelectLanguage("Composition", "合成"),
            _ => throw new ArgumentOutOfRangeException(nameof(category), category, null),
        };
    }

    internal static string GetSystemActivityStatus(
        this ShellTextResources text,
        SystemActivitySeverity severity)
    {
        return severity switch
        {
            SystemActivitySeverity.Information => text.SelectLanguage("Info", "資訊"),
            SystemActivitySeverity.Success => text.SelectLanguage("Completed", "已完成"),
            SystemActivitySeverity.Warning => text.SelectLanguage("Warning", "警告"),
            SystemActivitySeverity.Error => text.SelectLanguage("Error", "錯誤"),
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
            SystemActivityCodes.ApplicationStarted => text.SelectLanguage("The application started.", "應用程式已啟動。"),
            SystemActivityCodes.StartupReady => text.SelectLanguage("Application ready", "應用程式已就緒"),
            SystemActivityCodes.DiagnosticActivated or SystemActivityCodes.DiagnosticResolved
                when activity.Diagnostic is { } diagnostic => GetDiagnosticHistoryTitle(
                    text, diagnostic, activity.Code == SystemActivityCodes.DiagnosticResolved),
            SystemActivityCodes.DiagnosticActivated => text.SelectLanguage("System issue found", "發現系統問題"),
            SystemActivityCodes.DiagnosticResolved => text.SelectLanguage("System issue resolved", "系統問題已解除"),
            SystemActivityCodes.SystemRefreshed => text.SelectLanguage("System information refreshed", "系統資訊已重新整理"),
            SystemActivityCodes.UserNavigated => text.SelectLanguage("Page changed", "已切換頁面"),
            SystemActivityCodes.SettingsOpened => text.SelectLanguage("Settings opened", "已開啟設定"),
            SystemActivityCodes.ModeSelected => text.SelectLanguage("Mode selected", "已選擇模式"),
            SystemActivityCodes.IcSelected => text.SelectLanguage("IC selected", "已選擇 IC"),
            SystemActivityCodes.NumberSelected => text.SelectLanguage("IC number selected", "已選擇 IC 數量"),
            SystemActivityCodes.InputSelected => text.SelectLanguage("Input file selected", "已選擇輸入檔案"),
            SystemActivityCodes.PreviewStarted => text.SelectLanguage("Preview started", "預覽已開始"),
            SystemActivityCodes.BuildStarted => text.SelectLanguage("Build started", "Build 已開始"),
            SystemActivityCodes.PreviewCompleted => text.SelectLanguage("Preview completed.", "Preview 已完成。"),
            SystemActivityCodes.BuildCompleted => text.SelectLanguage("Build completed.", "Build 已完成。"),
            SystemActivityCodes.PreviewFailed => text.SelectLanguage("Preview needs attention. Open Run reports for details.", "Preview 需要確認。請開啟「執行報告」查看詳細內容。"),
            SystemActivityCodes.BuildFailed => text.SelectLanguage("Build failed. Open Run reports for details.", "Build 失敗。請開啟「執行報告」查看詳細內容。"),
            SystemActivityCodes.DiagnosticsRefreshRequested => text.SelectLanguage("Refresh requested", "已要求重新整理"),
            SystemActivityCodes.DiagnosticsExported => text.SelectLanguage("System activity exported", "系統活動已匯出"),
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
            return text.SelectLanguage(
                $"Startup time: {duration} ms",
                $"啟動時間：{duration} 毫秒");
        }

        string tokens = string.Join(" · ", new[]
        {
            activity.SubjectId, activity.ContextId, activity.Diagnostic?.Message, activity.Diagnostic?.Action,
        }.Where(static value => !string.IsNullOrWhiteSpace(value)));
        return tokens;
    }

    private static string GetDiagnosticHistoryTitle(
        ShellTextResources text,
        ActionableSystemDiagnostic diagnostic,
        bool resolved)
    {
        string? summary = diagnostic.Code switch
        {
            SystemDiagnosticCodes.CapabilityCatalogUnavailable => resolved
                ? text.SelectLanguage("The catalog loading issue is no longer active.", "目錄載入問題已解除。")
                : text.SelectLanguage("The catalog was unavailable and blocked Build.", "當時目錄無法使用而阻擋 Build。"),
            SystemDiagnosticCodes.CapabilityCatalogLastKnownGood => resolved
                ? text.SelectLanguage("The catalog refresh warning is no longer active.", "目錄重新整理警告已解除。")
                : text.SelectLanguage("Catalog refresh failed.", "當時目錄重新整理失敗。"),
            SystemDiagnosticCodes.ExternalProcessorEnvironmentUnavailable => resolved
                ? text.SelectLanguage("The external tool availability warning is no longer active.", "外部工具可用性警告已解除。")
                : text.SelectLanguage("External tools were unavailable.", "當時外部工具無法使用。"),
            SystemDiagnosticCodes.ExternalProcessorEnvironmentLastKnownGood => resolved
                ? text.SelectLanguage("The external tool refresh warning is no longer active.", "外部工具重新整理警告已解除。")
                : text.SelectLanguage("External tool refresh failed.", "當時外部工具重新整理失敗。"),
            SystemDiagnosticCodes.PrebuiltCatalogUnused => resolved
                ? text.SelectLanguage("The prebuilt catalog warning is no longer active.", "預建目錄警告已解除。")
                : text.SelectLanguage("The prebuilt catalog was unused.", "當時未使用預建目錄。"),
            _ => null,
        };
        return summary is null
            ? $"{diagnostic.Message} {diagnostic.Action}".TrimEnd()
            : summary + text.SelectLanguage(" Select Refresh to check the current status.", "請按「重新整理」確認目前狀態。");
    }
}
