using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Bilingual copy for the optional script settings surface.</summary>
internal sealed class ScriptTextResources(ShellLanguage language)
{
    private string Pick(string english, string chinese)
    {
        return language == ShellLanguage.ChineseTraditional ? chinese : english;
    }

    public string Navigation => Pick("Scripts", "指令碼");
    public string Globals => Pick("Global scripts", "全域指令碼");
    public string Explanation => Pick("Run in this order after every custom rule. Built-in rules never run them.", "每個自訂規則之後依此順序執行。內建規則不會執行這些指令碼。");
    public string Add => Pick("＋ Add script", "＋ 新增指令碼");
    public string Script => Pick("Script", "指令碼");
    public string Permission => Pick("Permission", "權限");
    public string Timeout => Pick("Timeout", "逾時");
    public string Allowed => Pick("Allowed", "已允許");
    public string Asks => Pick("⚠ Asks on next run", "⚠ 下次執行時詢問");
    public string Drag => Pick("Drag to reorder (Alt+Up, Alt+Down)", "拖曳以調整順序（Alt+Up、Alt+Down）");
    public string Remove => Pick("Remove from global scripts", "從全域指令碼清單移除");
    public string Interpreter => Pick("Interpreter", "解譯器");
    public string Version => Pick("Version", "版本");
    public string Interpreters => Pick("Interpreters", "解譯器");
    public string InterpreterSettingsUnavailable => Pick("Interpreter settings are not enabled yet.", "解譯器設定尚未啟用。");
    public string Unavailable => Pick("Unavailable", "無法使用");
    public string Loading => Pick("Loading scripts…", "正在載入指令碼…");
    public string Empty => Pick("No global scripts.", "尚無全域指令碼。");
    public string ExecutionDisabled => Pick("Scripts do not run yet.", "指令碼目前不會執行。");
    public string StaleReloaded => Pick("The script list changed. Reloaded the latest list.", "指令碼清單已變更。已重新載入最新清單。");
    public string MissingInterpreter => Pick("An interpreter required by a global script is unavailable.", "全域指令碼所需的解譯器無法使用。");
    public string Automatic => Pick("Automatic", "自動探索");
    public string BrowseInterpreter => Pick("Choose interpreter EXE", "選擇解譯器 EXE");
    public string ClearInterpreter => Pick("Clear interpreter path", "清除解譯器路徑");
    public string Save => Pick("Save", "儲存");
    public string Cancel => Pick("Cancel", "取消");
    public string InterpreterSettingsReloaded => Pick("Interpreter settings changed. Reloaded the latest settings.", "解譯器設定已變更。已重新載入最新設定。");

    public string Failure(UserScriptStoreFailure failure)
    {
        return failure switch
        {
            UserScriptStoreFailure.InvalidName => Pick("Choose a .py or .ps1 script.", "請選擇 .py 或 .ps1 指令碼。"),
            UserScriptStoreFailure.NameCaseConflict => Pick("A script name differs only in case.", "指令碼名稱僅大小寫不同。"),
            UserScriptStoreFailure.UnsafePath => Pick("This script location is unsafe.", "此指令碼位置不安全。"),
            UserScriptStoreFailure.TooLarge => Pick("The script is too large.", "指令碼過大。"),
            UserScriptStoreFailure.NotFound => Pick("The script is unavailable.", "無法取得指令碼。"),
            UserScriptStoreFailure.HashMismatch => Pick("The script has changed.", "指令碼已變更。"),
            UserScriptStoreFailure.InvalidApprovalDocument => Pick("Script permissions could not be read.", "無法讀取指令碼權限。"),
            UserScriptStoreFailure.Unavailable => Pick("Script storage is unavailable.", "指令碼儲存空間無法使用。"),
            UserScriptStoreFailure.StaleRevision => Pick("The script list changed. Reload it before editing.", "指令碼清單已變更。請重新載入後再編輯。"),
            UserScriptStoreFailure.DuplicateScript => Pick("The script is already in this list.", "指令碼已在清單中。"),
            UserScriptStoreFailure.InvalidTimeout => Pick("Enter a whole number from 1 to 600 seconds.", "請輸入 1 至 600 秒的整數。"),
            UserScriptStoreFailure.InterpreterNotFound => Pick("The interpreter is unavailable.", "解譯器無法使用。"),
            UserScriptStoreFailure.InterpreterLanguageMismatch => Pick("The interpreter language does not match.", "解譯器語言不符。"),
            UserScriptStoreFailure.InUse => Pick("The script is in use.", "指令碼使用中。"),
            UserScriptStoreFailure.InvalidGlobals => Pick("The global script list could not be saved.", "無法儲存全域指令碼清單。"),
            UserScriptStoreFailure.InvalidInterpreterPath => Pick("The interpreter path is not valid.", "解譯器路徑無效。"),
            _ => failure.ToString(),
        };
    }
}
