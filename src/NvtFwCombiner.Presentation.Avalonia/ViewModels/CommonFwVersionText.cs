namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Localized wording for the typed TP FWConfig Common FW map-selection rejections.</summary>
internal static class CommonFwVersionText
{
    internal const string RequiredCode = "profile.v2.compile.common-fw-version-required";
    internal const string BelowMinimumCode = "profile.v2.compile.common-fw-version-below-minimum";

    /// <summary>Returns the user-facing sentence for a Common FW rejection code, or null for any other code.</summary>
    internal static string? Find(ShellLanguage language, string code)
    {
        var text = ShellTextResources.For(language);
        return code switch
        {
            BelowMinimumCode => text.Get("CommonFwVersionBelowMinimum"),
            RequiredCode => text.Get("CommonFwVersionRequired"),
            _ => null,
        };
    }
}
