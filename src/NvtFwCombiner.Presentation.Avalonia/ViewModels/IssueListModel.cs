// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Collections.ObjectModel;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>A host-supplied display snapshot. It neither classifies nor merges issues.</summary>
internal sealed class IssueListModel
{
    public IssueListModel(IEnumerable<IssueListItem> issues)
    {
        ArgumentNullException.ThrowIfNull(issues);
        IssueListItem[] snapshot = [.. issues.OrderBy(static issue => issue?.Severity)];
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (IssueListItem issue in snapshot)
        {
            ArgumentNullException.ThrowIfNull(issue);
            if (!keys.Add(issue.Key))
            {
                throw new ArgumentException("Issue keys must be unique.", nameof(issues));
            }
            if (issue.IsError) { ErrorCount += issue.OccurrenceCount; }
            else { WarningCount += issue.OccurrenceCount; }
        }
        Issues = Array.AsReadOnly(snapshot);
    }

    public IReadOnlyList<IssueListItem> Issues { get; }

    public long ErrorCount { get; }
    public long WarningCount { get; }
}

/// <summary>Already worded by the host; chips and detail lines are opaque text.</summary>
internal sealed class IssueListItem
{
    public IssueListItem(string key, IssueListSeverity severity, string sentence,
        IEnumerable<string> locationChips, int occurrenceCount, IEnumerable<string> detailLines)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentException.ThrowIfNullOrWhiteSpace(sentence);
        if (!Enum.IsDefined(severity))
        {
            throw new ArgumentOutOfRangeException(nameof(severity));
        }
        ArgumentOutOfRangeException.ThrowIfLessThan(occurrenceCount, 1);
        Key = key;
        Severity = severity;
        Sentence = sentence;
        LocationChips = CopyLines(locationChips);
        OccurrenceCount = occurrenceCount;
        DetailLines = CopyLines(detailLines);
    }

    public string Key { get; }
    public IssueListSeverity Severity { get; }
    public bool IsError => Severity == IssueListSeverity.Error;
    public string IconPath => IssueCardViewModel.SeverityIconPath(IsError);
    public string Sentence { get; }
    public IssueMessage? Message { get; internal set; }
    public bool HasMessage => Message is not null;
    public string Chevron => HasMessage ? "⌄" : "›";
    public IReadOnlyList<string> LocationChips { get; }
    // One chip beside a located message repeats line two. Otherwise the chips are what names the inputs.
    public bool ShowsLocationChips => LocationChips.Count > (Message?.LocationText is null ? 0 : 1);
    public int OccurrenceCount { get; }
    public bool IsRepeated => OccurrenceCount > 1;
    public string Multiplicity => IssueListTextResources.Multiplicity(OccurrenceCount);
    public IReadOnlyList<string> DetailLines { get; }
    public string? DiagnosticTooltip => HasMessage ? string.Join(Environment.NewLine, DetailLines) : null;
    public IReadOnlyList<IssueListHexLocation> HexLocations { get; internal set; } = [];

    private static ReadOnlyCollection<string> CopyLines(IEnumerable<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        string[] snapshot = [.. lines];
        Array.ForEach(snapshot, static line => ArgumentNullException.ThrowIfNull(line));
        return Array.AsReadOnly(snapshot);
    }
}

internal enum IssueListSeverity
{
    Error,
    Warning,
}

internal sealed record IssueListHexLocation(string Label, string Tooltip, Action Open)
{
    public string AccessibleName => $"{Tooltip} · {Label}";
}

internal sealed record IssueMessage(string Headline, string? ValuePrefix, string? EmphasizedValue,
    string? ValueSuffix, string? LocationText, IssueListHexLocation? ViewInHex, string Action, string Code)
{
    internal string Detail { get; init; } = string.Empty;
    public string? ValueSentence => ValuePrefix is null ? null : ValuePrefix + EmphasizedValue + ValueSuffix;
    internal string FactLine => string.Join(" · ", new[] { LocationText, ValueSentence }.OfType<string>());
    // Only a location with a hex link has a box of its own, for the eye button. Otherwise it opens line two.
    public string? BoxText => ViewInHex is null ? null : LocationText;
    public string? LineStart => ViewInHex is not null || LocationText is null ? ValuePrefix
        : ValuePrefix is null ? LocationText : LocationText + " · " + ValuePrefix;
    public bool HasLine => LineStart is not null;
    public string Tooltip => string.Join(Environment.NewLine,
        new[] { Headline, ValueSentence, LocationText, Action }.Where(static part => !string.IsNullOrEmpty(part)));
}
