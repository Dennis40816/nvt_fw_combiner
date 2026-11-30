using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.Authoring;

/// <summary>Verifies General preparation cannot overwrite a newer accepted session.</summary>
public sealed partial class GeneralPreparationFreshnessTests
{
    /// <summary>Invalidation revokes a candidate even when the accepted snapshot stays null.</summary>
    [Fact]
    public async Task PreparationStartedInactiveCannotAdoptAfterCanonicalInvalidation()
    {
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        ResourceGate resources = new();
        GeneralAuthoringExperience experience = Experience(new Planner(resources), new Inspector());
        Task<GeneralAuthoringSessionPreparation> pending = Task.Run(async () =>
            await experience.PrepareMergeSessionAsync(session, IcId, Draft(0x5), CancellationToken.None));
        try
        {
            await resources.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
            Assert.Null(session.CurrentSnapshot);
            session.InvalidateCanonicalPublication();
            Assert.Null(session.CurrentSnapshot);
            resources.Release.SetResult();
            AssertSuperseded(await pending);
            Assert.Null(session.CurrentSnapshot);
        }
        finally
        {
            _ = resources.Release.TrySetResult();
        }
    }

    /// <summary>A cancelled request does not prevent the next request from adopting.</summary>
    [Fact]
    public async Task NextPreparationAdoptsAfterCancelledPreparation()
    {
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        GeneralAuthoringExperience experience = Experience(new Planner(), new Inspector());
        GeneralAuthoringSessionPreparation accepted = await experience.PrepareMergeSessionAsync(
            session, IcId, Draft(0x3), CancellationToken.None);
        AssertAccepted(accepted, session, 0x3);
        using CancellationTokenSource cancellation = new();
        ProgressGate gate = new(completedWork: 1, CancellationToken.None);
        Task<GeneralAuthoringSessionPreparation> pending = Task.Run(async () =>
            await experience.PrepareMergeSessionAsync(session, IcId, Draft(0x5), cancellation.Token, gate));
        try
        {
            await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
            cancellation.Cancel();
            gate.Release.SetResult();
            _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await pending);
            Assert.Same(accepted.AcceptedSession, session.CurrentSnapshot);
            GeneralAuthoringSessionPreparation next = await experience.PrepareMergeSessionAsync(
                session, IcId, Draft(0x4), CancellationToken.None);
            AssertAccepted(next, session, 0x4);
        }
        finally
        {
            _ = gate.Release.TrySetResult();
        }
    }

    /// <summary>A failed capture preserves accepted state and permits the next request to adopt.</summary>
    [Fact]
    public async Task NextPreparationAdoptsAfterCaptureFailure()
    {
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        GeneralAuthoringExperience experience = Experience(new Planner(), new Inspector());
        GeneralAuthoringSessionPreparation accepted = await experience.PrepareMergeSessionAsync(
            session, IcId, Draft(0x3), CancellationToken.None);
        AssertAccepted(accepted, session, 0x3);
        GeneralAuthoringExperience failingExperience = Experience(new Planner(), new Inspector(failCapture: true));
        GeneralAuthoringSessionPreparation failed = await failingExperience.PrepareMergeSessionAsync(
            session, IcId, Draft(0x5), CancellationToken.None);
        Assert.False(failed.Succeeded);
        Assert.Null(failed.AcceptedSession);
        Assert.Null(failed.Readiness);
        Assert.Equal(GeneralSelectedFileInspectionIssueCodes.InspectionFailed, Assert.Single(failed.Issues).Code);
        Assert.Same(accepted.AcceptedSession, session.CurrentSnapshot);
        GeneralAuthoringSessionPreparation next = await experience.PrepareMergeSessionAsync(
            session, IcId, Draft(0x4), CancellationToken.None);
        AssertAccepted(next, session, 0x4);
    }

    /// <summary>A failure after candidate transitions preserves the entire accepted snapshot and permits retry.</summary>
    [Fact]
    public async Task LateMappingCompilationFailureLeavesAcceptedSessionUnchangedAndAllowsRetry()
    {
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        GeneralAuthoringExperience experience = Experience(new Planner(), new Inspector());
        GeneralAuthoringSessionPreparation accepted = await experience.PrepareMergeSessionAsync(
            session, IcId, Draft(0x3), CancellationToken.None);
        AssertAccepted(accepted, session, 0x3);
        GeneralAuthoringExperience failing = Experience(new Planner(mismatchMapping: true), new Inspector());

        GeneralAuthoringSessionPreparation result = await failing.PrepareMergeSessionAsync(
            session, IcId, Draft(0x5), CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Null(result.AcceptedSession);
        Assert.Null(result.Readiness);
        Assert.Equal("The selected General Merge mapping compilation became stale.", Assert.Single(result.Issues).Message);
        Assert.Same(accepted.AcceptedSession, session.CurrentSnapshot);
        AssertAccepted(await experience.PrepareMergeSessionAsync(session, IcId, Draft(0x4), CancellationToken.None),
            session, 0x4);
    }

    /// <summary>One adoption consumes the lease; candidate publications cannot address the accepted session.</summary>
    [Fact]
    public async Task CandidatePublicationIsIsolatedAndAdoptionConsumesRequestLease()
    {
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        GeneralAuthoringExperience experience = Experience(new Planner(), new Inspector());
        GeneralAuthoringSessionPreparation accepted = await experience.PrepareMergeSessionAsync(
            session, IcId, Draft(0x4), CancellationToken.None);
        AssertAccepted(accepted, session, 0x4);
        (AuthoringSessionState.GeneralPreparationLease lease, AuthoringSessionState candidate) = session.BeginGeneralPreparation();
        AuthoringPublicationLease publication = candidate.CapturePublicationLease(
            AuthoringDerivedResultKind.Validation, candidate.CurrentSnapshot!.CompilationFingerprint);
        AuthoringDerivedPublication value = new(AuthoringDerivedResultKind.Validation,
            "candidate-validation", candidate.CurrentSnapshot.CompilationFingerprint);

        AuthoringPublicationResult refused = session.TryPublish(publication, value);
        Assert.False(refused.Succeeded);
        Assert.Equal(AuthoringSessionIssueCodes.StalePublication, refused.Issue!.Code);
        Assert.Same(accepted.AcceptedSession, session.CurrentSnapshot);
        Assert.True(candidate.TryPublish(publication, value).Succeeded);
        AuthoringSessionTransitionResult adopted = session.TryAdoptGeneralPreparation(lease, candidate, CancellationToken.None);
        Assert.True(adopted.Succeeded);
        Assert.Same(candidate.CurrentSnapshot, session.CurrentSnapshot);
        AuthoringSessionTransitionResult repeated = session.TryAdoptGeneralPreparation(lease, candidate, CancellationToken.None);
        Assert.False(repeated.Succeeded);
        Assert.Equal(AuthoringSessionIssueCodes.StaleInspection, repeated.Issue!.Code);
        Assert.Same(adopted.Snapshot, session.CurrentSnapshot);
    }

    /// <summary>With three requests entering A-B-C, only C adopts in either completion order.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OnlyThirdPreparationAdoptsInForwardOrReverseCompletionOrder(bool newestFinishesFirst)
    {
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        GeneralAuthoringExperience experience = Experience(new Planner(), new Inspector());
        ProgressGate[] gates =
        [
            new(completedWork: 1, CancellationToken.None),
            new(completedWork: 1, CancellationToken.None),
            new(completedWork: 1, CancellationToken.None),
        ];
        List<Task<GeneralAuthoringSessionPreparation>> preparations = [];
        try
        {
            for (int index = 0; index < gates.Length; index++)
            {
                ProgressGate gate = gates[index];
                long target = 0x3 + index;
                preparations.Add(Task.Run(async () =>
                    await experience.PrepareMergeSessionAsync(session, IcId, Draft(target), CancellationToken.None, gate)));
                await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
                Assert.Null(session.CurrentSnapshot);
            }

            int[] completionOrder = newestFinishesFirst ? [2, 1, 0] : [0, 1, 2];
            ActiveSessionSnapshot? accepted = null;
            foreach (int index in completionOrder)
            {
                gates[index].Release.SetResult();
                GeneralAuthoringSessionPreparation result = await preparations[index];
                if (index == 2)
                {
                    AssertAccepted(result, session, 0x5);
                    accepted = result.AcceptedSession;
                }
                else
                {
                    AssertSuperseded(result);
                }
                Assert.Same(accepted, session.CurrentSnapshot);
            }
        }
        finally
        {
            foreach (ProgressGate gate in gates)
            {
                _ = gate.Release.TrySetResult();
            }
        }
    }

    /// <summary>A null lease cannot match the cleared ownership field after adoption.</summary>
    [Fact]
    public async Task NullPreparationLeaseIsRejectedAfterAdoption()
    {
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        GeneralAuthoringExperience experience = Experience(new Planner(), new Inspector());
        GeneralAuthoringSessionPreparation accepted = await experience.PrepareMergeSessionAsync(
            session, IcId, Draft(0x4), CancellationToken.None);
        AssertAccepted(accepted, session, 0x4);
        _ = Assert.Throws<ArgumentNullException>("lease", () =>
            session.CheckGeneralPreparation(null!, CancellationToken.None));
        _ = Assert.Throws<ArgumentNullException>("lease", () =>
            session.TryAdoptGeneralPreparation(null!, session, CancellationToken.None));
        Assert.Same(accepted.AcceptedSession, session.CurrentSnapshot);
    }

    /// <summary>Entry cancellation is enforced even without any selected file rows.</summary>
    [Fact]
    public async Task AlreadyCancelledPreparationWithoutFileRowsThrows()
    {
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        Planner planner = new();
        Inspector inspector = new();
        GeneralAuthoringExperience experience = Experience(planner, inspector);
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();
        GeneralMergeDraftState draft = new(new GeneralMergeOutputInitializer(16, 0xA5), new GeneralMappingDraftState([]));
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await experience.PrepareMergeSessionAsync(session, IcId, draft, cancellation.Token));
        Assert.Null(session.CurrentSnapshot);
        Assert.Null(planner.LastPlan);
        Assert.Equal(0, inspector.ReadCount);
    }

    /// <summary>Cancellation or supersession takes precedence over a completed failed capture.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RevokedPreparationDoesNotReportCaptureFailure(bool cancelOld)
    {
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        GeneralAuthoringExperience failingExperience = Experience(new Planner(), new Inspector(failCapture: true));
        using CancellationTokenSource cancellation = new();
        ProgressGate gate = new(completedWork: 1, CancellationToken.None);
        Task<GeneralAuthoringSessionPreparation> pending = Task.Run(async () =>
            await failingExperience.PrepareMergeSessionAsync(session, IcId, Draft(0x5), cancellation.Token, gate));
        try
        {
            await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
            ActiveSessionSnapshot? accepted = null;
            if (cancelOld)
            {
                cancellation.Cancel();
            }
            else
            {
                GeneralAuthoringExperience experience = Experience(new Planner(), new Inspector());
                GeneralAuthoringSessionPreparation newest = await experience.PrepareMergeSessionAsync(
                    session, IcId, Draft(0x4), CancellationToken.None);
                AssertAccepted(newest, session, 0x4);
                accepted = newest.AcceptedSession;
            }
            gate.Release.SetResult();
            if (cancelOld)
            {
                _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await pending);
            }
            else
            {
                AssertSuperseded(await pending);
            }
            Assert.Same(accepted, session.CurrentSnapshot);
        }
        finally
        {
            _ = gate.Release.TrySetResult();
        }
    }

    /// <summary>Newest preparation preserves the original transitions, revisions and readiness.</summary>
    [Fact]
    public async Task NewestPreparationPreservesAcceptedDraftAndReadiness()
    {
        Planner planner = new();
        GeneralAuthoringExperience experience = Experience(planner, new Inspector());
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        AuthoringSessionState expected = new(ExperienceIds.GeneralMerge);
        long[] targets = [0x4, 0x4, 0x5];
        foreach (long target in targets)
        {
            GeneralMergeDraftState draft = Draft(target);
            GeneralAuthoringSessionPreparation result = await experience.PrepareMergeSessionAsync(
                session, IcId, draft, CancellationToken.None);
            AssertAccepted(result, session, target);
            GeneralMergeAuthoringPlan plan = planner.LastPlan!;
            Assert.True(expected.Activate(AuthoringCapabilityCatalogSnapshot.FromResolvedCapability(
                plan.Capability, new Dictionary<string, long> { [MappingId] = SourceBytes.Length })).Succeeded);
            Assert.True(expected.SetDraft(draft).Succeeded);
            AuthoringSlotInspectionStartResult started = expected.BeginSlotFileInspection(MappingId, SourcePath);
            Assert.True(expected.TryAcceptSlotFileInspection(started.Lease!, new GeneralSelectedFileInspection(
                MappingId, started.Snapshot!.AuthoringRevision, SourcePath, FileStamp.FromBytes(SourceBytes),
                acceptedBytes: SourceBytes)).Succeeded);
            ActiveSessionSnapshot current = expected.CurrentSnapshot!;
            AuthoringPublicationLease publication = expected.CapturePublicationLease(
                AuthoringDerivedResultKind.Validation, current.CompilationFingerprint);
            Assert.True(expected.TryPublish(publication, new AuthoringDerivedPublication(
                AuthoringDerivedResultKind.Validation, $"general-merge-readiness:{current.AuthoringRevision.Value}",
                current.CompilationFingerprint)).Succeeded);
            AssertSnapshotsEqual(expected.CurrentSnapshot!, result.AcceptedSession!);
            CapabilityAdmissionSnapshot admission = CapabilityAdmissionSnapshot.FromResolvedCapability(
                plan.Capability, current.AuthoringRevision);
            RuntimeDependencyReadinessSnapshot runtime = new(admission.RouteId, admission.CapabilityFingerprint,
                admission.CompilationFingerprint, admission.ResolutionToken, admission.AuthoringRevision,
                1, DateTimeOffset.UnixEpoch, []);
            CapabilityActionReadinessSnapshot readiness = CapabilityActionReadinessResolver.Resolve(admission,
                [new CapabilityChildReadiness(MappingId, ResolvedChildReadiness.Ready)], runtime, 1);
            Assert.Equivalent(readiness, result.Readiness, strict: true);
            Assert.Same(plan.Capability.GeneralExecutionPlan!.Admission, result.Admission);
            Assert.Null(result.DiagnosticPreviewReport);
        }
    }

    private static void AssertSnapshotsEqual(ActiveSessionSnapshot expected, ActiveSessionSnapshot actual)
    {
        Assert.Equal(expected.WorkflowId, actual.WorkflowId);
        Assert.Equal(expected.ResolutionToken, actual.ResolutionToken);
        Assert.Equal(expected.AuthoringRevision, actual.AuthoringRevision);
        Assert.Equal(expected.SelectedRouteId, actual.SelectedRouteId);
        Assert.Equal(expected.CapabilityFingerprint, actual.CapabilityFingerprint);
        Assert.Equal(expected.CompilationFingerprint, actual.CompilationFingerprint);
        Assert.Same(expected.ExactCapability, actual.ExactCapability);
        Assert.Equal(expected.ExecutionAdmitted, actual.ExecutionAdmitted);
        Assert.Equal(expected.SelectedIc, actual.SelectedIc);
        Assert.Equal(expected.SelectedIcCount, actual.SelectedIcCount);
        Assert.Equal(expected.SelectedMapVariant, actual.SelectedMapVariant);
        Assert.Equal(expected.IcChoices, actual.IcChoices);
        Assert.Equal(expected.IcCountChoices, actual.IcCountChoices);
        Assert.True(expected.DraftState!.HasSameValue(actual.DraftState!));
        Assert.Equal(expected.DraftCapabilityFingerprint, actual.DraftCapabilityFingerprint);
        Assert.Equal(expected.DerivedPublications, actual.DerivedPublications);
        Assert.Equal(expected.InputSlotStatuses, actual.InputSlotStatuses);
        Assert.Equal(expected.InputSelectionReadiness, actual.InputSelectionReadiness);
        Assert.Equal(expected.MetadataInspection, actual.MetadataInspection);
        Assert.Equal(expected.HasCurrentInputInspection, actual.HasCurrentInputInspection);
        AuthoringSlotState left = Assert.Single(expected.Slots);
        AuthoringSlotState right = Assert.Single(actual.Slots);
        Assert.Equal(left.DefinitionId, right.DefinitionId);
        Assert.Equal(left.SelectedPath, right.SelectedPath);
        Assert.Equal(left.FileStamp, right.FileStamp);
        Assert.Equal(left.Lifecycle, right.Lifecycle);
        Assert.Equal(left.BlockingIssue, right.BlockingIssue);
        Assert.Equal(left.AcceptedBytes!.Value.ToArray(), right.AcceptedBytes!.Value.ToArray());
    }

    private static void AssertAccepted(GeneralAuthoringSessionPreparation result, AuthoringSessionState session, long target)
    {
        Assert.True(result.Succeeded, string.Join("; ", result.Issues.Select(static issue => issue.Message)));
        Assert.Same(result.AcceptedSession, session.CurrentSnapshot);
        GeneralMappingDraftRow row = Assert.Single(Assert.IsType<GeneralMergeDraftState>(result.AcceptedSession!.DraftState).Mappings.Rows);
        Assert.Equal(target, row.TargetRange.Start);
        Assert.Equal(target, Assert.Single(result.AcceptedSession.ExactCapability!.CompiledComposition.Plan.OrderedOperations).TargetRange.Start);
        Assert.Equal(FileStamp.FromBytes(SourceBytes), row.Source.AcceptedFileStamp);
        Assert.Equal(SourceBytes, Assert.Single(result.AcceptedSession.Slots).AcceptedBytes!.Value.ToArray());
        Assert.True(result.Readiness!.Build.IsAvailable);
        Assert.True(result.Readiness.Preview.IsAvailable);
        Assert.Equal(result.AcceptedSession.AuthoringRevision, result.Readiness.AuthoringRevision);
    }

    private static void AssertSuperseded(GeneralAuthoringSessionPreparation result)
    {
        Assert.False(result.Succeeded);
        Assert.Null(result.AcceptedSession);
        Assert.Null(result.Readiness);
        Assert.Equal(AuthoringSessionIssueCodes.StaleInspection, Assert.Single(result.Issues).Code);
    }


}
