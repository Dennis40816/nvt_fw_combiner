// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Globalization;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Only component-owned text is localized; supplied content is preserved verbatim.</summary>
internal sealed class IssueListTextResources(ShellLanguage language)
{
    private readonly ShellTextResources _text = ShellTextResources.For(language);
    internal string Title => _text.SelectLanguage("Issues", "問題");
    internal string Selected => _text.SelectLanguage("Selected", "已選取");
    internal string NotSelected => _text.SelectLanguage("Not selected", "未選取");

    internal string Severity(IssueListSeverity severity)
    {
        return severity switch
        {
            IssueListSeverity.Error => _text.SelectLanguage("Error", "錯誤"),
            IssueListSeverity.Warning => _text.SelectLanguage("Warning", "警告"),
            _ => throw new ArgumentOutOfRangeException(nameof(severity)),
        };
    }

    internal string Summary(IssueListSeverity severity, long count)
    {
        string label = severity switch
        {
            IssueListSeverity.Error => _text.SelectLanguage("Errors", "錯誤"),
            IssueListSeverity.Warning => _text.SelectLanguage("Warnings", "警告"),
            _ => throw new ArgumentOutOfRangeException(nameof(severity)),
        };
        return $"{label}: {count.ToString(CultureInfo.InvariantCulture)}";
    }

    internal string IssueName(IssueListItem issue, bool selected)
    {
        string[] multiplicity = issue.OccurrenceCount > 1 ? [Multiplicity(issue.OccurrenceCount)] : [];
        IReadOnlyList<string> details = selected ? issue.DetailLines : [];
        string[] lines = [Severity(issue.Severity), issue.Sentence, .. multiplicity, .. issue.LocationChips, .. details];
        return string.Join(" · ", lines);
    }

    internal static string Multiplicity(int count)
    {
        return $"×{count.ToString(CultureInfo.InvariantCulture)}";
    }
}
