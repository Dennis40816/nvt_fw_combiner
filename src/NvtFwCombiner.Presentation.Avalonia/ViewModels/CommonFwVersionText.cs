using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Localized wording for the typed TP FWConfig Common FW map-selection rejections.</summary>
internal static class CommonFwVersionText
{
    /// <summary>Returns the user-facing sentence for a Common FW rejection code, or null for any other code.</summary>
    internal static string? Find(ShellLanguage language, string code)
    {
        var text = ShellTextResources.For(language);
        return code switch
        {
            CompositionIssueCodes.CommonFwVersionBelowMinimum => text.Get("CommonFwVersionBelowMinimum"),
            CompositionIssueCodes.CommonFwVersionRequired => text.Get("CommonFwVersionRequired"),
            _ => null,
        };
    }
}
