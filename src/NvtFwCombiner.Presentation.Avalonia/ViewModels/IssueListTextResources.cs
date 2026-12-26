// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Globalization;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Only component-owned text is localized; supplied content is preserved verbatim.</summary>
internal sealed class IssueListTextResources(ShellLanguage language)
{
    private readonly ShellTextResources _text = ShellTextResources.For(language);
    internal string Title => _text.Get("IssuesLabel");
    internal string Selected => _text.Get("IssueListSelected");
    internal string NotSelected => _text.Get("IssueListNotSelected");

    internal string Severity(IssueListSeverity severity)
    {
        return severity switch
        {
            IssueListSeverity.Error => _text.Get("ErrorLabel"),
            IssueListSeverity.Warning => _text.Get("WarningLabel"),
            _ => throw new ArgumentOutOfRangeException(nameof(severity)),
        };
    }

    internal string Summary(IssueListSeverity severity, long count)
    {
        string label = severity switch
        {
            IssueListSeverity.Error => _text.Get("ErrorsLabel"),
            IssueListSeverity.Warning => _text.Get("WarningsLabel"),
            _ => throw new ArgumentOutOfRangeException(nameof(severity)),
        };
        return $"{label}: {count.ToString(CultureInfo.InvariantCulture)}";
    }

    internal string IssueName(IssueListItem issue, bool selected)
    {
        string[] multiplicity = issue.IsRepeated ? [issue.Multiplicity] : [];
        IReadOnlyList<string> details = selected && !issue.HasMessage ? issue.DetailLines : [];
        string[] lines = [Severity(issue.Severity), issue.Message?.Tooltip ?? issue.Sentence, .. multiplicity, .. issue.LocationChips, .. details];
        return string.Join(" · ", lines);
    }

    internal static string Multiplicity(int count)
    {
        return $"×{count.ToString(CultureInfo.InvariantCulture)}";
    }
}
