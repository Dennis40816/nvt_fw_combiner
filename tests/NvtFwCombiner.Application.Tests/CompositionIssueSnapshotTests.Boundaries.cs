// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests;

public sealed partial class CompositionIssueSnapshotTests
{
    /// <summary>Runtime PendingInput retains the legacy refusal while publishing no terminal error.</summary>
    [Fact]
    public void RuntimePendingDispositionSurvivesTheActualReadinessResolver()
    {
        CapabilityAdmissionSnapshot admission = new(Route.RouteId, Hash, Hash, Token, Identity.Revision,
            CapabilityAuthoringAvailability.Available, true, CapabilityEvidenceStatus.Missing, CapabilityPublicationStatus.Candidate);
        RuntimeDependencyReadinessSnapshot runtime = new(Route.RouteId, Hash, Hash, Token, Identity.Revision,
            1, DateTimeOffset.UnixEpoch, [new RuntimeDependencyEntry("processor", "binding", ResolvedChildReadiness.PendingInput)]);
        CapabilityActionAvailability availability = CapabilityActionReadinessResolver.Resolve(admission, [], runtime, 1).Build;
        CompositionIssueCauseRef cause = new(CompositionIssueSource.Capability,
            CapabilityActionReadinessIssueCodes.RuntimeDependencyBlocked, "processor:binding", "RuntimeDependency");

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity, new(Identity, availability), []);

