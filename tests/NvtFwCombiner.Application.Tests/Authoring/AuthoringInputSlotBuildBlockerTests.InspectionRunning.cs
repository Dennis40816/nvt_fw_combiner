// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.Authoring;

public sealed partial class AuthoringInputSlotBuildBlockerTests
{
    /// <summary>Both session producers retain input lifecycle without changing the existing blocker contract.</summary>
    [Theory]
    [InlineData(false, false, AuthoringSlotLifecycle.Checking, CompositionIssuePendingKind.InspectionRunning,
        "Wait for input verification to finish before continuing.")]
    [InlineData(false, false, AuthoringSlotLifecycle.Empty, CompositionIssuePendingKind.RequiredInput,
        "Load the required input before continuing.")]
    [InlineData(false, false, AuthoringSlotLifecycle.Selected, CompositionIssuePendingKind.RequiredInput,
        "Load the required input before continuing.")]
    [InlineData(false, true, AuthoringSlotLifecycle.Checking, CompositionIssuePendingKind.InspectionRunning,
        "Load the required input before continuing.")]
    [InlineData(false, true, AuthoringSlotLifecycle.Empty, CompositionIssuePendingKind.RequiredInput,
        "Load the required input before continuing.")]
    [InlineData(false, true, AuthoringSlotLifecycle.Selected, CompositionIssuePendingKind.RequiredInput,
        "Load the required input before continuing.")]
    [InlineData(true, false, AuthoringSlotLifecycle.Checking, CompositionIssuePendingKind.InspectionRunning,
        "Load the required input before continuing.")]
    [InlineData(true, false, AuthoringSlotLifecycle.Empty, CompositionIssuePendingKind.RequiredInput,
        "Load the required input before continuing.")]
    [InlineData(true, false, AuthoringSlotLifecycle.Selected, CompositionIssuePendingKind.RequiredInput,
        "Load the required input before continuing.")]
    [InlineData(true, true, AuthoringSlotLifecycle.Checking, CompositionIssuePendingKind.InspectionRunning,
        "Load the required input before continuing.")]
    [InlineData(true, true, AuthoringSlotLifecycle.Empty, CompositionIssuePendingKind.RequiredInput,
        "Load the required input before continuing.")]
    [InlineData(true, true, AuthoringSlotLifecycle.Selected, CompositionIssuePendingKind.RequiredInput,
        "Load the required input before continuing.")]
    public void PendingSlotPublishesOwnerKindWithoutChangingItsBlocker(
        bool compiled,
        bool includeStatus,
        AuthoringSlotLifecycle lifecycle,
        CompositionIssuePendingKind expectedKind,
        string expectedMessage)
    {
        ResolvedCapability capability = CreateCapability(ExperienceIds.StandardMerge);
        AuthoringRevision revision = new(9);
        AuthoringInputSlotStatus[] statuses = includeStatus
            ? [PendingStatus(capability, revision, SourceSlot)] : [];
        ActiveSessionSnapshot session = PendingSession(capability, revision, compiled, [Slot(lifecycle)], statuses);

        CapabilityActionAvailability actual = ActiveSessionBuildBlockerResolver.ResolveBuildAvailability(
            session, ExperienceIds.StandardMerge);

        CapabilityActionBlocker expected = new(
            CapabilityActionReadinessIssueCodes.InputPending, CapabilityReadinessDimension.Input,
            SourceSlot, expectedMessage, CapabilityReadinessNextAction.LoadRequiredInput)
        {
            InputLifecycle = lifecycle,
        };
        Assert.Equal(expected, Assert.Single(actual.Blockers));
        Assert.Equal(expected, actual.PrimaryBlocker);
        Assert.Equal(expectedKind, actual.PrimaryBlocker!.PendingKind);
        Assert.Null(actual.PrimaryBlocker.Severity);
        Assert.False(actual.IsAvailable);
    }

