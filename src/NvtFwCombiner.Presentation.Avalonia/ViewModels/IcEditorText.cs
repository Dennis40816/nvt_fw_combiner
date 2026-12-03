using NvtFwCombiner.Application.UiPorts;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed class IcEditorText(bool chinese)
{
    public string Title => Pick("IC files", "IC 檔案");
    public string Search => Pick("Search IC", "搜尋 IC");
    public string Modified => Pick("Modified", "已修改");
    public string Issues => Pick("Issues", "問題");
    public string Reason => Pick("Reason", "原因");
    public string Save => Pick("Save", "儲存");
    public string Discard => Pick("Discard changes", "捨棄變更");
    public string Restore => Pick("Restore built-in…", "還原內建值…");
    public string RestoreField => Pick("Restore field", "還原欄位");
    public string Cancel => Pick("Cancel", "取消");
    public string Close => Pick("Close", "關閉");
    public string Reload => Pick("Reload", "重新載入");
    public string DiscardQuestion => Pick("Discard unsaved changes?", "捨棄尚未儲存的變更？");
    public string RestoreQuestion => Pick("Restore built-in values and discard unsaved edits?", "還原內建值並捨棄尚未儲存的變更？");
    public string Saved => Pick("Saved", "已儲存");
    public string Validating => Pick("Save · validating…", "儲存 · 驗證中…");
    public string Working => Pick("Save · working…", "儲存 · 處理中…");
    public string NoEdits => Pick("Save · no changes", "儲存 · 沒有變更");
    public string MissingReason => Pick("Save · enter a reason", "儲存 · 請填寫原因");
    public string InvalidNumber => Pick("Enter a number.", "請輸入數字。");
    public string Changed => Pick("Modified", "已修改");
    /// <summary>The exit confirmation text while this editor holds an unsaved draft.</summary>
    public string ExitDetail => Pick(
        "Exiting closes this session and stops any active work. Unsaved IC file editor and Hex Editor changes will be lost. Source files will not be deleted.",
        "離開會結束本次操作並停止進行中的工作；IC 檔案編輯器與 Hex Editor 尚未儲存的修改將遺失，不會刪除來源檔案。");

    public string Errors(int count)
    {
        return chinese ? $"儲存 · 請先修正 {count} 個錯誤" : $"Save · fix {count} error{(count == 1 ? string.Empty : "s")} first";
    }

    public string SaveBlocked(string kind)
    {
        return kind switch
        {
            "Invalid" => Pick("Save · invalid", "儲存 · 資料無效"),
            "BaseChanged" => Pick("Save · reload first", "儲存 · 請先重新載入"),
            "CannotWrite" => Pick("Save · cannot write", "儲存 · 無法寫入"),
            "NotFound" => Pick("Save · file not found", "儲存 · 找不到檔案"),
            _ => Pick("Save · unavailable", "儲存 · 無法使用"),
        };
    }

    public string Label(string key)
    {
        return key switch
        {
            "ic.field.ic" => "IC",
            "ic.field.size" => Pick("Size", "大小"),
            "ic.field.read-only" => Pick("Read only", "唯讀"),
            "ic.field.output-sizes" => Pick("Output sizes", "輸出大小"),
            "ic.field.ic-number" => Pick("IC number", "IC 數量"),
            "ic.field.regions" => Pick("Regions", "區域"),
            "ic.field.region" => Pick("Region", "區域"),
            "ic.field.start" => Pick("Start", "起點"),
            "ic.field.end" => Pick("End (last byte)", "終點（最後位元組）"),
            "ic.field.access" => Pick("Access", "存取"),
            "ic.field.merge-steps" => Pick("Merge steps", "合併步驟"),
            "ic.field.inputs" => Pick("Inputs", "輸入"),
            "ic.field.fields" => Pick("Fields", "欄位"),
            "ic.field.crc" => "CRC",
            "ic.field.file-name" => Pick("File name", "檔名"),
            _ => key,
        };
    }

    public string Message(UiPortMessage message)
    {
        string text = message.Code switch
        {
            "ic.change.DuplicateTarget" => Pick("Field edited twice.", "欄位重複編輯。"),
            "ic.change.UnknownId" => Pick("Field not found.", "找不到欄位。"),
            "ic.change.ForbiddenTarget" => Pick("Field is read only.", "欄位為唯讀。"),
            "ic.change.WrongType" => Pick("Incorrect value type.", "數值型別錯誤。"),
            "ic.change.MissingReason" => Pick("Enter a reason.", "請填寫原因。"),
            "ic.change.SourceValidation" => Pick("Value is invalid.", "數值無效。"),
            "ic.change.InvalidPath" => Pick("Invalid file path.", "檔案路徑無效。"),
            "ic.change.UserSchemaForbidden" => Pick("User schema is not allowed.", "不允許使用者結構描述。"),
            "ic.change.OverrideOutsideUserFolder" => Pick("Override is outside the user folder.", "覆寫檔不在使用者資料夾。"),
            "ic.change.UnsupportedSchemaVersion" => Pick("Unsupported schema version.", "不支援此結構版本。"),
            "ic.change.AmbiguousSetting" => Pick("Setting is ambiguous.", "設定不明確。"),
            "ic.change.MissingBaseHash" => Pick("Base stamp is missing.", "缺少基底識別碼。"),
            "ic.change.BaseChanged" => Pick("Built-in base changed.", "內建基底已變更。"),
            "ic.change.HashMismatch" => Pick("Base stamp does not match · reload to continue.", "基底識別碼不符 · 請重新載入。"),
            "ic.field.read-only" => Pick("Read only", "唯讀"),
            "ic.file.not-found" => Pick("File not found.", "找不到檔案。"),
            "ic.file.unavailable" => Pick("File unavailable.", "檔案無法使用。"),
            "ic.write.access-denied" => Pick("Write access denied.", "沒有檔案寫入權限。"),
            "ic.write.disk-full" => Pick("Disk is full.", "磁碟空間不足。"),
            "ic.write.unavailable" => Pick("File cannot be written now.", "目前無法寫入檔案。"),
            "ic.edit.cancelled" or "ic.reload.cancelled" => Pick("Cancelled.", "已取消。"),
            "ic.edit.unavailable" => Pick("Editor unavailable.", "編輯器無法使用。"),
            "ic.edit.cannot-write" => Pick("Cannot write file.", "無法寫入檔案。"),
            _ => message.Code,
        };
        return message.Arguments.Count == 0 ? text : text + " · " + string.Join(" · ",
            message.Arguments.OrderBy(static pair => pair.Key, StringComparer.Ordinal)
                .Select(static pair => pair.Key + ": " + IcEditorField.Format(pair.Value)));
    }

    public string Result(string kind)
    {
        return kind switch
        {
            "Invalid" => Pick("Invalid", "無效"),
            "BaseChanged" => Pick("Base changed · reload to continue.", "基底已變更 · 請重新載入。"),
            "CannotWrite" => Pick("Cannot write", "無法寫入"),
            "NotFound" => Pick("Not found", "找不到資料"),
            "Unavailable" => Pick("Unavailable", "無法使用"),
            _ => kind,
        };
    }

    private string Pick(string english, string traditionalChinese)
    {
        return chinese ? traditionalChinese : english;
    }
}
