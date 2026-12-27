// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Ports;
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
        RuntimeDependencyReadinessSnapshot runtime = new(new(Route.RouteId, Hash, Hash, Token, Identity.Revision, []),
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

    /// <summary>The input owner's BlocksBuild result remains authoritative even for an Error finding.</summary>
    [Fact]
    public void NonBlockingInputFindingCannotRepresentAReadinessRefusal()
    {
        AuthoringInputSlotStatus original = Slot("a", "input.error", CompiledInputArtifactInspectionSeverity.Blocking);
        AuthoringInputSlotStatus slot = new(Route, Token, Identity.Revision, Hash, Hash,
            original.SelectionReadiness, original.AddressSpaceId, original.InspectionLifecycle, null,
            original.Inspection! with { PrimaryFinding = null });
        CapabilityActionBlocker blocker = new(CapabilityActionReadinessIssueCodes.InputBlocked,
            CapabilityReadinessDimension.Input, slot.SlotId, "Prerequisite is blocked.", CapabilityReadinessNextAction.CorrectInput)
        {
            Cause = new CompositionIssueCauseRef(CompositionIssueSource.Input, "input.error", slot.SlotId),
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
        CompiledInputArtifactInspectionResult inspection = CompiledInputArtifactInspectionService.WithPrimaryFinding(
            new("source-a", "a", 6, Hash, 4, [4], new ByteRange(0, 4), Hash, new ByteRange(4, 2))
            {
                DiagnosticEvidence = evidence,
            }, "input.warning", CompositionIssueSeverity.Warning,
            CompiledInputArtifactInspectionNextAction.ReviewIgnoredTrailingBytes);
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

    /// <summary>Every authoring scope field is checked before observations can be wrapped.</summary>
    [Theory]
    [MemberData(nameof(SourceScopeCases))]
    public void TpSvnInputsRejectEveryForeignAuthoringScope(int field)
    {
        ActiveSessionSnapshot session = TpSvnSession();
        CompositionIssueSnapshotIdentity stale = DifferentScope(TpSvnIdentity(session), field);

        _ = Assert.Throws<ArgumentException>(() => CompositionIssueSnapshotProjector.CreateTpSvnInputs(session, stale));
    }

    /// <summary>A new wrapper cannot hide a stale route, token, revision, fingerprint, stamp, path or slot.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void TpSvnInputsRejectForeignSlotEvidence(int field)
    {
        ActiveSessionSnapshot original = TpSvnSession();
        AuthoringInputSlotStatus stale = ForeignTpSvnStatus(original, field);
        ActiveSessionSnapshot session = TpSvnSession(stale);

        _ = Assert.Throws<ArgumentException>(() => CompositionIssueSnapshotProjector.CreateTpSvnInputs(session, TpSvnIdentity(session)));
    }

    /// <summary>Missing derived publication cannot be disguised as an empty TP SVN result.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge)]
    [InlineData(ExperienceIds.GeneralMerge)]
    public void TpSvnInputsRequireTheInspectionDerivedPublication(string workflowId)
    {
        ActiveSessionSnapshot session = TpSvnSession(publishInspection: false, workflowId: workflowId);

        _ = Assert.Throws<ArgumentException>(() => CompositionIssueSnapshotProjector.CreateTpSvnInputs(session, TpSvnIdentity(session)));
    }

    /// <summary>Even an empty collection from another publication is stale rather than a successful empty result.</summary>
    [Fact]
    public void EmptyGeneralTpSvnInputsStillRejectForeignPublication()
    {
        ActiveSessionSnapshot session = TpSvnSession(workflowId: ExperienceIds.GeneralMerge);
        CompositionIssueSnapshotIdentity stale = TpSvnIdentity(session) with { Publication = new ResolutionToken("foreign-publication") };

        _ = Assert.Throws<ArgumentException>(() => CompositionIssueSnapshotProjector.CreateTpSvnInputs(session, stale));

        Assert.Empty(Assert.Single(session.InputSlotStatuses).TpSvnObservations);
    }

    /// <summary>General cannot use an empty observation collection to hide a foreign status identity.</summary>
    [Theory]
    [InlineData(ExperienceIds.GeneralMerge, 0)]
    [InlineData(ExperienceIds.GeneralMerge, 1)]
    [InlineData(ExperienceIds.GeneralMerge, 2)]
    [InlineData(ExperienceIds.GeneralMerge, 5)]
    public void EmptyGeneralTpSvnInputsRejectForeignSlotEvidence(string workflowId, int field)
    {
        ActiveSessionSnapshot original = TpSvnSession(workflowId: workflowId);
        AuthoringInputSlotStatus stale = ForeignTpSvnStatus(original, field);
        ActiveSessionSnapshot session = TpSvnSession(stale, workflowId: workflowId);

        _ = Assert.Throws<ArgumentException>(() => CompositionIssueSnapshotProjector.CreateTpSvnInputs(session, TpSvnIdentity(session)));

        Assert.Empty(stale.TpSvnObservations);
    }

    /// <summary>Undeclared TP SVN and blocked AB inputs still validate their complete content inspection identity.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge)]
    [InlineData(ExperienceIds.AbMerge)]
    public void EmptyTpSvnInputsRejectForeignInspectionContent(string workflowId)
    {
        ResolvedCapability capability = CreateCapability(workflowId,
            validationRequirement: workflowId == ExperienceIds.AbMerge
                ? CompiledValidationRequirements.RejectUniformInputRanges("uniform", CompiledValidationSeverity.Error,
                    "input.uniform", SourceSpace, [new ByteRange(0, 4)]) : null,
            metadataPlan: workflowId == ExperienceIds.AbMerge
                ? Metadata.TpSvnMetadataProjectorTests.CapabilityPlan(workflowId, SourceSpace)
                : MetadataPlanDefinition.Empty);
        AuthoringInputSlotStatus status = InspectWithWorkflowOwner(capability, Identity.Revision,
            new InputSelectionMemberReadiness(SourceSlot, true, ResolvedChildReadiness.Ready, true, null, null),
            SourceSpace, new byte[4], "source.bin");
        ActiveSessionSnapshot original = TpSvnSession(status, workflowId: workflowId, exactCapability: capability);
        AuthoringInputSlotStatus stale = ForeignTpSvnStatus(original, 7);
        ActiveSessionSnapshot session = TpSvnSession(stale, workflowId: workflowId, exactCapability: capability);

        _ = Assert.Throws<ArgumentException>(() => CompositionIssueSnapshotProjector.CreateTpSvnInputs(session, TpSvnIdentity(session)));

        Assert.Empty(status.TpSvnObservations);
        Assert.Empty(CompositionIssueSnapshotProjector.CreateTpSvnInputs(original, TpSvnIdentity(original)));
    }

    /// <summary>A published pre-compilation AB error has no exact inspection scope for TP SVN projection.</summary>
    [Fact]
    public void AbInputBlockedBeforeCompilationRejectsTpSvnProjection()
    {
        ResolvedCapabilityRoute route = CreateRoute(ExperienceIds.AbMerge);
        AuthoringCapabilityCatalogSnapshot catalog = AuthoringCapabilityCatalogSnapshot.FromDynamicRoute(route, [TpSlot]);
        AuthoringSessionState state = new(ExperienceIds.AbMerge);
        Assert.True(state.Activate(catalog).Succeeded);
        AuthoringSlotInspectionBatchStartResult started = state.BeginSlotFileInspections(
            new Dictionary<string, string>(StringComparer.Ordinal) { [TpSlot] = "source.bin" });
        Assert.True(started.Succeeded);
        byte[] bytes = [0xC0, 0x19, 0x49, 0x14];
        FileStamp stamp = FileStamp.FromBytes(bytes);
        AuthoringInputSlotStatus status = AuthoringInputSlotInspectionService.BlockBeforeCompilation(
            route, started.Snapshot!.AuthoringRevision, TpSlot, TpSpace, "AB_FORMAT_CONFIGURATION_INVALID",
            "The format configuration is unavailable.", stamp, "source.bin",
            new SelectedFileContentInspection(stamp, acceptedBytes: bytes));
        AuthoringSessionTransitionResult completed = state.TryCompleteSlotFileInspectionBatch(
            catalog, started.Leases, new Dictionary<string, AuthoringInputSlotStatus>(StringComparer.Ordinal) { [TpSlot] = status });
        Assert.True(completed.Succeeded);
        ActiveSessionSnapshot session = Assert.IsType<ActiveSessionSnapshot>(completed.Snapshot);

        ArgumentException exception = Assert.Throws<ArgumentException>(() =>
            CompositionIssueSnapshotProjector.CreateTpSvnInputs(session, TpSvnIdentity(session)));

        Assert.Equal("session", exception.ParamName);
        Assert.Equal(AuthoringSlotLifecycle.Error, Assert.Single(session.Slots).Lifecycle);
        Assert.Equal(stamp, Assert.Single(session.Slots).FileStamp);
        Assert.Equal(stamp, status.FileStamp);
        Assert.Equal("AB_FORMAT_CONFIGURATION_INVALID", status.SelectionReadiness.IssueCode);
        Assert.True(status.SelectionReadiness.IsSelected);
        Assert.Equal(ResolvedChildReadiness.Blocked, status.Readiness);
        Assert.False(status.CanSelect);
        Assert.Equal(new InputSelectionNextAction(InputSelectionNextActionKind.CorrectSelection, TpSlot),
            status.ReadinessNextAction);
        Assert.Null(status.InspectionLifecycle);
        Assert.Null(status.Inspection);
        Assert.Null(status.AcceptedBytes);
        Assert.Empty(status.TpSvnObservations);
        Assert.Null(session.ExactCapability);
        Assert.Null(session.CompilationFingerprint);
        Assert.Empty(session.DerivedPublications);
        Assert.False(session.HasCurrentInputInspection);
    }

    /// <summary>The real General shape owns selected-file captures without fabricating TP SVN slot inspection publications.</summary>
    [Theory]
    [InlineData(ExperienceIds.GeneralMerge)]
    public void GeneralWithoutSlotInspectionStatusesHasNoTpSvnInputs(string workflowId)
    {
        ActiveSessionSnapshot session = TpSvnSession(publishInspection: false, workflowId: workflowId, includeStatuses: false);

        IReadOnlyList<CompositionIssueTpSvnInput> inputs = CompositionIssueSnapshotProjector.CreateTpSvnInputs(session, TpSvnIdentity(session));

        Assert.Empty(inputs);
        Assert.Empty(session.InputSlotStatuses);
        Assert.Empty(session.DerivedPublications);
    }

    /// <summary>General's no-status shape still rejects a capability from a different catalog publication.</summary>
    [Theory]
    [InlineData(ExperienceIds.GeneralMerge)]
    public void GeneralWithoutSlotStatusesRejectsForeignExactCapability(string workflowId)
    {
        ActiveSessionSnapshot session = TpSvnSession(publishInspection: false, workflowId: workflowId, includeStatuses: false,
            publication: new ResolutionToken("foreign-publication"));

        _ = Assert.Throws<ArgumentException>(() => CompositionIssueSnapshotProjector.CreateTpSvnInputs(session, TpSvnIdentity(session)));
    }

    /// <summary>Equivalent adoption retains bytes and the decoded instance but requires the post-adoption identity.</summary>
    [Fact]
    public void EquivalentTpSvnAdoptionRetainsTheObservationAndRejectsTheOldIdentity()
    {
        ActiveSessionSnapshot original = TpSvnSession();
        AuthoringInputSlotStatus status = Assert.Single(original.InputSlotStatuses);
        AuthoringInputSlotStatus rebound = status.RebindEquivalentCapability(original.ExactCapability!, new AuthoringRevision(8));
        ActiveSessionSnapshot adopted = TpSvnSession(rebound, revision: new AuthoringRevision(8));
        CompositionIssueSnapshotIdentity identity = TpSvnIdentity(adopted);

        IReadOnlyList<CompositionIssueTpSvnInput> inputs = CompositionIssueSnapshotProjector.CreateTpSvnInputs(adopted, identity);

        Assert.Same(status.AcceptedByteArray, rebound.AcceptedByteArray);
        Assert.Same(Assert.Single(status.TpSvnObservations), Assert.Single(rebound.TpSvnObservations));
        Assert.Same(Assert.Single(status.TpSvnObservations).Observation, Assert.Single(inputs).Observation);
        Assert.Equal([new CompositionIssueTpSvnInput(identity, TpSlot, Assert.Single(status.TpSvnObservations).Observation)], inputs);
        _ = Assert.Throws<ArgumentException>(() => CompositionIssueSnapshotProjector.CreateTpSvnInputs(adopted, TpSvnIdentity(original)));
    }

    /// <summary>Both the input container and the published view are isolated while accepted bytes are reused.</summary>
    [Fact]
    public void TpSvnObservationCollectionOwnsItsContainerAndExposesAReadOnlyView()
    {
        AuthoringInputSlotStatus original = Assert.Single(TpSvnSession().InputSlotStatuses);
        AuthoringTpSvnObservation entry = Assert.Single(original.TpSvnObservations);
        List<AuthoringTpSvnObservation> source = [entry];
        AuthoringInputSlotStatus retained = original.WithTpSvnObservations(source);
        source.Clear();
        IList<AuthoringTpSvnObservation> published = Assert.IsType<IList<AuthoringTpSvnObservation>>(
            retained.TpSvnObservations, exactMatch: false);

        _ = Assert.Throws<NotSupportedException>(published.Clear);

        Assert.Equal([entry], retained.TpSvnObservations);
        Assert.Same(entry, Assert.Single(retained.TpSvnObservations));
        Assert.Same(original.AcceptedByteArray, retained.AcceptedByteArray);
        Assert.Equivalent(original, retained, strict: true);
    }
}
