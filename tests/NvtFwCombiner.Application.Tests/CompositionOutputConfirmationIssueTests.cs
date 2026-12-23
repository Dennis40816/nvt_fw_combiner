// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests;

/// <summary>Checks occurrence accounting and confirmation publication identity without running firmware.</summary>
public sealed class CompositionOutputConfirmationIssueTests
{
    private const string Hash = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string AdvisoryCode = InputArtifactInspectionIssueCodes.AbVersionMetadataUnknown;
    private static readonly CapabilityRouteIdentity Route = new("SYNTHETIC", ExperienceIds.StandardMerge, "single", "map");
    private static readonly CompositionIssueSnapshotIdentity Identity = new(
        Route.WorkflowId, Route.RouteId, new AuthoringRevision(7), new ResolutionToken("issues"), CompositionIssueStage.Authoring);

    /// <summary>Two naming references to the same input advisory count as one complete occurrence.</summary>
    [Fact]
    public void SharedCauseWithManyReferencesCountsOnce()
    {
        AuthoringInputSlotStatus slot = AdvisorySlot("a");
        CompositionIssueCauseRef cause = new(CompositionIssueSource.Input, AdvisoryCode, "a");
        CompositionIssue first = new("output-naming.metadata-unknown", "First token.", severity: CompositionIssueSeverity.Warning);
        CompositionIssue second = new("output-naming.metadata-unknown", "Second token.", severity: CompositionIssueSeverity.Warning);
        CompositionIssueLocation location = new("source-a", "a");
        CompositionOutputNamePreview naming = new("test.bin", null, [first, second],
            [new(first, cause, "dp-a", location), new(second, cause, "dp-b", location)]);

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity,
            new(Identity, new CapabilityActionAvailability([])), [slot], naming: new(Identity, naming));

