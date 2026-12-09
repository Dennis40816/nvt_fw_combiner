namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Localized wording for the typed TP FWConfig Common FW map-selection rejections.</summary>
internal static class CommonFwVersionText
{
    internal const string RequiredCode = "profile.v2.compile.common-fw-version-required";
    internal const string BelowMinimumCode = "profile.v2.compile.common-fw-version-below-minimum";

    /// <summary>Returns the user-facing sentence for a Common FW rejection code, or null for any other code.</summary>
    internal static string? Find(ShellLanguage language, string code)
    {
        bool chinese = language == ShellLanguage.ChineseTraditional;
        return code switch
        {
            BelowMinimumCode => chinese
                ? "TP FWConfig 的 Common FW 版本必須至少為 1.0.0。"
                : "TP FWConfig Common FW version must be at least 1.0.0.",
            RequiredCode => chinese
                ? "無法讀取 TP FWConfig 的 Common FW 版本。"
                : "The TP FWConfig Common FW version could not be read.",
            _ => null,
        };
    }
}
