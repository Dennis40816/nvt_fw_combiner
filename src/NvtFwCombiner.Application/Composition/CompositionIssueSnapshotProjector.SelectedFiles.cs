// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Original selected-file warning, including ordered formatting arguments.</summary>
public sealed record CompositionIssueSelectedFileDetail(CompositionIssue Issue) : CompositionIssueDetail;

public static partial class CompositionIssueSnapshotProjector
{
    /// <summary>Projects only owner-published selected-file warnings; it never reads or classifies a file.</summary>
    internal static CompositionIssueSnapshot ProjectSelectedFileIssues(
        CompositionIssueSnapshotIdentity identity, IReadOnlyList<CompositionIssue> issues)
    {
        ValidateIdentity(identity);
        Dictionary<CompositionIssueCauseRef, CompositionIssueOccurrence> occurrences = [];
        AddSelectedFileIssues(occurrences, identity, issues);
        return new CompositionIssueSnapshot(identity, [.. occurrences.Values], []);
    }

    private static void AddSelectedFileIssues(
        Dictionary<CompositionIssueCauseRef, CompositionIssueOccurrence> occurrences,
        CompositionIssueSnapshotIdentity identity, IReadOnlyList<CompositionIssue>? issues)
    {
        foreach (CompositionIssue issue in issues ?? [])
        {
            if (issue.Code is not (GeneralSelectedFileWarningCodes.Changed or GeneralSelectedFileWarningCodes.Unavailable))
            {
                continue;
            }
            string mappingId = issue.OperationId ??
                throw new ArgumentException("A selected-file warning requires its owner-published row identity.", nameof(issues));
            CompositionIssueLocation location = new(mappingId: mappingId);
            CompositionIssueCauseRef cause = new(CompositionIssueSource.Input, issue.Code, mappingId, Location: location);
            Add(occurrences, identity, cause, cause, issue.Severity,
                new CompositionIssueSelectedFileDetail(issue), [location], new CompositionIssueMappingTarget(mappingId));
        }
    }
}