        CompositionIssueOccurrence expected = new(new(Identity, cause), CompositionIssueSeverity.Warning,
            [new(cause, CompositionIssueSeverity.Warning,
                new CompositionIssueInputDetail(null, CompiledInputArtifactInspectionNextAction.ReviewUnknownVersion), [location]),
                new(new(CompositionIssueSource.OutputNaming, first.Code, "dp-a"), CompositionIssueSeverity.Warning,
                    new CompositionIssueNamingDetail(first), [location]),
                new(new(CompositionIssueSource.OutputNaming, second.Code, "dp-b"), CompositionIssueSeverity.Warning,
                    new CompositionIssueNamingDetail(second), [location])], new CompositionIssueSlotTarget("a"));
        AssertSnapshot(snapshot, [expected], [], 1);
    }

    /// <summary>Two slots retain two occurrences even with the same diagnostic code and source hash.</summary>
    [Fact]
    public void TwoSlotsCountTwice()
    {
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity,
            new(Identity, new CapabilityActionAvailability([])), [AdvisorySlot("b"), AdvisorySlot("a")]);

        AssertSnapshot(snapshot, [ExpectedAdvisory("a"), ExpectedAdvisory("b")], [], 2);
    }

    /// <summary>A1 findings with the same slot and code retain both ranges beyond the primary summary.</summary>
    [Fact]
    public void TwoInputFindingRangesCountTwice()
    {
        CompositionIssue first = new("input.same", "First range.", "a-rule", CompositionIssueSeverity.Warning);
        CompositionIssue second = new("input.same", "Second range.", "b-rule", CompositionIssueSeverity.Warning);
        InputDiagnosticEvidence firstEvidence = new("source", null, null, new ByteRange(0, 2), 0xAA);
        InputDiagnosticEvidence secondEvidence = new("source", null, null, new ByteRange(2, 2), 0xBB);
        CompiledInputArtifactInspectionResult inspection = new("source", "tp", 4, Hash, 4, [4], new ByteRange(0, 4), Hash,
            null, CompiledInputArtifactInspectionSeverity.Warning, "input.same", false, CompiledInputArtifactInspectionNextAction.None)
        {
            IssueOperationId = "a-rule",
            DiagnosticEvidence = firstEvidence,
            Findings = [new(new("tp", "source", "input.same", new ByteRange(0, 2), "a-rule"),
                CompositionIssueSeverity.Warning, CompiledInputArtifactInspectionNextAction.None, firstEvidence, first),
                new(new("tp", "source", "input.same", new ByteRange(2, 2), "b-rule"),
                    CompositionIssueSeverity.Warning, CompiledInputArtifactInspectionNextAction.None, secondEvidence, second)],
        };
        AuthoringInputSlotStatus slot = new(Route, Identity.Publication!.Value, Identity.Revision, Hash, Hash,
            new("tp", true, ResolvedChildReadiness.Ready, true, null, null), "source", AuthoringSlotLifecycle.Warning, null, inspection);

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity,
            new(Identity, new CapabilityActionAvailability([])), [slot]);

        CompositionIssueLocation firstLocation = new("source", "tp", operationId: "a-rule", sourceRange: new ByteRange(0, 2));
        CompositionIssueLocation secondLocation = new("source", "tp", operationId: "b-rule", sourceRange: new ByteRange(2, 2));
        CompositionIssueCauseRef reference = new(CompositionIssueSource.Input, "input.same", "tp");
        AssertSnapshot(snapshot,
            [new(new(Identity, reference with { Location = firstLocation }), CompositionIssueSeverity.Warning,
                [new(reference, CompositionIssueSeverity.Warning,
                    new CompositionIssueInputDetail(inspection, CompiledInputArtifactInspectionNextAction.None), [firstLocation])],
                new CompositionIssueSlotTarget("tp")),
                new(new(Identity, reference with { Location = secondLocation }), CompositionIssueSeverity.Warning,
                    [new(reference, CompositionIssueSeverity.Warning,
                        new CompositionIssueInputDetail(null, CompiledInputArtifactInspectionNextAction.None), [secondLocation])],
                    new CompositionIssueSlotTarget("tp"))], [], 2);
    }

    /// <summary>Two owner-decoded ranges in one slot count twice without collapsing the shared group.</summary>
    [Fact]
    public void TwoRangesCountTwice()
    {
        TpSvnObservation first = new("tp-svn", new FirmwareAddressedRange("source", new ByteRange(0, 4)), [0, 0, 0, 0]);
        TpSvnObservation second = new("tp-svn", new FirmwareAddressedRange("source", new ByteRange(4, 4)), [0, 0, 0, 0]);

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity,
            new(Identity, new CapabilityActionAvailability([])), [],
            tpSvn: [new(Identity, "tp", first), new(Identity, "tp", second)]);

        CompositionIssueLocation firstLocation = new("source", "tp", sourceRange: new ByteRange(0, 4));
        CompositionIssueLocation secondLocation = new("source", "tp", sourceRange: new ByteRange(4, 4));
        CompositionIssueCauseRef firstCause = new(CompositionIssueSource.TpSvn, "metadata.tp-svn.not-stamped", "tp", "NotStamped", firstLocation);
        CompositionIssueCauseRef secondCause = firstCause with { Location = secondLocation };
        AssertSnapshot(snapshot,
            [new(new(Identity, firstCause), CompositionIssueSeverity.Warning,
                [new(firstCause, CompositionIssueSeverity.Warning, new CompositionIssueTpSvnDetail(first), [firstLocation])],
                new CompositionIssueSlotTarget("tp")),
                new(new(Identity, secondCause), CompositionIssueSeverity.Warning,
                    [new(secondCause, CompositionIssueSeverity.Warning, new CompositionIssueTpSvnDetail(second), [secondLocation])],
                    new CompositionIssueSlotTarget("tp"))], [], 2);
        Assert.Equal(new CompositionIssueGroupKey("metadata.tp-svn.not-stamped", CompositionIssueSeverity.Warning, "NotStamped"),
            Assert.Single(snapshot.Groups).Key);
    }

    /// <summary>Info and Error stay terminal findings while pending reasons have no warning severity.</summary>
    [Theory]
    [InlineData(CompositionIssueSeverity.Info)]
    [InlineData(CompositionIssueSeverity.Error)]
    public void OtherSeveritiesAndPendingDoNotCount(string severity)
    {
        CompositionIssue issue = new("output-naming.dummy-dp", "Owner detail.", severity: severity);
        CompositionIssueCauseRef cause = new(CompositionIssueSource.OutputNaming, issue.Code, "dp");
        CompositionOutputNamePreview naming = new("test.bin", null, [issue], [new(issue, cause, "dp")]);
        CompositionIssuePendingReason pending = new(CompositionIssuePendingKind.RuntimeRefresh,
            new(CompositionIssueSource.Capability, "runtime.pending", "runtime"), "Refresh pending.");

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity,
            new(Identity, new CapabilityActionAvailability([])), [], naming: new(Identity, naming), transientReasons: [pending]);

        AssertSnapshot(snapshot, [ExpectedNaming(Identity, cause, issue, "dp")], [pending], 0);
    }

    /// <summary>A pending-only publication has zero warnings and no terminal groups.</summary>
    [Fact]
    public void PendingWithoutTerminalIssuesCountsZero()
    {
        CompositionIssuePendingReason pending = new(CompositionIssuePendingKind.InspectionRunning,
            new(CompositionIssueSource.Input, "inspection.pending", "tp"));

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity,
            new(Identity, new CapabilityActionAvailability([])), [], transientReasons: [pending]);

        AssertSnapshot(snapshot, [], [pending], 0);
    }

    /// <summary>A multiline naming warning without an input advisory contributes one occurrence.</summary>
    [Fact]
    public void NamingWarningWithoutInputAdvisoryCountsOne()
    {
        CompositionIssue issue = new("output-naming.metadata-unknown", "First line.\nSecond line.", severity: CompositionIssueSeverity.Warning);
        CompositionIssueCauseRef cause = new(CompositionIssueSource.OutputNaming, issue.Code, "dp");
        CompositionOutputNamePreview naming = new("test.bin", null, [issue], [new(issue, cause, "dp")]);

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity,
            new(Identity, new CapabilityActionAvailability([])), [], naming: new(Identity, naming));

        AssertSnapshot(snapshot, [ExpectedNaming(Identity, cause, issue, "dp")], [], 1);
    }

    /// <summary>A global system warning contributes one occurrence without an input or naming reference.</summary>
    [Fact]
    public void GlobalSystemWarningCountsOne()
    {
        ActionableSystemDiagnostic diagnostic = new("system.warning", SystemDiagnosticCategory.CapabilityCatalog,
            SystemDiagnosticSeverity.Warning, "Retained publication.", "Review.");
        SystemInformationSnapshot system = new(1, DateTimeOffset.UnixEpoch, "synthetic", new("test", "test", "test"),
            CanonicalSupportMatrixCatalogState.Current, null, null, null, "issues", [],
            new(ExternalProcessorEnvironmentState.Current, 1, 1, 0, []), [diagnostic]);

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity,
            new(Identity, new CapabilityActionAvailability([])), [], systemInformation: system);

        CompositionIssueCauseRef cause = new(CompositionIssueSource.SystemDiagnostic, "system.warning", "CapabilityCatalog");
        AssertSnapshot(snapshot, [new(new(Identity, cause), CompositionIssueSeverity.Warning,
            [new(cause, CompositionIssueSeverity.Warning, new CompositionIssueSystemDetail(diagnostic), [])], null)], [], 1);
    }

    /// <summary>A precise cause resolves to its complete occurrence identity.</summary>
    [Fact]
    public void FindOccurrenceReturnsUniqueMatch()
    {
        CompositionIssueSnapshot snapshot = RangeNamingSnapshot();
        CompositionIssueCauseRef cause = new(CompositionIssueSource.Input, "input.same", "tp",
            Location: new("source", "tp", sourceRange: new ByteRange(0, 2)));

        Assert.Equal(new CompositionIssueOccurrenceId(Identity, cause), snapshot.FindOccurrence(cause));
    }

    /// <summary>A reference absent from the publication resolves to null.</summary>
    [Fact]
    public void FindOccurrenceReturnsNullForAbsentReference()
    {
        CompositionIssueSnapshot snapshot = RangeNamingSnapshot();

        Assert.Null(snapshot.FindOccurrence(new(CompositionIssueSource.Input, "input.absent", "tp")));
    }

    /// <summary>A shared naming alias never selects the first range candidate in either ordering.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FindOccurrenceReturnsNullForAmbiguousReference(bool reverse)
    {
        CompositionIssueSnapshot original = RangeNamingSnapshot();
        CompositionIssueSnapshot snapshot = new(Identity,
            reverse ? [.. original.Occurrences.Reverse()] : original.Occurrences, []);

        Assert.Null(snapshot.FindOccurrence(new(CompositionIssueSource.OutputNaming, "naming.same", "token")));
    }

    /// <summary>Confirmation rejects a different workflow.</summary>
    [Fact]
    public async Task PrepareRejectsForeignWorkflow()
    {
        await AssertRejectedScopeAsync(static identity => identity with { WorkflowId = ExperienceIds.StandardMerge });
    }

    /// <summary>Confirmation rejects a different route.</summary>
    [Fact]
    public async Task PrepareRejectsForeignRoute()
    {
        await AssertRejectedScopeAsync(static identity => identity with { RouteId = "foreign-route" });
    }

    /// <summary>Confirmation rejects a different authoring revision.</summary>
    [Fact]
    public async Task PrepareRejectsForeignRevision()
    {
        await AssertRejectedScopeAsync(static identity => identity with { Revision = new AuthoringRevision(8) });
    }

    /// <summary>Confirmation rejects a different catalog publication.</summary>
    [Fact]
    public async Task PrepareRejectsForeignPublication()
    {
        await AssertRejectedScopeAsync(static identity => identity with { Publication = new ResolutionToken("foreign-publication") });
    }

    /// <summary>Confirmation accepts only Authoring stage even when every other field agrees.</summary>
    [Fact]
    public async Task PrepareRejectsNonAuthoringStage()
    {
        await AssertRejectedScopeAsync(static identity => identity with { Stage = CompositionIssueStage.Preview });
    }

    /// <summary>Confirmation cannot acquire a run identity even with Authoring stage.</summary>
    [Fact]
    public async Task PrepareRejectsRunId()
    {
        await AssertRejectedScopeAsync(static identity => identity with { RunId = "run-1" });
    }

    /// <summary>Naming association rejects missing, extra, and equal-valued replacement issue instances.</summary>
    [Theory]
    [InlineData("missing")]
    [InlineData("extra")]
    [InlineData("replacement")]
    public async Task PrepareRejectsNamingIssueMismatch(string mismatch)
    {
        ConfirmationFixture fixture = new();
        CompositionIssue issue = new("naming.warning", "Owner detail.", severity: CompositionIssueSeverity.Warning);
        CompositionOutputPreparation output = new(new("published.bin", null, [issue]), []);
        CompositionIssue replacement = new(issue.Code, issue.Message, issue.OperationId, issue.Severity);
        CompositionIssue[] recorded = mismatch switch
        {
            "missing" => [],
            "extra" => [issue, new("naming.extra", "Extra detail.", severity: CompositionIssueSeverity.Warning)],
            "replacement" => [replacement],
            _ => throw new ArgumentOutOfRangeException(nameof(mismatch)),
        };
        CompositionIssueSnapshot snapshot = fixture.Project(new("published.bin", null, recorded));

        ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => fixture.Naming.PrepareBundleProposalAsync(
            fixture.Session, output, snapshot, TestContext.Current.CancellationToken).AsTask());

        Assert.Equal("issues", exception.ParamName);
        Assert.Equal([issue], output.OutputName.Issues);
    }

    /// <summary>A preparation that was admitted for another route, revision or publication is rejected, even with no naming issue.</summary>
    [Theory]
    [InlineData("route")]
    [InlineData("revision")]
    [InlineData("publication")]
    public async Task PrepareRejectsPreparationOfAnotherScope(string changed)
    {
        ConfirmationFixture fixture = new();
        OutputNamingAdmissionSummary admission = new(
            changed == "route" ? "foreign-route" : fixture.Session.SelectedRouteId, Hash,
            changed == "publication" ? "foreign-token" : fixture.Session.ResolutionToken.Value,
            changed == "revision" ? 6 : 7);
        CompositionOutputPreparation output = new(new("published.bin", NamingSummary(admission), []), []);
        CompositionIssueSnapshot snapshot = fixture.Project(new("published.bin", null, []));

        ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => fixture.Naming.PrepareBundleProposalAsync(
            fixture.Session, output, snapshot, TestContext.Current.CancellationToken).AsTask());

        Assert.Equal("outputPreparation", exception.ParamName);
    }

    /// <summary>A preparation that was admitted for the accepted scope is accepted.</summary>
    [Fact]
    public async Task PrepareAcceptsPreparationOfTheAcceptedScope()
    {
        ConfirmationFixture fixture = new();
        OutputNamingAdmissionSummary admission = new(fixture.Session.SelectedRouteId, Hash, fixture.Session.ResolutionToken.Value, 7);
        CompositionOutputPreparation output = new(new("published.bin", NamingSummary(admission), []), []);
        CompositionIssueSnapshot snapshot = fixture.Project(output.OutputName);

        CompositionOutputBundleProposal proposal = (await fixture.Naming.PrepareBundleProposalAsync(
            fixture.Session, output, snapshot, TestContext.Current.CancellationToken)).Proposal!;

        Assert.Same(output, proposal.OutputPreparation);
        Assert.Same(snapshot, proposal.Confirmation!.IssueSnapshot);
        Assert.Equal(DateTimeOffset.UnixEpoch, proposal.ResolvedAtUtc);
    }

    /// <summary>A cancelled caller gets a cancelled task from both snapshot overloads, not a synchronous exception.</summary>
    [Fact]
    public async Task SnapshotOverloadsReportCancellationThroughTheTask()
    {
        ConfirmationFixture fixture = new();
        CompositionOutputPreparation output = new(new("published.bin", null, []), []);
        CompositionIssueSnapshot snapshot = fixture.Project(output.OutputName);
        CompositionOutputBundleProposal proposal = (await fixture.Naming.PrepareBundleProposalAsync(
            fixture.Session, output, snapshot, TestContext.Current.CancellationToken)).Proposal!;
        CancellationToken cancelled = new(canceled: true);

        Task<(CompositionOutputBundleProposal? Proposal, CompositionRefusal? Refusal)> prepare = fixture.Naming.PrepareBundleProposalAsync(
            fixture.Session, output, snapshot, cancelled).AsTask();
        Task<bool> current = fixture.Naming.IsProposalCurrentAsync(proposal, snapshot, cancelled).AsTask();

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => prepare);
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => current);
    }

    /// <summary>The supplied output and exact issue publication survive confirmation without another clock or naming read.</summary>
    [Fact]
    public async Task PrepareKeepsExactPreparationAndCompleteSnapshot()
    {
        ConfirmationFixture fixture = new();
        CompositionIssue issue = new("naming.warning", "Owner detail.", severity: CompositionIssueSeverity.Warning);
        CompositionOutputPreparation output = new(new("published.bin", null, [issue]), []);
        CompositionIssueSnapshot snapshot = fixture.Project(output.OutputName);

        CompositionOutputBundleProposal proposal = (await fixture.Naming.PrepareBundleProposalAsync(
            fixture.Session, output, snapshot, TestContext.Current.CancellationToken)).Proposal!;

        Assert.Same(output, proposal.OutputPreparation);
        Assert.Same(snapshot, proposal.Confirmation!.IssueSnapshot);
        Assert.Equal("published", proposal.FolderName);
        Assert.Null(proposal.ResolvedAtUtc);
        Assert.Empty(proposal.Sources);
        Assert.Same(fixture.Session, proposal.ConfirmationSession);
        Assert.Same(output, proposal.Admission.OutputPreparation);
        Assert.Equivalent(ExpectedConfirmation(ExperienceIds.GeneralMerge, snapshot), proposal.Confirmation, strict: true);
        CompositionIssueCauseRef cause = new(CompositionIssueSource.OutputNaming, "naming.warning", "");
        CompositionIssueSnapshot expected = new(Scope(fixture.Session),
            [new(new(Scope(fixture.Session), cause), CompositionIssueSeverity.Warning,
                [new(cause, CompositionIssueSeverity.Warning, new CompositionIssueNamingDetail(issue), [])], null)], []);
        Assert.Equivalent(expected, snapshot, strict: true);
        Assert.Equal(1, snapshot.WarningOccurrenceCount);
    }

    /// <summary>Multiple naming issue instances may belong to one correlated input occurrence.</summary>
    [Fact]
    public async Task PrepareAcceptsNamingReferencesGroupedIntoOneOccurrence()
    {
        ConfirmationFixture fixture = new();
        CompositionIssue first = new("naming.warning", "First token.", severity: CompositionIssueSeverity.Warning);
        CompositionIssue second = new("naming.warning", "Second token.", severity: CompositionIssueSeverity.Warning);
        CompositionIssueCauseRef cause = new(CompositionIssueSource.Input, AdvisoryCode, "tp");
        CompositionOutputPreparation output = new(new("published.bin", null, [first, second],
            [new(first, cause, "tp-a"), new(second, cause, "tp-b")]), []);
        CompositionIssueSnapshot snapshot = fixture.Project(output.OutputName);

        CompositionOutputBundleProposal proposal = (await fixture.Naming.PrepareBundleProposalAsync(
            fixture.Session, output, snapshot, TestContext.Current.CancellationToken)).Proposal!;

        CompositionIssueSnapshotIdentity identity = Scope(fixture.Session);
        CompositionIssueSnapshot expected = new(identity,
            [new(new(identity, cause), CompositionIssueSeverity.Warning,
                [new(new(CompositionIssueSource.OutputNaming, "naming.warning", "tp-a"), CompositionIssueSeverity.Warning,
                    new CompositionIssueNamingDetail(first), []),
                    new(new(CompositionIssueSource.OutputNaming, "naming.warning", "tp-b"), CompositionIssueSeverity.Warning,
                        new CompositionIssueNamingDetail(second), [])], new CompositionIssueOutputNameTokenTarget("tp-a"))], []);
        Assert.Same(output, proposal.OutputPreparation);
        Assert.Same(snapshot, proposal.Confirmation!.IssueSnapshot);
        Assert.Equivalent(expected, snapshot, strict: true);
        Assert.Equivalent(ExpectedConfirmation(ExperienceIds.GeneralMerge, expected), proposal.Confirmation, strict: true);
        Assert.Equal(1, snapshot.WarningOccurrenceCount);
    }

    /// <summary>Reloading the same definitions invalidates the publication used for output naming.</summary>
    [Fact]
    public void AcceptedOutputRejectsCompilationAfterCatalogReload()
    {
        ConfirmationFixture fixture = new();
        Assert.True(fixture.Catalog.Reload(TestContext.Current.CancellationToken).Succeeded);

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() =>
            fixture.Naming.ResolveAcceptedOutput(fixture.Session));

        Assert.Equal("Output naming requires the current accepted capability publication.", error.Message);
    }

    /// <summary>The same issue instance passes the existing current-publication checks.</summary>
    [Fact]
    public async Task FreshnessAcceptsSameSnapshotInstance()
    {
        ConfirmationFixture fixture = new();
        CompositionOutputPreparation output = new(new("published.bin", null, []), []);
        CompositionIssueSnapshot snapshot = fixture.Project(output.OutputName);
        CompositionOutputBundleProposal proposal = (await fixture.Naming.PrepareBundleProposalAsync(
            fixture.Session, output, snapshot, TestContext.Current.CancellationToken)).Proposal!;

        Assert.True(await fixture.Naming.IsProposalCurrentAsync(proposal, snapshot, TestContext.Current.CancellationToken));
        Assert.Equivalent(ExpectedConfirmation(ExperienceIds.GeneralMerge, snapshot), proposal.Confirmation, strict: true);
    }

    /// <summary>Equal content is insufficient when a different publication instance is current.</summary>
    [Fact]
    public async Task FreshnessRejectsEqualButDifferentSnapshotInstance()
    {
        ConfirmationFixture fixture = new();
        CompositionOutputPreparation output = new(new("published.bin", null, []), []);
        CompositionIssueSnapshot snapshot = fixture.Project(output.OutputName);
        CompositionOutputBundleProposal proposal = (await fixture.Naming.PrepareBundleProposalAsync(
            fixture.Session, output, snapshot, TestContext.Current.CancellationToken)).Proposal!;
        CompositionIssueSnapshot replacement = fixture.Project(output.OutputName);

        Assert.NotSame(snapshot, replacement);
        Assert.Equivalent(snapshot, replacement, strict: true);
        Assert.False(await fixture.Naming.IsProposalCurrentAsync(proposal, replacement, TestContext.Current.CancellationToken));
        Assert.Same(snapshot, proposal.Confirmation!.IssueSnapshot);
    }

    /// <summary>The issue instance check does not bypass catalog invalidation.</summary>
    [Fact]
    public async Task FreshnessRejectsReloadedCatalogWithSameSnapshot()
    {
        ConfirmationFixture fixture = new();
        CompositionOutputPreparation output = new(new("published.bin", null, []), []);
        CompositionIssueSnapshot snapshot = fixture.Project(output.OutputName);
        CompositionOutputBundleProposal proposal = (await fixture.Naming.PrepareBundleProposalAsync(
            fixture.Session, output, snapshot, TestContext.Current.CancellationToken)).Proposal!;
        Assert.True(fixture.Catalog.Reload(TestContext.Current.CancellationToken).Succeeded);

        Assert.False(await fixture.Naming.IsProposalCurrentAsync(proposal, snapshot, TestContext.Current.CancellationToken));
        Assert.Same(snapshot, proposal.Confirmation!.IssueSnapshot);
    }

    /// <summary>The issue instance check still delegates to the AB format assessor.</summary>
    [Fact]
    public async Task FreshnessRejectsAbFormatRefusalWithSameSnapshot()
    {
        ConfirmationFixture fixture = new(ExperienceIds.AbMerge);
        CompositionOutputPreparation output = new(new("published.bin", null, []), []);
        CompositionIssueSnapshot snapshot = fixture.Project(output.OutputName);
        CompositionOutputBundleProposal proposal = (await fixture.Naming.PrepareBundleProposalAsync(
            fixture.Session, output, snapshot, TestContext.Current.CancellationToken)).Proposal!;
        Assert.True(await fixture.Naming.IsProposalCurrentAsync(proposal, snapshot, TestContext.Current.CancellationToken));
        fixture.FormatIssues = [new("format.changed", "The current format is refused.")];

        Assert.False(await fixture.Naming.IsProposalCurrentAsync(proposal, snapshot, TestContext.Current.CancellationToken));
        Assert.Equivalent(ExpectedConfirmation(ExperienceIds.AbMerge, snapshot), proposal.Confirmation, strict: true);
    }

    /// <summary>The legacy overload preserves its naming behavior and records no issue publication.</summary>
    [Fact]
    public async Task OldOverloadLeavesSnapshotUnrecorded()
    {
        ConfirmationFixture fixture = new(ExperienceIds.GeneralMerge, [DateTimeOffset.UnixEpoch]);

        CompositionOutputBundleProposal proposal = (await fixture.Naming.PrepareBundleProposalAsync(
            fixture.Session, TestContext.Current.CancellationToken)).Proposal!;

        Assert.Null(proposal.Confirmation!.IssueSnapshot);
        Assert.Equal("synthetic-customized-merge.bin", proposal.OutputPreparation.OutputName.FileName);
        Assert.Equal("synthetic-customized-merge", proposal.FolderName);
        Assert.Equivalent(new CompositionOutputPreparation(new("synthetic-customized-merge.bin", null, []), []),
            proposal.OutputPreparation, strict: true);
        Assert.Equivalent(ExpectedConfirmation(ExperienceIds.GeneralMerge, null), proposal.Confirmation, strict: true);
        Assert.True(await fixture.Naming.IsProposalCurrentAsync(proposal, TestContext.Current.CancellationToken));
        Assert.False(await fixture.Naming.IsProposalCurrentAsync(proposal,
            fixture.Project(proposal.OutputPreparation.OutputName), TestContext.Current.CancellationToken));
    }

    private static async Task AssertRejectedScopeAsync(Func<CompositionIssueSnapshotIdentity, CompositionIssueSnapshotIdentity> change)
    {
        ConfirmationFixture fixture = new();
        CompositionOutputPreparation output = new(new("published.bin", null, []), []);
        CompositionIssueSnapshot snapshot = new(change(Scope(fixture.Session)), [], []);

        ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => fixture.Naming.PrepareBundleProposalAsync(
            fixture.Session, output, snapshot, TestContext.Current.CancellationToken).AsTask());

        Assert.Equal("issues", exception.ParamName);
        Assert.Equivalent(new CompositionOutputPreparation(new("published.bin", null, []), []), output, strict: true);
    }

    private static CompositionOutputConfirmationSummary ExpectedConfirmation(string workflow, CompositionIssueSnapshot? issues)
    {
        return new("NT-HEADLESS", workflow, null, 8, null, [], false)
        {
            IssueSnapshot = issues,
            FlashMap = new(workflow + "-map", "Common"),
            TopologyRequirement = TopologyRequirement.NoTopologyConstraint(),
        };
    }

    private static OutputNamingSummary NamingSummary(OutputNamingAdmissionSummary admission)
    {
        return new("synthetic", "published.bin", "published.bin", "published.bin", false, "test",
            DateTimeOffset.UnixEpoch, [], admission);
    }

    private static CompositionIssueSnapshotIdentity Scope(ActiveSessionSnapshot session)
    {
        return new(session.WorkflowId, session.SelectedRouteId, session.AuthoringRevision,
            session.ResolutionToken, CompositionIssueStage.Authoring);
    }

    private static void AssertSnapshot(CompositionIssueSnapshot snapshot, CompositionIssueOccurrence[] occurrences,
        CompositionIssuePendingReason[] pending, int expectedWarnings)
    {
        Assert.Equal(expectedWarnings, snapshot.WarningOccurrenceCount);
        Assert.Equivalent(new CompositionIssueSnapshot(Identity, occurrences, pending), snapshot, strict: true);
        Assert.Equal(occurrences.Select(static occurrence => occurrence.OccurrenceId),
            snapshot.Occurrences.Select(static occurrence => occurrence.OccurrenceId));
    }

    private static AuthoringInputSlotStatus AdvisorySlot(string slot)
    {
        CompiledInputArtifactInspectionResult inspection = new("source-" + slot, slot, 4, Hash, 4, [4],
            new ByteRange(0, 4), Hash, null, CompiledInputArtifactInspectionSeverity.Valid,
            InputArtifactInspectionIssueCodes.Ready, false, CompiledInputArtifactInspectionNextAction.None);
        return new(Route, Identity.Publication!.Value, Identity.Revision, Hash, Hash,
            new(slot, true, ResolvedChildReadiness.Ready, true, null, null), "source-" + slot,
            AuthoringSlotLifecycle.Warning, null, inspection,
            observation: new([], [new(AdvisoryCode, CompiledInputArtifactInspectionNextAction.ReviewUnknownVersion)]));
    }

    private static CompositionIssueOccurrence ExpectedAdvisory(string slot)
    {
        CompositionIssueCauseRef cause = new(CompositionIssueSource.Input, AdvisoryCode, slot);
        return new(new(Identity, cause), CompositionIssueSeverity.Warning,
            [new(cause, CompositionIssueSeverity.Warning,
                new CompositionIssueInputDetail(null, CompiledInputArtifactInspectionNextAction.ReviewUnknownVersion),
                [new("source-" + slot, slot)])], new CompositionIssueSlotTarget(slot));
    }

    private static CompositionIssueOccurrence ExpectedNaming(CompositionIssueSnapshotIdentity identity,
        CompositionIssueCauseRef cause, CompositionIssue issue, string token)
    {
        return new(new(identity, cause), issue.Severity,
            [new(new(CompositionIssueSource.OutputNaming, issue.Code, token, cause.Variant), issue.Severity,
                new CompositionIssueNamingDetail(issue), [])], new CompositionIssueOutputNameTokenTarget(token));
    }

    private static CompositionIssueSnapshot RangeNamingSnapshot()
    {
        CompositionIssue first = new("naming.same", "First range.", severity: CompositionIssueSeverity.Warning);
        CompositionIssue second = new("naming.same", "Second range.", severity: CompositionIssueSeverity.Warning);
        CompositionIssueLocation firstLocation = new("source", "tp", sourceRange: new ByteRange(0, 2));
        CompositionIssueLocation secondLocation = new("source", "tp", sourceRange: new ByteRange(2, 2));
        CompositionIssueCauseRef firstCause = new(CompositionIssueSource.Input, "input.same", "tp", Location: firstLocation);
        CompositionOutputNamePreview naming = new("test.bin", null, [first, second],
            [new(first, firstCause, "token", firstLocation),
                new(second, firstCause with { Location = secondLocation }, "token", secondLocation)]);
        return CompositionIssueSnapshotProjector.Project(Identity,
            new(Identity, new CapabilityActionAvailability([])), [], naming: new(Identity, naming));
    }

    private sealed class ConfirmationFixture : ICanonicalCapabilityCatalogSource,
        ICompositionArtifactIdentityPolicy, ICompositionOutputBundleDestinationValidator
    {
        private readonly CanonicalCapabilityCatalogCandidate _candidate;

        internal ConfirmationFixture(string workflow = ExperienceIds.GeneralMerge, DateTimeOffset[]? clockInstants = null)
        {
            ResolvedCapability seed = CreateCapability(workflow);
            CanonicalCapabilityDefinition definition = new(seed.Identity, seed.CapabilityFingerprint, seed.CompiledComposition,
                seed.Authoring, seed.Publication, seed.Evidence, seed.MetadataPlan.Definition);
            _candidate = new("confirmation-tests", "1.0.0", Hash, [definition]);
            Catalog = new(this);
            ResolvedCapability capability = Catalog.Resolve(seed.Identity.RouteId).Capability ??
                throw new InvalidOperationException("The synthetic capability must resolve.");
            CapabilityRouteIdentity route = capability.Identity;
            Session = new(workflow, capability.ResolutionToken, new AuthoringRevision(7), route.RouteId,
                capability.CapabilityFingerprint, true, route.IcId, route.IcCountVariant, route.MapVariant,
                [route.IcId], [route.IcCountVariant], [], null, null, [],
                capability.CompiledComposition.CompilationFingerprint, capability);
            Naming = new CompositionOutputNamingExperience(Catalog, new FakeClock(clockInstants ?? []), this, this,
                static (_, _) => (null, null),
                (_, _) => ValueTask.FromResult<(AbMergeFormatSelection?, IReadOnlyList<CompositionIssue>)>((null, FormatIssues)));
        }

        internal CanonicalCapabilityCatalog Catalog { get; }
        internal ActiveSessionSnapshot Session { get; }
        internal CompositionOutputNamingExperience Naming { get; }
        internal IReadOnlyList<CompositionIssue> FormatIssues { get; set; } = [];

        internal CompositionIssueSnapshot Project(CompositionOutputNamePreview naming)
        {
            CompositionIssueSnapshotIdentity identity = Scope(Session);
            return CompositionIssueSnapshotProjector.Project(identity,
                new(identity, new CapabilityActionAvailability([])), [], naming: new(identity, naming));
        }

        /// <summary>Publishes the same synthetic definition under the catalog's normal token lifecycle.</summary>
        public CapabilityCatalogLoadResult Load(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return CapabilityCatalogLoadResult.Success(_candidate);
        }

        /// <summary>Rejects unexpected source identity work in these source-free confirmations.</summary>
        public CompositionAcceptedArtifactIdentity Resolve(string artifactLocator)
        {
            throw new NotSupportedException("These confirmations have no physical source candidates.");
        }

        /// <summary>Rejects unexpected destination naming validation.</summary>
        public CompositionOutputBundleValidationIssue? ValidateName(string value)
        {
            throw new NotSupportedException("Confirmation preparation does not validate destinations.");
        }

        /// <summary>Rejects unexpected destination validation.</summary>
        public CompositionOutputBundleDestinationValidation Validate(CompositionOutputBundleIntent intent)
        {
            throw new NotSupportedException("Confirmation preparation does not validate destinations.");
        }
    }
}
