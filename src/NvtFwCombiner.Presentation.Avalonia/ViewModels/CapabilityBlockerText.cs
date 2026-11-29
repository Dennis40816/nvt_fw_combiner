using NvtFwCombiner.Application.Capabilities;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Localizes typed Application blockers without deciding readiness or blocker priority.</summary>
internal static class CapabilityBlockerText
{
    // Presentation may not reference the external tool namespace; a test pins this to the Application code.
    private const string ExternalEnvironmentUnavailable = "external-environment.unavailable";

    internal static string FormatCapabilityActionBlocker(this ShellTextResources text, CapabilityActionBlocker blocker)
    {
        ArgumentNullException.ThrowIfNull(blocker);
        string? message = blocker.Code switch
        {
            "AB_FORMAT_CONFIGURATION_INVALID" =>
                Pick(text, "Event Buffer Format settings are invalid or unreadable; review and save them in Settings.", "Event Buffer Format 設定無效或無法讀取，請到「設定」檢查並儲存。"),
            CapabilityActionReadinessIssueCodes.AuthoringUnavailable =>
                Pick(text, "The selected workflow is unavailable; choose another workflow.", "所選工作流程目前無法使用，請選擇其他工作流程。"),
            CapabilityActionReadinessIssueCodes.ExecutionNotAdmitted =>
                Pick(text, "The selected workflow cannot run; review the Build status or choose another workflow.", "所選工作流程無法執行，請查看 Build 狀態或選擇其他工作流程。"),
            CapabilityActionReadinessIssueCodes.InputBlocked =>
                Pick(text, "An input is blocking Build; review the input cards and their required actions.", "有輸入阻擋 Build，請查看輸入卡及其處理指示。"),
            CapabilityActionReadinessIssueCodes.InputPending =>
                Pick(text, "Build prerequisites are not ready; check the workflow selection and required inputs.", "Build 所需條件尚未就緒，請確認工作流程選擇及必要輸入。"),
            CapabilityActionReadinessIssueCodes.PostbuildStageAuthorityMissing =>
                Pick(text, "General Replace cannot prepare the required postbuild step; review the selected IC, base BIN, and mappings.", "General Replace 無法準備必要的後處理步驟，請檢查所選 IC、基底 BIN 及對應。"),
            CapabilityActionReadinessIssueCodes.RuntimeDependencyBlocked when
                blocker.RuntimeDependencyIssueCode == ExternalEnvironmentUnavailable =>
                Pick(text, "External tools are unavailable; select Refresh under System activity in Message Center.", "外部工具目前無法使用，請在訊息中心的「系統活動」按「重新整理」。"),
            CapabilityActionReadinessIssueCodes.RuntimeDependencyBlocked =>
                Pick(text, "A required external tool is not ready; select Refresh under System activity in Message Center.", "必要的外部工具尚未就緒，請在訊息中心的「系統活動」按「重新整理」。"),
            CapabilityActionReadinessIssueCodes.RuntimeSnapshotStale =>
                Pick(text, "External tool status is not current; select Refresh under System activity in Message Center.", "外部工具狀態尚未更新，請在訊息中心的「系統活動」按「重新整理」。"),
            _ => null,
        };
        string action = blocker.NextAction switch
        {
            CapabilityReadinessNextAction.SelectAvailableRoute => Pick(text,
                "Select an available route.",
                "請選擇可用路由。"),
            CapabilityReadinessNextAction.LoadRequiredInput => Pick(text,
                "Load the required input.",
                "請載入必要輸入。"),
            CapabilityReadinessNextAction.CorrectInput => Pick(text,
                "Correct or replace the input.",
                "請修正或更換輸入。"),
            CapabilityReadinessNextAction.ReviewConfiguration => Pick(text,
                "Open Settings > Config > Event Buffer Format, correct and save the settings, or reload the repaired file.",
                "請開啟設定 > Config > Event Buffer Format，修正並儲存設定，或重新載入已修復的檔案。"),
            CapabilityReadinessNextAction.ReviewCompilation => Pick(text,
                "Review the compiled route.",
                "請檢查編譯後的路由。"),
            CapabilityReadinessNextAction.RefreshRuntimeDependencies => Pick(text,
                "Refresh runtime dependencies.",
                "請重新整理 runtime dependencies。"),
            _ => throw new ArgumentOutOfRangeException(
                nameof(blocker),
                blocker.NextAction,
                null),
        };
        return message ?? $"{blocker.Message} {action}";
    }

    private static string Pick(ShellTextResources text, string english, string traditionalChinese)
    {
        return text.Language == ShellLanguage.ChineseTraditional ? traditionalChinese : english;
    }
}
