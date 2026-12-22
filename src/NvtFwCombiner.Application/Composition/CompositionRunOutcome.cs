using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

/// <summary>One composition run ends as a completed <see cref="CompositionRunResult"/> or a <see cref="CompositionRefusal"/>.</summary>
public abstract class CompositionRunOutcome
{
    private protected CompositionRunOutcome()
    {
    }
}

/// <summary>A typed refusal returned before a run can complete; it has no report, output bytes or commit receipt.</summary>
public sealed class CompositionRefusal : CompositionRunOutcome
{
    /// <summary>Creates a refusal from one or more issues, kept in order.</summary>
    public CompositionRefusal(IEnumerable<CompositionIssue> issues)
    {
        ArgumentNullException.ThrowIfNull(issues);
        CompositionIssue[] copy = [.. issues];
        Issues = copy.Length == 0
            ? throw new ArgumentException("At least one pre-run issue is required.", nameof(issues))
            : Array.AsReadOnly(copy);
    }

    /// <summary>Gets the issues that prevented the run from completing.</summary>
    public IReadOnlyList<CompositionIssue> Issues { get; }

    /// <summary>Gets every issue code and message in order, joined for one-line display.</summary>
    public string Message => string.Join(" | ", Issues.Select(static issue => $"{issue.Code}: {issue.Message}"));
}
