using System.Collections.ObjectModel;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal static class WorkflowSelectorProjection
{
    internal static string Mode(ShellPage page, string selectedMode, Func<string, bool> isAuthorable)
    {
        ArgumentNullException.ThrowIfNull(isAuthorable);
        return !string.IsNullOrWhiteSpace(selectedMode) && isAuthorable(selectedMode)
            ? selectedMode
            : WorkflowPageModeCatalog.ForPage(page).FirstOrDefault(isAuthorable) ?? string.Empty;
    }

    internal static ReadOnlyCollection<string> WorkflowIcChoices(
        CapabilitySelectorPublication publication,
        string workflowId)
    {
        ArgumentNullException.ThrowIfNull(publication);
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowId);
        return Array.AsReadOnly(publication.IcIds
            .Where(icId => publication.IsWorkflowAuthorable(icId, workflowId))
            .ToArray());
    }

    internal static ReadOnlyCollection<string> PageIcChoices(
        CapabilitySelectorPublication publication,
        ShellPage page)
    {
        ArgumentNullException.ThrowIfNull(publication);
        IReadOnlyList<string> workflowIds = WorkflowPageModeCatalog.ForPage(page);
        return Array.AsReadOnly(publication.IcIds
            .Where(icId => workflowIds.Any(workflowId =>
                publication.IsWorkflowAuthorable(icId, workflowId)))
            .ToArray());
    }

    internal static string Number(
        CapabilitySelectorPublication publication,
        string icId,
        string preferredToken,
        string? workflowId)
    {
        ArgumentNullException.ThrowIfNull(publication);
        return string.IsNullOrWhiteSpace(icId)
            ? string.Empty
            : Number(UiCompositionRunner.GetNumberSelectionChoices(
            publication, icId, NumberWorkflowScope(workflowId)), preferredToken);
    }

    internal static IcNumberChoiceViewModel? FindNumberChoice(
        IReadOnlyList<IcNumberChoiceViewModel> choices, string token)
    {
        return choices.FirstOrDefault(choice => choice.Token == token);
    }

    internal static string Number(
        IReadOnlyList<IcNumberChoiceViewModel> choices, string preferredToken, bool preferSingleChip = true)
    {
        return FindNumberChoice(choices, preferredToken)?.Token ??
            (preferSingleChip ? FindNumberChoice(choices, IcNumberSelectionTokens.SingleChip)?.Token : null) ??
            (choices.Count > 0 ? choices[0].Token : string.Empty);
    }

    internal static string? NumberWorkflowScope(string? workflowId)
    {
        return workflowId is ExperienceIds.AbMerge or ExperienceIds.CtrlRamReplace
            ? workflowId
            : null;
    }

    internal static string ContextIc(
        CapabilitySelectorPublication publication,
        string? candidate,
        ShellPage page)
    {
        ReadOnlyCollection<string> choices = PageIcChoices(publication, page);
        return !string.IsNullOrWhiteSpace(candidate) &&
            choices.Contains(candidate, StringComparer.Ordinal)
                ? candidate
            : !string.IsNullOrWhiteSpace(publication.DefaultIcId) &&
            choices.Contains(publication.DefaultIcId, StringComparer.Ordinal)
                ? publication.DefaultIcId
                : choices.Count > 0
                    ? choices[0]
                    : string.Empty;
    }
}

/// <summary>Immutable Presentation-owned workflow membership and order for each authoring page.</summary>
internal static class WorkflowPageModeCatalog
{
    private static readonly ReadOnlyCollection<string> s_merge = Array.AsReadOnly(
    [
        ExperienceIds.StandardMerge,
        ExperienceIds.AbMerge,
        ExperienceIds.GeneralMerge,
    ]);
    private static readonly ReadOnlyCollection<string> s_replace = Array.AsReadOnly(
    [
        ExperienceIds.CtrlRamReplace,
    ]);

    internal static ReadOnlyCollection<string> ForPage(ShellPage page)
    {
        return page switch
        {
            ShellPage.Merge => s_merge,
            ShellPage.Replace => s_replace,
            ShellPage.Home or ShellPage.HexEditor => throw new ArgumentException(
                "Workflow page expected.",
                nameof(page)),
            _ => throw new InvalidOperationException("Unknown shell page."),
        };
    }
}
