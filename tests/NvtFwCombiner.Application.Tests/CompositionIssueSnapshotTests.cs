// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests;

/// <summary>Protects complete occurrence membership and correlation without running firmware rules.</summary>
public sealed partial class CompositionIssueSnapshotTests
{
    /// <summary>Grouping retains every occurrence's complete locations, source references and details.</summary>
    [Fact]
    public void GroupsRetainCompleteOccurrenceMembershipAndDetails()
    {
        AuthoringInputSlotStatus first = Slot("a", "input.trailing", CompiledInputArtifactInspectionSeverity.Warning);
        AuthoringInputSlotStatus second = Slot("b", "input.trailing", CompiledInputArtifactInspectionSeverity.Warning);

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity, new(Identity, Availability()), [second, first]);

        CompositionIssueOccurrence[] expected = [ExpectedInput(first), ExpectedInput(second)];
        CompositionIssueGroup[] expectedGroups = [new(
            new CompositionIssueGroupKey("input.trailing", CompositionIssueSeverity.Warning, ""),
            [expected[0].OccurrenceId, expected[1].OccurrenceId])];
        Assert.Equivalent(expected, snapshot.Occurrences, strict: true);
        Assert.Equal(expected.Select(static occurrence => occurrence.OccurrenceId), snapshot.Occurrences.Select(static occurrence => occurrence.OccurrenceId));
        Assert.Equivalent(expectedGroups, snapshot.Groups, strict: true);
        Assert.Empty(snapshot.PendingReasons);
        Assert.Equal(Identity, snapshot.Identity);
    }

    /// <summary>The actual readiness owner preserves the input cause and both surfaces resolve to one occurrence.</summary>
    [Fact]
    public void InputBlockerAndFindingReferenceOneCauseWithoutChangingAvailability()
    {
        AuthoringInputSlotStatus slot = Slot("a", "input.short", CompiledInputArtifactInspectionSeverity.Blocking);
        CapabilityAdmissionSnapshot admission = new(Route.RouteId, Hash, Hash, Token, Identity.Revision,
            CapabilityAuthoringAvailability.Available, true, CapabilityEvidenceStatus.Missing, CapabilityPublicationStatus.Candidate);
        RuntimeDependencyReadinessSnapshot runtime = new(new(Route.RouteId, Hash, Hash, Token, Identity.Revision, []),
            1, DateTimeOffset.UnixEpoch, []);
        CapabilityActionAvailability availability = CapabilityActionReadinessResolver.Resolve(admission,
            [new CapabilityChildReadiness("a", ResolvedChildReadiness.Blocked, "input.short", "Owner's unchanged detail.")],
            runtime, 1).Build;
        CapabilityActionBlocker blocker = Assert.Single(availability.Blockers);
        CompositionIssueCauseRef reference = new(CompositionIssueSource.Capability,
            CapabilityActionReadinessIssueCodes.InputBlocked, "a", "Input");

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity, new(Identity, availability), [slot]);

        CompositionIssueOccurrence expected = ExpectedInput(slot, CompositionIssueSeverity.Error, blocker);
        CompositionIssueOccurrence[] expectedOccurrences = [expected];
        Assert.Equivalent(expectedOccurrences, snapshot.Occurrences, strict: true);
        Assert.Equal(expected.OccurrenceId, snapshot.FindOccurrence(reference));
        Assert.Equal(expected.OccurrenceId, snapshot.FindOccurrence(expected.OccurrenceId.Cause));
        Assert.False(availability.IsAvailable);
        Assert.True(slot.BlocksBuild);
        Assert.Equal(CapabilityActionReadinessIssueCodes.InputBlocked, blocker.Code);
    }

    /// <summary>Inspection, missing runtime refresh and active run refusals are never terminal errors.</summary>
    [Fact]
    public void PendingReasonsStayOutsideOccurrencesAndGroups()
    {
        AuthoringInputSlotStatus checking = Slot("a", null, CompiledInputArtifactInspectionSeverity.Valid,
            lifecycle: AuthoringSlotLifecycle.Checking);
        CompositionIssueCauseRef inputCause = new(CompositionIssueSource.Capability,
            CapabilityActionReadinessIssueCodes.InputPending, "a", "Input");
        CompositionIssueCauseRef runtimeCause = new(CompositionIssueSource.Capability,
            CapabilityActionReadinessIssueCodes.RuntimeSnapshotStale, Route.RouteId, "RuntimeDependency");
        CompositionIssuePendingReason running = new(CompositionIssuePendingKind.RunInProgress,
            new CompositionIssueCauseRef(CompositionIssueSource.Capability, "run.in-progress", "run-1"));
        CapabilityActionAvailability availability = Availability(
            new CapabilityActionBlocker(inputCause.Code, CapabilityReadinessDimension.Input, "a", "Wait.",
                CapabilityReadinessNextAction.LoadRequiredInput),
            new CapabilityActionBlocker(runtimeCause.Code, CapabilityReadinessDimension.RuntimeDependency, Route.RouteId,
                "Refresh.", CapabilityReadinessNextAction.RefreshRuntimeDependencies));

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity, new(Identity, availability), [checking],
            transientReasons: [running]);

        Assert.Empty(snapshot.Occurrences);
        Assert.Empty(snapshot.Groups);
        CompositionIssuePendingReason[] expected = [
            new CompositionIssuePendingReason(CompositionIssuePendingKind.RequiredInput, inputCause, "Wait.",
                new CompositionIssueReadinessTarget(CapabilityReadinessNextAction.LoadRequiredInput, "a")),
            new CompositionIssuePendingReason(CompositionIssuePendingKind.RuntimeRefresh, runtimeCause, "Refresh.",
                new CompositionIssueReadinessTarget(CapabilityReadinessNextAction.RefreshRuntimeDependencies, Route.RouteId)),
            running];
        Assert.Equivalent(expected, snapshot.PendingReasons, strict: true);
        Assert.False(availability.IsAvailable);
        Assert.Null(availability.PrimaryBlocker!.Severity);
    }

    /// <summary>Every scope component contributes to occurrence identity, while unchanged causes stay stable.</summary>
    [Fact]
    public void IdentityIncludesWorkflowRouteRevisionPublicationStageAndRun()
    {
        CompositionIssueSnapshotIdentity identity = Identity with { Stage = CompositionIssueStage.Preview, RunId = "run-1" };
        CompositionIssueCauseRef cause = new(CompositionIssueSource.OutputNaming, "name.warning", "");
        CompositionOutputNamePreview naming = new("test.bin", null,
            [new CompositionIssue("name.warning", "First translation.", severity: CompositionIssueSeverity.Warning)]);
        CompositionIssueOccurrenceId original = Assert.Single(CompositionIssueSnapshotProjector.Project(
            identity, new(identity, Availability()), [], naming: new(identity, naming)).Occurrences).OccurrenceId;

        Assert.Equal(new CompositionIssueOccurrenceId(identity, cause), original);
        Assert.NotEqual(original, original with { SnapshotIdentity = identity with { WorkflowId = ExperienceIds.AbMerge } });
        Assert.NotEqual(original, original with { SnapshotIdentity = identity with { RouteId = "another-route" } });
        Assert.NotEqual(original, original with { SnapshotIdentity = identity with { Revision = new AuthoringRevision(8) } });
        Assert.NotEqual(original, original with { SnapshotIdentity = identity with { Publication = new ResolutionToken("other") } });
        Assert.NotEqual(original, original with { SnapshotIdentity = identity with { Stage = CompositionIssueStage.Build } });
        Assert.NotEqual(original, original with { SnapshotIdentity = identity with { RunId = "run-2" } });
        CompositionOutputNamePreview translated = new("another.bin", null,
            [new CompositionIssue("name.warning", "Another translation.", severity: CompositionIssueSeverity.Warning)]);
        Assert.Equal(original, Assert.Single(CompositionIssueSnapshotProjector.Project(
            identity, new(identity, Availability()), [], naming: new(identity, translated)).Occurrences).OccurrenceId);
    }

    /// <summary>Scope changes reject stale slot publications instead of attaching them to a new revision.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void StaleSlotScopeIsRejected(int component)
    {
        CompositionIssueSnapshotIdentity other = component switch
        {
            0 => Identity with { WorkflowId = ExperienceIds.AbMerge },
            1 => Identity with { RouteId = "other" },
            2 => Identity with { Revision = new AuthoringRevision(8) },
            3 => Identity with { Publication = new ResolutionToken("other") },
            _ => throw new ArgumentOutOfRangeException(nameof(component)),
        };
        AuthoringInputSlotStatus slot = Slot("a", "input.trailing", CompiledInputArtifactInspectionSeverity.Warning);

        _ = Assert.Throws<ArgumentException>(() => CompositionIssueSnapshotProjector.Project(other, new(other, Availability()), [slot]));
    }

    /// <summary>A message containing plausible geometry cannot manufacture a location or a navigation target.</summary>
    [Fact]
    public void MissingOwnerLocationRemainsAbsent()
    {
        CompositionIssue issue = new("name.warning", "slot-a source 0x24 output 0x80 region firmware.bin",
            severity: CompositionIssueSeverity.Warning);
        CompositionIssueCauseRef cause = new(CompositionIssueSource.OutputNaming, issue.Code, "");

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity, new(Identity, Availability()), [],
            naming: new(Identity, new CompositionOutputNamePreview("firmware.bin", null, [issue])));

        CompositionIssueOccurrence[] expected = [new(new CompositionIssueOccurrenceId(Identity, cause),
            CompositionIssueSeverity.Warning,
            [new CompositionIssueReference(cause, CompositionIssueSeverity.Warning, new CompositionIssueNamingDetail(issue), [])], null)];
        Assert.Equivalent(expected, snapshot.Occurrences, strict: true);
    }

    /// <summary>Published collections own their copies, including inspection length evidence.</summary>
    [Fact]
    public void SnapshotOwnsCollectionsAndInspectionEvidence()
    {
        long[] lengths = [4];
        AuthoringInputSlotStatus slot = Slot("a", "input.trailing", CompiledInputArtifactInspectionSeverity.Warning,
            expectedLengths: lengths);
        AuthoringInputSlotStatus[] slots = [slot];
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity, new(Identity, Availability()), slots);

        lengths[0] = 999;
        slots[0] = Slot("b", "input.other", CompiledInputArtifactInspectionSeverity.Warning);

        CompositionIssueOccurrence occurrence = Assert.Single(snapshot.Occurrences);
        Assert.Equal("a", occurrence.OccurrenceId.Cause.SubjectId);
        Assert.Equal([4L], Assert.IsType<CompositionIssueInputDetail>(Assert.Single(occurrence.Details)).Inspection!.ExpectedOuterLengths);
        Assert.True(Assert.IsType<ICollection<CompositionIssueOccurrence>>(snapshot.Occurrences, exactMatch: false).IsReadOnly);
        Assert.True(Assert.IsType<ICollection<CompositionIssueLocation>>(occurrence.Locations, exactMatch: false).IsReadOnly);
        Assert.True(Assert.IsType<ICollection<CompositionIssueReference>>(occurrence.References, exactMatch: false).IsReadOnly);
        Assert.True(Assert.IsType<ICollection<CompositionIssueLocation>>(Assert.Single(occurrence.References).Locations, exactMatch: false).IsReadOnly);
        Assert.True(Assert.IsType<ICollection<CompositionIssueOccurrenceId>>(Assert.Single(snapshot.Groups).Members, exactMatch: false).IsReadOnly);
    }
}
