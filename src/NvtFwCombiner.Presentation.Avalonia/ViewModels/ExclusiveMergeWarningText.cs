using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Localized wording for the typed warning of an exclusive merge whose overlapping sources agree.</summary>
internal static class ExclusiveMergeWarningText
{
    internal static (string Title, string Detail)? Find(ShellLanguage language, string code)
    {
        if (code != CompositionIssueCodes.ExecutionExclusiveMergeEqualValues)
        {
            return null;
        }
        var text = ShellTextResources.For(language);
        return (text.Get("ExclusiveMergeTitle"), text.Get("ExclusiveMergeDetail"));
    }
}
