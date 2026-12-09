namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>The one lookup for localized authoring-issue sentences shown on input cards; each code family keeps its own text class.</summary>
internal static class AuthoringIssueText
{
    /// <summary>Returns the user-facing sentence for a known authoring-issue code, or null to keep the raw diagnostic.</summary>
    internal static string? Find(ShellLanguage language, string code)
    {
        return CommonFwVersionText.Find(language, code) ?? AbMergeIssueText.Find(language, code);
    }
}