    /// <summary>Mixed pending inputs preserve their complete ordered blockers and independent pending kinds.</summary>
    [Theory]
    [InlineData(false, false, "Wait for input verification to finish before continuing.")]
    [InlineData(false, true, "Load the required input before continuing.")]
    [InlineData(true, false, "Load the required input before continuing.")]
    [InlineData(true, true, "Load the required input before continuing.")]
    public void MixedPendingSlotsKeepCompleteBlockersAndCanonicalOrder(
        bool compiled, bool includeStatuses, string checkingMessage)
    {
        ResolvedCapability capability = CreateCapability(ExperienceIds.StandardMerge);
        AuthoringRevision revision = new(9);
        AuthoringInputSlotStatus[] statuses = includeStatuses
            ? [PendingStatus(capability, revision, "selected"), PendingStatus(capability, revision, "empty"),
                PendingStatus(capability, revision, "checking")] : [];
        ActiveSessionSnapshot session = PendingSession(capability, revision, compiled,
            [Slot("selected", AuthoringSlotLifecycle.Selected), Slot("empty", AuthoringSlotLifecycle.Empty),
                Slot("checking", AuthoringSlotLifecycle.Checking)], statuses);

        CapabilityActionAvailability actual = ActiveSessionBuildBlockerResolver.ResolveBuildAvailability(
            session, ExperienceIds.StandardMerge);

        CapabilityActionBlocker[] expected =
        [
            new(CapabilityActionReadinessIssueCodes.InputPending, CapabilityReadinessDimension.Input,
                "checking", checkingMessage, CapabilityReadinessNextAction.LoadRequiredInput)
            {
                InputLifecycle = AuthoringSlotLifecycle.Checking,
            },
            new(CapabilityActionReadinessIssueCodes.InputPending, CapabilityReadinessDimension.Input,
                "empty", "Load the required input before continuing.", CapabilityReadinessNextAction.LoadRequiredInput)
            {
                InputLifecycle = AuthoringSlotLifecycle.Empty,
            },
            new(CapabilityActionReadinessIssueCodes.InputPending, CapabilityReadinessDimension.Input,
                "selected", "Load the required input before continuing.", CapabilityReadinessNextAction.LoadRequiredInput)
            {
                InputLifecycle = AuthoringSlotLifecycle.Selected,
            },
        ];
        Assert.Equal(expected, actual.Blockers);
        Assert.Equal(expected[0], actual.PrimaryBlocker);
        Assert.Equal<CompositionIssuePendingKind?>(
            [CompositionIssuePendingKind.InspectionRunning, CompositionIssuePendingKind.RequiredInput,
                CompositionIssuePendingKind.RequiredInput], actual.Blockers.Select(static blocker => blocker.PendingKind));
        Assert.Equal<string?>([null, null, null], actual.Blockers.Select(static blocker => blocker.Severity));
        Assert.False(actual.IsAvailable);
    }

    /// <summary>A Checking inspection status supplies the running lifecycle even before the slot catches up.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CheckingInspectionStatusRetainsItsKindWhenTheSlotIsSelected(bool compiled)
    {
        ResolvedCapability capability = CreateCapability(ExperienceIds.StandardMerge);
        AuthoringRevision revision = new(9);
        AuthoringInputSlotStatus status = PendingStatus(capability, revision, SourceSlot, AuthoringSlotLifecycle.Checking);
        ActiveSessionSnapshot session = PendingSession(capability, revision, compiled,
            [Slot(AuthoringSlotLifecycle.Selected)], [status]);

        CapabilityActionAvailability actual = ActiveSessionBuildBlockerResolver.ResolveBuildAvailability(
            session, ExperienceIds.StandardMerge);

        CapabilityActionBlocker expected = new(
            CapabilityActionReadinessIssueCodes.InputPending, CapabilityReadinessDimension.Input,
            SourceSlot, "Load the required input before continuing.", CapabilityReadinessNextAction.LoadRequiredInput)
        {
            InputLifecycle = AuthoringSlotLifecycle.Checking,
        };
        Assert.Equal(expected, Assert.Single(actual.Blockers));
        Assert.Equal(CompositionIssuePendingKind.InspectionRunning, actual.PrimaryBlocker!.PendingKind);
        Assert.Null(actual.PrimaryBlocker.Severity);
        Assert.False(actual.IsAvailable);
    }

    /// <summary>A matching refreshed snapshot replaces cached availability with the same pending contract.</summary>
    [Fact]
    public void RefreshedReadinessReplacesTheCacheWithoutChangingPendingKinds()
    {
        ResolvedCapability capability = CreateCapability(ExperienceIds.StandardMerge);
        AuthoringRevision revision = new(9);
        ActiveSessionSnapshot session = PendingSession(capability, revision, compiled: true,
            [Slot("selected", AuthoringSlotLifecycle.Selected), Slot("checking", AuthoringSlotLifecycle.Checking),
                Slot("empty", AuthoringSlotLifecycle.Empty)], []);
        CapabilityActionAvailability cached = ActiveSessionBuildBlockerResolver.ResolveBuildAvailability(
            session, ExperienceIds.StandardMerge);
        CapabilityAdmissionSnapshot admission = CapabilityAdmissionSnapshot.FromResolvedCapability(capability, revision);
        RuntimeDependencyReadinessSnapshot runtime = new(admission.RouteId, admission.CapabilityFingerprint,
            admission.CompilationFingerprint, admission.ResolutionToken, revision, 4, DateTimeOffset.UnixEpoch, []);
        CapabilityActionReadinessSnapshot refreshed = CapabilityActionReadinessResolver.Resolve(admission,
            [new("selected", ResolvedChildReadiness.PendingInput, inputLifecycle: AuthoringSlotLifecycle.Selected),
                new("empty", ResolvedChildReadiness.PendingInput, inputLifecycle: AuthoringSlotLifecycle.Empty),
                new("checking", ResolvedChildReadiness.PendingInput, inputLifecycle: AuthoringSlotLifecycle.Checking)], runtime, 4);

        CapabilityActionAvailability actual = ActiveSessionBuildBlockerResolver.ResolveBuildAvailability(
            session, ExperienceIds.StandardMerge, refreshed);

        CapabilityActionBlocker[] expected =
        [
            new(CapabilityActionReadinessIssueCodes.InputPending, CapabilityReadinessDimension.Input,
                "checking", "Load the required input before continuing.", CapabilityReadinessNextAction.LoadRequiredInput)
            {
                InputLifecycle = AuthoringSlotLifecycle.Checking,
            },
            new(CapabilityActionReadinessIssueCodes.InputPending, CapabilityReadinessDimension.Input,
                "empty", "Load the required input before continuing.", CapabilityReadinessNextAction.LoadRequiredInput)
            {
                InputLifecycle = AuthoringSlotLifecycle.Empty,
            },
            new(CapabilityActionReadinessIssueCodes.InputPending, CapabilityReadinessDimension.Input,
                "selected", "Load the required input before continuing.", CapabilityReadinessNextAction.LoadRequiredInput)
            {
                InputLifecycle = AuthoringSlotLifecycle.Selected,
            },
        ];
        Assert.Equal(expected, cached.Blockers);
        Assert.Equal(expected, actual.Blockers);
        Assert.Equal(expected, refreshed.Preview.Blockers);
        Assert.Same(refreshed.Build, actual);
        Assert.NotSame(cached, actual);
        Assert.Equal<CompositionIssuePendingKind?>(
            [CompositionIssuePendingKind.InspectionRunning, CompositionIssuePendingKind.RequiredInput,
                CompositionIssuePendingKind.RequiredInput], actual.Blockers.Select(static blocker => blocker.PendingKind));
        Assert.False(cached.IsAvailable);
        Assert.False(actual.IsAvailable);
        Assert.False(refreshed.Preview.IsAvailable);
    }

