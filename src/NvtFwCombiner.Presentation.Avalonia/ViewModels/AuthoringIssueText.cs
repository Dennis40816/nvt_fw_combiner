using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>The one lookup for localized authoring-issue sentences shown on input cards; each code family keeps its own text class.</summary>
internal static class AuthoringIssueText
{
    /// <summary>Returns the user-facing sentence for a known authoring-issue code, or null to keep the raw diagnostic.</summary>
    internal static string? Find(ShellLanguage language, string code)
    {
        return CommonFwVersionText.Find(language, code) ?? AbMergeIssueText.Find(language, code);
    }

    /// <summary>
    /// Returns the sentence of an issue that publishes its own arguments (a short DP for LDC, or a Common FW rejection), or null. A CtrlRAM
    /// postbuild refusal keeps its own code, which also covers other refusals. An AB refusal also publishes its
    /// bank, which stays in front of the sentence.
    /// </summary>
    internal static string? FindPublished(ShellLanguage language, CompositionIssue issue)
    {
        return issue.Arguments switch
        {
            [_, _] when issue.Code == CompositionIssueCodes.StandardLdcDpTooShort =>
                ShellTextResources.For(language).Get("StandardLdcDpTooShort"),
            [{ } fill] when issue.Code == CompositionPlanningIssueCodes.MergeFillDisabled =>
                ShellTextResources.For(language).FormatInvariant("MergeFillByteDisabled", fill),
            [{ } reason] => CommonFwVersionText.Find(language, reason),
            [{ } reason, { } bank] => CommonFwVersionText.Find(language, reason) is { } sentence
                ? $"{bank}: {sentence}"
                : null,
            _ => null,
        };
    }
}