        Assert.False(availability.IsAvailable);
        Assert.Equal(CapabilityActionReadinessIssueCodes.RuntimeDependencyBlocked, availability.PrimaryBlocker!.Code);
        Assert.Equal(ResolvedChildReadiness.PendingInput, availability.PrimaryBlocker.DependencyReadiness);
        Assert.Null(availability.PrimaryBlocker.Severity);
        Assert.Empty(snapshot.Occurrences);
        Assert.Empty(snapshot.Groups);
        CompositionIssuePendingReason[] expected = [new(CompositionIssuePendingKind.RuntimeRefresh, cause,
            "Refresh the required runtime dependency.",
            new CompositionIssueReadinessTarget(CapabilityReadinessNextAction.RefreshRuntimeDependencies, "processor:binding"))];
        Assert.Equivalent(expected, snapshot.PendingReasons, strict: true);
    }

    /// <summary>A refusal keeps its own error occurrence when its referenced owner only publishes a warning.</summary>
    [Fact]
    public void CorrelatedBlockerRetainsTheCauseOwnersSeverity()
    {
        CompositionIssueCauseRef cause = new(CompositionIssueSource.OutputNaming, "same.cause", "token");
        CompositionIssue issue = new("same.cause", "Warning.", severity: CompositionIssueSeverity.Warning);
        CompositionOutputNamePreview naming = new("test.bin", null, [issue], [new(issue, cause, "token")]);
        CapabilityActionBlocker blocker = new("check.blocked", CapabilityReadinessDimension.Execution, "route", "Blocked.",
            CapabilityReadinessNextAction.ReviewCompilation)
        {
            Cause = cause,
        };

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(
            Identity, new(Identity, Availability(blocker)), [], naming: new(Identity, naming));

        Assert.Equal(2, snapshot.Occurrences.Count);
        CompositionIssueOccurrence warning = Assert.Single(snapshot.Occurrences,
            static occurrence => occurrence.Severity == CompositionIssueSeverity.Warning);
        CompositionIssueOccurrence error = Assert.Single(snapshot.Occurrences,
            static occurrence => occurrence.Severity == CompositionIssueSeverity.Error);
        Assert.Equal(cause, warning.OccurrenceId.Cause);
        Assert.Equal(CompositionIssueSeverity.Warning, Assert.Single(warning.References).Severity);
        Assert.Equal(new CompositionIssueCauseRef(CompositionIssueSource.Capability, blocker.Code, blocker.SubjectId, "Execution"),
            error.OccurrenceId.Cause);
        Assert.Same(blocker, Assert.IsType<CompositionIssueBlockerDetail>(Assert.Single(error.Details)).Blocker);
        Assert.Equal(new CompositionIssueReadinessTarget(blocker.NextAction, blocker.SubjectId), error.NavigationTarget);
        Assert.Equal(CompositionIssueSeverity.Error, blocker.Severity);
    }

    /// <summary>The input owner's explicit BlocksBuild result remains authoritative even for an Error finding.</summary>
    [Fact]
    public void NonBlockingInputFindingCannotRepresentAReadinessRefusal()
    {
        AuthoringInputSlotStatus original = Slot("a", "input.error", CompiledInputArtifactInspectionSeverity.Blocking);
        AuthoringInputSlotStatus slot = new(Route, Token, Identity.Revision, Hash, Hash,
            original.SelectionReadiness, original.AddressSpaceId, original.InspectionLifecycle, null,
            original.Inspection! with { BlocksBuild = false });
        CapabilityActionBlocker blocker = new(CapabilityActionReadinessIssueCodes.InputBlocked,
            CapabilityReadinessDimension.Input, slot.SlotId, "Prerequisite is blocked.", CapabilityReadinessNextAction.CorrectInput)
        {
            Cause = new CompositionIssueCauseRef(CompositionIssueSource.Input, slot.InspectionIssueCode!, slot.SlotId),
        };
        CapabilityActionAvailability availability = Availability(blocker);

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity, new(Identity, availability), [slot]);

        Assert.False(slot.BlocksBuild);
        Assert.False(availability.IsAvailable);
        Assert.Equal(2, snapshot.Occurrences.Count);
        CompositionIssueOccurrence refusal = Assert.Single(snapshot.Occurrences,
            static occurrence => occurrence.OccurrenceId.Cause.Source == CompositionIssueSource.Capability);
        Assert.Equal(new CompositionIssueCauseRef(CompositionIssueSource.Capability, blocker.Code, slot.SlotId, "Input"),
            refusal.OccurrenceId.Cause);
        Assert.Equal(CompositionIssueSeverity.Error, refusal.Severity);
        Assert.Same(blocker, Assert.IsType<CompositionIssueBlockerDetail>(Assert.Single(refusal.Details)).Blocker);
        Assert.Equal(CompositionIssueSeverity.Error, Assert.Single(snapshot.Occurrences,
            static occurrence => occurrence.OccurrenceId.Cause.Source == CompositionIssueSource.Input).Severity);
    }

    /// <summary>A producer still cannot publish contradictory severities for one exact finding identity.</summary>
    [Fact]
    public void ConflictingProducerSeveritiesAreRejected()
    {
        CompositionIssueCauseRef cause = new(CompositionIssueSource.OutputNaming, "same.cause", "token");
        CompositionIssue warning = new("same.cause", "Warning.", severity: CompositionIssueSeverity.Warning);
        CompositionIssue error = new("same.cause", "Error.");
        CompositionOutputNamePreview naming = new("test.bin", null, [warning, error],
            [new(warning, cause, "token-a"), new(error, cause, "token-b")]);

        _ = Assert.Throws<InvalidOperationException>(() => CompositionIssueSnapshotProjector.Project(
            Identity, new(Identity, Availability()), [], naming: new(Identity, naming)));
    }

    /// <summary>Ambiguous same-code diagnostics require typed producer correlation rather than an invented index.</summary>
    [Fact]
    public void AmbiguousNamingDiagnosticsRequireOwnerCauses()
    {
        CompositionOutputNamePreview naming = new("test.bin", null,
            [new CompositionIssue("name.warning", "First.", severity: CompositionIssueSeverity.Warning),
                new CompositionIssue("name.warning", "Second.", severity: CompositionIssueSeverity.Warning)]);

        _ = Assert.Throws<ArgumentException>(() => CompositionIssueSnapshotProjector.Project(Identity, new(Identity, Availability()), [], naming: new(Identity, naming)));
    }

    /// <summary>A cause reference must point to an issue of this exact naming result.</summary>
    [Fact]
    public void DanglingNamingCauseIsRejected()
    {
        CompositionIssue current = new("same.code", "Current.");
        CompositionIssue foreign = new("same.code", "Foreign.");
        CompositionOutputNameIssueCause cause = new(foreign, new(CompositionIssueSource.OutputNaming, foreign.Code, "token"), "token");

        _ = Assert.Throws<ArgumentException>(() => new CompositionOutputNamePreview("test.bin", null, [current], [cause]));
    }

    /// <summary>Each source range keeps its own published address space, even alongside a trailing range.</summary>
    [Fact]
    public void InspectionEvidenceRetainsItsOwnSourceSpace()
    {
        InputDiagnosticEvidence evidence = new("bank-local", 6, 4, new ByteRange(0, 2), null);
        CompiledInputArtifactInspectionResult inspection = new("source-a", "a", 6, Hash, 4, [4], new ByteRange(0, 4), Hash,
            new ByteRange(4, 2), CompiledInputArtifactInspectionSeverity.Warning, "input.warning", false,
            CompiledInputArtifactInspectionNextAction.ReviewIgnoredTrailingBytes)
        {
            DiagnosticEvidence = evidence,
        };
        inspection = inspection with { Findings = [CompiledInputArtifactInspectionFinding.FromSummary(inspection)] };
        AuthoringInputSlotStatus slot = new(Route, Token, Identity.Revision, Hash, Hash,
            new InputSelectionMemberReadiness("a", true, ResolvedChildReadiness.Ready, true, null, null), "source-a",
            AuthoringSlotLifecycle.Warning, null, inspection);

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity, new(Identity, Availability()), [slot]);

        Assert.Equal([new CompositionIssueLocation("bank-local", "a", sourceRange: new ByteRange(0, 2)),
            new CompositionIssueLocation("source-a", "a", sourceRange: new ByteRange(4, 2))], Assert.Single(snapshot.Occurrences).Locations);
    }

    /// <summary>Address spaces and coordinate kinds are required before a range can be published.</summary>
    [Fact]
    public void LocationRejectsMissingSpaceAndMixedCoordinates()
    {
        _ = Assert.Throws<ArgumentException>(() => new CompositionIssueLocation(slotId: "a", sourceRange: new ByteRange(0, 4)));
        _ = Assert.Throws<ArgumentException>(() => new CompositionIssueLocation("source-a", sourceRange: new ByteRange(0, 4), outputRange: new ByteRange(0, 4)));
        _ = Assert.Throws<ArgumentException>(() => new CompositionIssueLocation());
        _ = Assert.Throws<ArgumentException>(() => new CompositionIssueLocation("source-a", sourceRange: default(ByteRange)));
    }

    /// <summary>A naming publication from an earlier authoring revision cannot appear in the current list.</summary>
    [Fact]
    public void StaleNamingRevisionIsRejected()
    {
        OutputNamingSummary summary = new("synthetic", "test.bin", "test.bin", "test.bin", false, "test", DateTimeOffset.UnixEpoch, [],
            new OutputNamingAdmissionSummary(Route.RouteId, Hash, Token.Value, 6));
        CompositionOutputNamePreview naming = new("test.bin", summary, [new CompositionIssue("name.warning", "Stale.")]);

        _ = Assert.Throws<ArgumentException>(() => CompositionIssueSnapshotProjector.Project(Identity, new(Identity, Availability()), [], naming: new(Identity, naming)));
    }
}
