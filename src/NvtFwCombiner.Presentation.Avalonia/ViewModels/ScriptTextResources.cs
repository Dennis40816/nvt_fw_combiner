using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Bilingual copy for the optional script settings surface.</summary>
internal sealed class ScriptTextResources(ShellLanguage language)
{
    private readonly ShellTextResources _text = ShellTextResources.For(language);
    public string Navigation => _text.SelectLanguage("Scripts", "指令碼");
    public string Globals => _text.SelectLanguage("Global scripts", "全域指令碼");
    public string Explanation => _text.SelectLanguage("Run in this order after every custom rule. Built-in rules never run them.", "每個自訂規則之後依此順序執行。內建規則不會執行這些指令碼。");
    public string Add => _text.SelectLanguage("＋ Add script", "＋ 新增指令碼");
    public string Script => _text.SelectLanguage("Script", "指令碼");
    public string Permission => _text.SelectLanguage("Permission", "權限");
    public string Timeout => _text.SelectLanguage("Timeout", "逾時");
    public string Allowed => _text.SelectLanguage("Allowed", "已允許");
    public string Asks => _text.SelectLanguage("⚠ Asks on next run", "⚠ 下次執行時詢問");
    public string Drag => _text.SelectLanguage("Drag to reorder (Alt+Up, Alt+Down)", "拖曳以調整順序（Alt+Up、Alt+Down）");
    public string Remove => _text.SelectLanguage("Remove from global scripts", "從全域指令碼清單移除");
    public string Interpreter => _text.SelectLanguage("Interpreter", "解譯器");
    public string Version => _text.SelectLanguage("Version", "版本");
    public string Interpreters => _text.SelectLanguage("Interpreters", "解譯器");
    public string InterpreterSettingsUnavailable => _text.SelectLanguage("Interpreter settings are not enabled yet.", "解譯器設定尚未啟用。");
    public string Unavailable => _text.SelectLanguage("Unavailable", "無法使用");
    public string Loading => _text.SelectLanguage("Loading scripts…", "正在載入指令碼…");
    public string Empty => _text.SelectLanguage("No global scripts.", "尚無全域指令碼。");
    public string ExecutionDisabled => _text.SelectLanguage("Scripts do not run yet.", "指令碼目前不會執行。");
    public string StaleReloaded => _text.SelectLanguage("The script list changed. Reloaded the latest list.", "指令碼清單已變更。已重新載入最新清單。");
    public string MissingInterpreter => _text.SelectLanguage("An interpreter required by a global script is unavailable.", "全域指令碼所需的解譯器無法使用。");
    public string Automatic => _text.SelectLanguage("Automatic", "自動探索");
    public string BrowseInterpreter => _text.SelectLanguage("Choose interpreter EXE", "選擇解譯器 EXE");
    public string ClearInterpreter => _text.SelectLanguage("Clear interpreter path", "清除解譯器路徑");
    public string Save => _text.SelectLanguage("Save", "儲存");
    public string Cancel => _text.SelectLanguage("Cancel", "取消");
    public string InterpreterSettingsReloaded => _text.SelectLanguage("Interpreter settings changed. Reloaded the latest settings.", "解譯器設定已變更。已重新載入最新設定。");

    public string Failure(UserScriptStoreFailure failure)
    {
        return failure switch
        {
            UserScriptStoreFailure.InvalidName => _text.SelectLanguage("Choose a .py or .ps1 script.", "請選擇 .py 或 .ps1 指令碼。"),
            UserScriptStoreFailure.NameCaseConflict => _text.SelectLanguage("A script name differs only in case.", "指令碼名稱僅大小寫不同。"),
            UserScriptStoreFailure.UnsafePath => _text.SelectLanguage("This script location is unsafe.", "此指令碼位置不安全。"),
            UserScriptStoreFailure.TooLarge => _text.SelectLanguage("The script is too large.", "指令碼過大。"),
            UserScriptStoreFailure.NotFound => _text.SelectLanguage("The script is unavailable.", "無法取得指令碼。"),
            UserScriptStoreFailure.HashMismatch => _text.SelectLanguage("The script has changed.", "指令碼已變更。"),
            UserScriptStoreFailure.InvalidApprovalDocument => _text.SelectLanguage("Script permissions could not be read.", "無法讀取指令碼權限。"),
            UserScriptStoreFailure.Unavailable => _text.SelectLanguage("Script storage is unavailable.", "指令碼儲存空間無法使用。"),
            UserScriptStoreFailure.StaleRevision => _text.SelectLanguage("The script list changed. Reload it before editing.", "指令碼清單已變更。請重新載入後再編輯。"),
            UserScriptStoreFailure.DuplicateScript => _text.SelectLanguage("The script is already in this list.", "指令碼已在清單中。"),
            UserScriptStoreFailure.InvalidTimeout => _text.SelectLanguage("Enter a whole number from 1 to 600 seconds.", "請輸入 1 至 600 秒的整數。"),
            UserScriptStoreFailure.InterpreterNotFound => _text.SelectLanguage("The interpreter is unavailable.", "解譯器無法使用。"),
            UserScriptStoreFailure.InterpreterLanguageMismatch => _text.SelectLanguage("The interpreter language does not match.", "解譯器語言不符。"),
            UserScriptStoreFailure.InUse => _text.SelectLanguage("The script is in use.", "指令碼使用中。"),
            UserScriptStoreFailure.InvalidGlobals => _text.SelectLanguage("The global script list could not be saved.", "無法儲存全域指令碼清單。"),
            UserScriptStoreFailure.InvalidInterpreterPath => _text.SelectLanguage("The interpreter path is not valid.", "解譯器路徑無效。"),
            _ => failure.ToString(),
        };
    }
}