    /// <summary>Readiness retains running inspection classification ahead of either transient publication order.</summary>
    [Theory]
    [InlineData(false, false, "Wait for input verification to finish before continuing.")]
    [InlineData(false, true, "Wait for input verification to finish before continuing.")]
    [InlineData(true, false, "Load the required input before continuing.")]
    [InlineData(true, true, "Load the required input before continuing.")]
    public void SnapshotRetainsRunningReadinessAheadOfDuplicateTransientReasons(
        bool compiled, bool reverse, string expectedMessage)
    {
        ResolvedCapability capability = CreateCapability(ExperienceIds.StandardMerge);
        AuthoringRevision revision = new(9);
        ActiveSessionSnapshot session = PendingSession(capability, revision, compiled,
            [Slot(AuthoringSlotLifecycle.Checking)], []);
        CapabilityActionAvailability availability = ActiveSessionBuildBlockerResolver.ResolveBuildAvailability(
            session, ExperienceIds.StandardMerge);
        CompositionIssueSnapshotIdentity identity = new(ExperienceIds.StandardMerge, capability.Identity.RouteId,
            revision, capability.ResolutionToken, CompositionIssueStage.Authoring);
        CompositionIssueCauseRef cause = new(CompositionIssueSource.Capability,
            CapabilityActionReadinessIssueCodes.InputPending, SourceSlot, "Input");
        CompositionIssuePendingReason first = new(CompositionIssuePendingKind.RequiredInput, cause, "First transient.");
        CompositionIssuePendingReason second = new(CompositionIssuePendingKind.RunInProgress, cause, "Second transient.");

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity,
            new(identity, availability), [], transientReasons: reverse ? [second, first] : [first, second]);

        CompositionIssuePendingReason expected = new(CompositionIssuePendingKind.InspectionRunning, cause,
            expectedMessage, new CompositionIssueReadinessTarget(CapabilityReadinessNextAction.LoadRequiredInput, SourceSlot));
        Assert.Equal(expected, Assert.Single(snapshot.PendingReasons));
        Assert.Empty(snapshot.Occurrences);
        Assert.Empty(snapshot.Groups);
        Assert.False(availability.IsAvailable);
        Assert.Null(availability.PrimaryBlocker!.Severity);
    }

    private static AuthoringInputSlotStatus PendingStatus(
        ResolvedCapability capability, AuthoringRevision revision, string slotId,
        AuthoringSlotLifecycle? inspectionLifecycle = null)
    {
        return new AuthoringInputSlotStatus(capability.Identity, capability.ResolutionToken, revision,
            capability.CapabilityFingerprint, capability.CompiledComposition.CompilationFingerprint,
            Readiness(slotId, ResolvedChildReadiness.PendingInput), SourceSpace, inspectionLifecycle, null, null);
    }

    private static ActiveSessionSnapshot PendingSession(
        ResolvedCapability capability, AuthoringRevision revision, bool compiled,
        AuthoringSlotState[] slots, AuthoringInputSlotStatus[] statuses)
    {
        return Snapshot(capability.Identity, capability.ResolutionToken, revision, capability.CapabilityFingerprint,
            capability.CompiledComposition.CompilationFingerprint, compiled ? capability : null, slots, statuses);
    }
}
