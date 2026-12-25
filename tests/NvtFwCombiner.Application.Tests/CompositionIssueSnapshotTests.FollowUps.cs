// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Tests.Authoring;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests;

public sealed partial class CompositionIssueSnapshotTests
{
    /// <summary>Checking does not replace the pending classification or action published by readiness.</summary>
    [Fact]
    public void CheckingInputUsesTheReadinessOwnersPendingKind()
    {
        AuthoringInputSlotStatus checking = Slot("a", null, CompiledInputArtifactInspectionSeverity.Valid,
            lifecycle: AuthoringSlotLifecycle.Checking);
        CapabilityActionAvailability availability = OwnerAvailability(Identity,
            [new CapabilityChildReadiness("a", ResolvedChildReadiness.PendingInput,
                inputLifecycle: AuthoringSlotLifecycle.Checking)]);
        CapabilityActionBlocker blocker = Assert.Single(availability.Blockers);
        CompositionIssueCauseRef cause = new(CompositionIssueSource.Capability,
            CapabilityActionReadinessIssueCodes.InputPending, "a", "Input");

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity, new(Identity, availability), [checking]);

        Assert.Equivalent(new CompositionIssuePendingReason(CompositionIssuePendingKind.InspectionRunning, cause,
            "Load the required input before continuing.",
            new CompositionIssueReadinessTarget(CapabilityReadinessNextAction.LoadRequiredInput, "a")),
            Assert.Single(snapshot.PendingReasons), strict: true);
        Assert.Equal(blocker.PendingKind, snapshot.PendingReasons[0].Kind);
        Assert.False(availability.IsAvailable);
        Assert.Null(blocker.Severity);
        Assert.Empty(snapshot.Occurrences);
        Assert.Empty(snapshot.Groups);
    }

    /// <summary>Inspection lifecycle alone does not invent a readiness refusal.</summary>
    [Fact]
    public void CheckingInputDoesNotInventPendingWhenReadinessHasNoBlocker()
    {
        AuthoringInputSlotStatus checking = Slot("a", null, CompiledInputArtifactInspectionSeverity.Valid,
            lifecycle: AuthoringSlotLifecycle.Checking);
        CapabilityActionAvailability availability = OwnerAvailability(Identity);

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity, new(Identity, availability), [checking]);

        Assert.True(availability.IsAvailable);
        Assert.Empty(snapshot.PendingReasons);
        Assert.Empty(snapshot.Occurrences);
        Assert.Empty(snapshot.Groups);
    }

    /// <summary>Readiness wins over transient duplicates regardless of transient publication order.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadinessPendingPrecedesDuplicateTransientReasons(bool reverse)
    {
        CapabilityActionAvailability availability = OwnerAvailability(Identity,
            [new CapabilityChildReadiness("a", ResolvedChildReadiness.PendingInput)]);
        CapabilityActionBlocker blocker = Assert.Single(availability.Blockers);
        CompositionIssueCauseRef cause = new(CompositionIssueSource.Capability, blocker.Code, "a", "Input");
        CompositionIssuePendingReason first = new(CompositionIssuePendingKind.InspectionRunning, cause, "First transient.");
        CompositionIssuePendingReason second = new(CompositionIssuePendingKind.RunInProgress, cause, "Second transient.");

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity, new(Identity, availability), [],
            transientReasons: reverse ? [second, first] : [first, second]);

        Assert.Equivalent(new CompositionIssuePendingReason(CompositionIssuePendingKind.RequiredInput, cause, blocker.Message,
            new CompositionIssueReadinessTarget(blocker.NextAction, blocker.SubjectId)), Assert.Single(snapshot.PendingReasons), strict: true);
        Assert.Empty(snapshot.Occurrences);
        Assert.Empty(snapshot.Groups);
    }

    /// <summary>Within one transient source, repeated causes retain its first publication.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DuplicateTransientReasonsKeepTheFirstPublication(bool reverse)
    {
        CapabilityActionAvailability availability = OwnerAvailability(Identity);
        CompositionIssueCauseRef cause = new(CompositionIssueSource.Capability, "run.in-progress", "run-1");
        CompositionIssuePendingReason first = new(CompositionIssuePendingKind.RunInProgress, cause, "First.");
        CompositionIssuePendingReason second = first with { Message = "Second." };

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity, new(Identity, availability), [],
            transientReasons: reverse ? [second, first] : [first, second]);

        Assert.Same(reverse ? second : first, Assert.Single(snapshot.PendingReasons));
        Assert.True(availability.IsAvailable);
        Assert.Empty(snapshot.Occurrences);
        Assert.Empty(snapshot.Groups);
    }

    /// <summary>The compiled fallback and pre-compilation refusal both retain Capability ownership.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnclassifiedErrorSlotKeepsTheCapabilityFallbackCause(bool compiledSession)
    {
        ResolvedCapability capability = AuthoringInputSlotInspectionTestSupport.CreateCapability(ExperienceIds.StandardMerge);
        CapabilityRouteIdentity route = capability.Identity;
        string slotId = AuthoringInputSlotInspectionTestSupport.SourceSlot;
        ActiveSessionSnapshot session = new(route.WorkflowId, capability.ResolutionToken, Identity.Revision, route.RouteId,
            capability.CapabilityFingerprint, true, route.IcId, route.IcCountVariant, route.MapVariant,
            [route.IcId], [route.IcCountVariant], [new AuthoringSlotState(slotId, "input.bin", null, AuthoringSlotLifecycle.Error,
                new AuthoringSlotIssueReference(AuthoringDerivedResultKind.Inspection, "inspection-1", "unclassified"))],
            null, null, [], capability.CompiledComposition.CompilationFingerprint, compiledSession ? capability : null);
        CompositionIssueSnapshotIdentity identity = new(route.WorkflowId, route.RouteId, session.AuthoringRevision,
            session.ResolutionToken, CompositionIssueStage.Authoring);

        CapabilityActionAvailability availability = CapabilityActionReadinessResolver.ResolveBuildAvailability(session, route.WorkflowId);
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity, new(identity, availability), []);

        CapabilityActionBlocker blocker = Assert.Single(availability.Blockers);
        CompositionIssueCauseRef cause = new(CompositionIssueSource.Capability,
            CapabilityActionReadinessIssueCodes.InputBlocked, slotId, "Input");
        Assert.Equal(compiledSession ? cause : null, blocker.Cause);
        Assert.Equal(CapabilityActionReadinessIssueCodes.InputBlocked, blocker.Code);
        Assert.Equal("Correct the selected input before continuing.", blocker.Message);
        Assert.Equal(CompositionIssueSeverity.Error, blocker.Severity);
        Assert.Equal(CapabilityReadinessNextAction.CorrectInput, blocker.NextAction);
        CompositionIssueOccurrence occurrence = Assert.Single(snapshot.Occurrences);
        Assert.Equal(cause, occurrence.OccurrenceId.Cause);
        Assert.Equal([cause], occurrence.CauseRefs);
        Assert.Same(blocker, Assert.IsType<CompositionIssueBlockerDetail>(Assert.Single(occurrence.Details)).Blocker);
        Assert.Equal([occurrence.OccurrenceId], Assert.Single(snapshot.Groups).Members);
        Assert.False(availability.IsAvailable);
        Assert.Empty(snapshot.PendingReasons);
    }

    /// <summary>Every field of a result-acquisition scope is checked before even an empty result is used.</summary>
    public static TheoryData<int> SourceScopeCases => [0, 1, 2, 3, 4, 5];

    internal static CompositionIssueSnapshotIdentity DifferentScope(CompositionIssueSnapshotIdentity identity, int field)
    {
        return field switch
        {
            0 => identity with { WorkflowId = ExperienceIds.AbMerge },
            1 => identity with { RouteId = "foreign-route" },
            2 => identity with { Revision = new AuthoringRevision(identity.Revision.Value + 1) },
            3 => identity with { Publication = new ResolutionToken("foreign-publication") },
            4 => identity with { Stage = CompositionIssueStage.Build },
            5 => identity with { RunId = "foreign-run" },
            _ => throw new ArgumentOutOfRangeException(nameof(field)),
        };
    }

    /// <summary>Availability captured from the real readiness owner cannot be attached to another scope.</summary>
    [Theory]
    [MemberData(nameof(SourceScopeCases))]
    public void ForeignAvailabilityScopeIsRejected(int field)
    {
        CompositionIssueSnapshotIdentity identity = Identity with { Stage = CompositionIssueStage.Preview, RunId = "run-1" };
        CapabilityActionAvailability availability = OwnerAvailability(identity);
        CompositionIssueSnapshotIdentity other = DifferentScope(identity, field);

        _ = Assert.Throws<ArgumentException>(() => CompositionIssueSnapshotProjector.Project(other, new(identity, availability), []));

        Assert.True(availability.IsAvailable);
    }

    /// <summary>The canonical General admission result retains its own acquisition scope independently of availability.</summary>
    [Theory]
    [MemberData(nameof(SourceScopeCases))]
    public void ForeignGeneralAdmissionScopeIsRejected(int field)
    {
        CompositionIssueSnapshotIdentity identity = Identity with { Stage = CompositionIssueStage.Preview, RunId = "run-1" };
        CompositionIssueSnapshotIdentity other = DifferentScope(identity, field);
        GeneralAuthoringAdmissionResult admission = OwnerGeneralAdmission();
        CapabilityActionAvailability availability = OwnerAvailability(other);

        _ = Assert.Throws<ArgumentException>(() => CompositionIssueSnapshotProjector.Project(other, new(other, availability), [],
            generalAdmission: new(identity, admission)));

        Assert.False(admission.IsAdmitted);
        Assert.Equal(GeneralAuthoringIssueCodes.TargetIntersection, Assert.Single(admission.Issues).Code);
    }

    /// <summary>Matching scoped results preserve the complete issue instance and unchanged owner decisions.</summary>
    [Fact]
    public void CurrentScopedOwnerResultsKeepTheirOriginalAdmissionEvidence()
    {
        CapabilityActionAvailability availability = OwnerAvailability(Identity);
        GeneralAuthoringAdmissionResult admission = OwnerGeneralAdmission();

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity, new(Identity, availability), [],
            generalAdmission: new(Identity, admission));

        GeneralAuthoringAdmissionIssue issue = Assert.Single(admission.Issues);
        CompositionIssueOccurrence occurrence = Assert.Single(snapshot.Occurrences);
        Assert.Same(issue, Assert.IsType<CompositionIssueGeneralDetail>(Assert.Single(occurrence.Details)).Issue);
        Assert.Equal(issue.ToCompositionIssue().Severity, occurrence.Severity);
        Assert.Equal(
            [
                new CompositionIssueLocation("output-image", mappingId: "a", regionId: "general-output"),
                new CompositionIssueLocation("output-image", mappingId: "b", regionId: "general-output"),
            ], occurrence.Locations);
        Assert.Equal([occurrence.OccurrenceId], Assert.Single(snapshot.Groups).Members);
        Assert.True(availability.IsAvailable);
        Assert.False(admission.IsAdmitted);
    }

    /// <summary>Runtime issue codes partition groups, while equal codes still retain all their members and details.</summary>
    [Fact]
    public void RuntimeDependencyIssueCodesPartitionGroupsThroughTheReadinessOwner()
    {
        RuntimeDependencyEntry first = new("a", "tool", ResolvedChildReadiness.Blocked, "dependency.missing", "First.");
        RuntimeDependencyEntry second = new("b", "tool", ResolvedChildReadiness.Blocked, "dependency.invalid", "Second.");
        RuntimeDependencyEntry third = new("c", "tool", ResolvedChildReadiness.Blocked, first.IssueCode, "Third.");
        CapabilityActionAvailability availability = OwnerAvailability(Identity, entries: [third, second, first]);

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity, new(Identity, availability), []);

        Assert.Equal(3, snapshot.Occurrences.Count);
        Assert.Collection(snapshot.Groups,
            group =>
            {
                Assert.Equal(new CompositionIssueGroupKey(CapabilityActionReadinessIssueCodes.RuntimeDependencyBlocked,
                    CompositionIssueSeverity.Error, "RuntimeDependency:dependency.missing"), group.Key);
                Assert.Equal([snapshot.Occurrences[0].OccurrenceId, snapshot.Occurrences[2].OccurrenceId], group.Members);
            },
            group =>
            {
                Assert.Equal(new CompositionIssueGroupKey(CapabilityActionReadinessIssueCodes.RuntimeDependencyBlocked,
                    CompositionIssueSeverity.Error, "RuntimeDependency:dependency.invalid"), group.Key);
                Assert.Equal([snapshot.Occurrences[1].OccurrenceId], group.Members);
            });
        Assert.Equal(availability.Blockers, snapshot.Occurrences.Select(static occurrence =>
            Assert.IsType<CompositionIssueBlockerDetail>(Assert.Single(occurrence.Details)).Blocker));
        Assert.Equal([first.IssueCode, second.IssueCode, third.IssueCode], availability.Blockers.Select(static blocker => blocker.RuntimeDependencyIssueCode));
        Assert.Equal([first.Message, second.Message, third.Message], availability.Blockers.Select(static blocker => blocker.Message));
        Assert.All(availability.Blockers, static blocker => Assert.Equal(CompositionIssueSeverity.Error, blocker.Severity));
        Assert.False(availability.IsAvailable);
        Assert.Empty(snapshot.PendingReasons);
    }

    private static CapabilityActionAvailability OwnerAvailability(
        CompositionIssueSnapshotIdentity identity,
        CapabilityChildReadiness[]? children = null,
        RuntimeDependencyEntry[]? entries = null)
    {
        CapabilityAdmissionSnapshot admission = new(identity.RouteId!, Hash, Hash, identity.Publication!.Value, identity.Revision,
            CapabilityAuthoringAvailability.Available, true, CapabilityEvidenceStatus.Missing, CapabilityPublicationStatus.Candidate);
        RuntimeDependencyReadinessSnapshot runtime = new(admission.RouteId, Hash, Hash, admission.ResolutionToken, identity.Revision,
            1, DateTimeOffset.UnixEpoch, entries ?? []);
        return CapabilityActionReadinessResolver.Resolve(admission, children ?? [], runtime, 1).Build;
    }

    private static GeneralAuthoringAdmissionResult OwnerGeneralAdmission()
    {
        GeneralMappingDraftState draft = new([
            GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState("a", "first.bin", "0", "0", "4",
                reason: "First.", acceptedFileStamp: FileStamp.FromBytes([1, 2, 3, 4])).Mapping!,
            GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState("b", "second.bin", "0", "2", "4",
                reason: "Second.", acceptedFileStamp: FileStamp.FromBytes([5, 6, 7, 8])).Mapping!]);
        return GeneralAuthoringAdmissionUseCase.Resolve(draft, 8, GeneralAuthoringAdmissionUseCase.CreateTrustedParentPolicy("synthetic", draft));
    }
}
