// Copyright (c) 2026 Dennis Liu. All rights reserved.
namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Shared localized wording for existing AB authoring diagnostics.</summary>
internal static class AbMergeIssueText
{
    /// <summary>Returns the shared card sentence for a diagnostic code, or a generic Merge sentence for an unknown code.</summary>
    internal static string Sentence(string code, ShellLanguage language)
    {
        // Standard and AB Merge both publish compilation refusals here, so the fallback names no single mode.
        return AuthoringIssueText.Find(language, code) ?? Pick(
            language,
            "Merge cannot compile these inputs. Review the diagnostic code in Merge Issues.",
            "Merge 無法編譯這些輸入，請確認 Merge Issues 中的診斷代碼。");
    }

    /// <summary>Returns the AB sentence for a known AB diagnostic code, or null; <see cref="AuthoringIssueText"/> chains it.</summary>
    internal static string? Find(ShellLanguage language, string code)
    {
        (string english, string chinese)? pair = code switch
        {
            "firmware-config.chip-count-required" => ("The TP IC Count is 0. Set FWConfig Chip_Num to a positive count.", "TP IC Count 為 0，請將 FWConfig Chip_Num 設為正整數。"),
            "firmware-config.chip-count-unreadable" => ("The TP IC Count cannot be read. Select a BIN with a valid FWConfig Backup.", "無法讀取 TP IC Count，請選擇具有有效 FWConfig Backup 的 BIN。"),
            "AB_TP_TOPOLOGY_MISMATCH" => ("TPA and TPB have different IC Counts. Select TP inputs with matching counts.", "TPA 與 TPB 的 IC Count 不同，請選擇 IC Count 相同的 TP 輸入。"),
            "AB_TP_TOPOLOGY_SELECTION_MISMATCH" => ("The selected topology does not match the TP IC Counts. Review the topology or TP inputs.", "所選拓撲與 TP IC Count 不符，請確認拓撲或 TP 輸入。"),
            "AB_TP_SOURCE_GEOMETRY_INVALID" => ("The TP inputs do not share a compatible source layout. Select complete, compatible BINs.", "TP 輸入沒有相容的來源配置，請選擇完整且相容的 BIN。"),
            "AB_FORMAT_MISMATCH" => ("TPA and TPB use different Event Buffer Formats. Select TP inputs with matching formats.", "TPA 與 TPB 的 Event Buffer Format 不同，請選擇格式相同的 TP 輸入。"),
            "AB_FORMAT_NOT_DECLARED" => ("AB format rules are unavailable for this IC. Review the IC profile.", "此 IC 沒有可用的 AB 格式規則，請確認 IC profile。"),
            "AB_FORMAT_CONFIGURATION_INVALID" => ("Save a valid Event Buffer Format configuration before continuing.", "請先儲存有效的 Event Buffer Format 設定。"),
            "AB_FORMAT_PRIMARY_INVALID" => ("The TP primary FWConfig is invalid. Select TP BINs with valid primary FWConfig data.", "TP 主要 FWConfig 無效，請選擇具有有效主要 FWConfig 資料的 TP BIN。"),
            "AB_FORMAT_TOPOLOGY_REQUIRED" => ("Select the AB topology before continuing.", "請先選擇 AB 拓撲。"),
            "AB_FORMAT_TOPOLOGY_UNEXPECTED" => ("This IC does not accept a topology selection. Review the IC selection.", "此 IC 不接受拓撲選項，請確認所選 IC。"),
            "AB_FORMAT_MAP_UNAVAILABLE" => ("No unique AB layout matches the format and topology. Review the IC profile.", "沒有唯一的 AB 配置符合格式與拓撲，請確認 IC profile。"),
            "AB_FORMAT_INPUT_INVALID" => ("The selected inputs do not match the AB input mode. Select the required inputs again.", "所選輸入與 AB 輸入模式不符，請重新選擇所需輸入。"),
            "AB_FORMAT_ROUTE_UNAVAILABLE" => ("The detected AB format has no unique output route. Review the IC profile.", "偵測到的 AB 格式沒有唯一的輸出路徑，請確認 IC profile。"),
            "AB_FORMAT_ROUTE_MISMATCH" => ("The compiled AB layout differs from the admitted format. Inspect the inputs again.", "編譯的 AB 配置與通過檢查的格式不同，請重新檢查輸入。"),
            "AB_FORMAT_PUBLICATION_STALE" => ("The AB profile changed during inspection. Inspect the inputs again.", "AB profile 在檢查期間已變更，請重新檢查輸入。"),
            _ => null,
        };
        return pair is { } known ? Pick(language, known.english, known.chinese) : null;
    }

    private static string Pick(ShellLanguage language, string english, string chinese)
    {
        return language == ShellLanguage.ChineseTraditional ? chinese : english;
    }
}
