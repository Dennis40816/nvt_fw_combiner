// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests;

/// <summary>Typed selected-file warnings preserve immutable facts and exact publication scope.</summary>
public sealed class SelectedFileWarningContractTests
{
    /// <summary>Arguments are copied once and cannot be mutated through the published collection.</summary>
    [Fact]
    public void IssueArgumentsRetainAnImmutableSnapshot()
    {
        string[] arguments = ["row", "source.bin", "aaaaaaaaaaaa", "bbbbbbbbbbbb"];
        CompositionIssue issue = new(GeneralSelectedFileWarningCodes.Changed, "Changed.", "row",
            CompositionIssueSeverity.Warning, arguments: arguments);
        arguments[0] = "changed";

        Assert.Equal(["row", "source.bin", "aaaaaaaaaaaa", "bbbbbbbbbbbb"], issue.Arguments);
        _ = Assert.Throws<NotSupportedException>(() => ((IList<string>)issue.Arguments)[0] = "changed");
        Assert.Empty(new CompositionIssue("other", "Other.").Arguments);
    }

    /// <summary>Combined screen projection keeps each row and its original typed warning without blocking readiness.</summary>
    [Fact]
    public void CombinedProjectionRetainsSelectedFileDetailsAndMappingTargets()
    {
        CompositionIssueSnapshotIdentity identity = Identity();
        CapabilityActionAvailability availability = new([]);
        CompositionIssue first = Warning("first-row", GeneralSelectedFileWarningCodes.Changed);
        CompositionIssue second = Warning("second-row", GeneralSelectedFileWarningCodes.Unavailable);
        IReadOnlyList<CompositionIssue> issues = [first, second, new("unrelated", "Other.")];

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity, new(identity, availability), [],
            selectedFileIssues: new(identity, issues));

        Assert.Equal(2, snapshot.WarningOccurrenceCount);
        Assert.DoesNotContain(snapshot.Occurrences, static occurrence => occurrence.Severity == CompositionIssueSeverity.Error);
        Assert.Empty(snapshot.PendingReasons);
        Assert.Equal(["first-row", "second-row"], snapshot.Occurrences.Select(static occurrence => occurrence.OccurrenceId.Cause.SubjectId));
        Assert.All(snapshot.Occurrences, occurrence =>
        {
            CompositionIssueSelectedFileDetail detail = Assert.IsType<CompositionIssueSelectedFileDetail>(Assert.Single(occurrence.References).Detail);
            Assert.Contains(detail.Issue, issues);
            Assert.Equal(CompositionIssueSeverity.Warning, occurrence.Severity);
            Assert.Equal(detail.Issue.OperationId, Assert.Single(Assert.Single(occurrence.References).Locations).MappingId);
            Assert.Equal(detail.Issue.OperationId, Assert.IsType<CompositionIssueMappingTarget>(occurrence.NavigationTarget).MappingId);
            Assert.Equal(identity, occurrence.OccurrenceId.SnapshotIdentity);
        });
    }

    /// <summary>Warnings from a different revision, publication or run cannot be retagged as current.</summary>
    [Theory]
    [InlineData("revision")]
    [InlineData("publication")]
    [InlineData("run")]
    public void CombinedProjectionRejectsStaleSelectedFileIssues(string difference)
    {
        ArgumentNullException.ThrowIfNull(difference);
        CompositionIssueSnapshotIdentity identity = Identity();
        CompositionIssueSnapshotIdentity stale = difference switch
        {
            "revision" => identity with { Revision = new AuthoringRevision(2) },
            "publication" => identity with { Publication = new ResolutionToken("other-publication") },
            _ => identity with { RunId = "other-run" },
        };
        IReadOnlyList<CompositionIssue> issues = [Warning("row", GeneralSelectedFileWarningCodes.Changed)];

        _ = Assert.Throws<ArgumentException>(() => CompositionIssueSnapshotProjector.Project(identity,
            new(identity, new CapabilityActionAvailability([])), [], selectedFileIssues: new(stale, issues)));
    }

    private static CompositionIssueSnapshotIdentity Identity()
    {
        return new CompositionIssueSnapshotIdentity(ExperienceIds.GeneralMerge, "route", new AuthoringRevision(1),
            new ResolutionToken("publication"), CompositionIssueStage.Build, "run");
    }

    private static CompositionIssue Warning(string row, string code)
    {
        return new CompositionIssue(code, "Selected file warning.", row, CompositionIssueSeverity.Warning,
            arguments: [row, "source.bin", "aaaaaaaaaaaa", code == GeneralSelectedFileWarningCodes.Changed ? "bbbbbbbbbbbb" : string.Empty]);
    }
}
