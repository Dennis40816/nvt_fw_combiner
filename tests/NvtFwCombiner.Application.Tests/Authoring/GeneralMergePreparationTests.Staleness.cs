// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.Authoring;

/// <summary>Preparation commits only complete results that still own the live session.</summary>
public sealed partial class GeneralMergePreparationTests
{
    /// <summary>A late older capture cannot replace any part of the newer accepted session.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LatePreparationPreservesNewerAcceptedSession(bool initiallyActive)
    {
        TaskCompletionSource<SelectedFileContentInspection> oldCapture = new(
            TaskCreationOptions.RunContinuationsAsynchronously);
        PreparationInspector inspector = new(path => path == "old.bin"
            ? new ValueTask<SelectedFileContentInspection>(oldCapture.Task)
            : ValueTask.FromResult(Capture()));
        GeneralAuthoringExperience experience = CreateExperience(inspector);
        AuthoringSessionState session = await CreateSessionAsync(experience, initiallyActive);

        Task<GeneralAuthoringSessionPreparation> older = experience.PrepareMergeSessionAsync(
            session, "NT-HEADLESS", Draft("old.bin"), TestContext.Current.CancellationToken).AsTask();
        Assert.False(older.IsCompleted);
        GeneralAuthoringSessionPreparation newer = await experience.PrepareMergeSessionAsync(
            session, "NT-HEADLESS", Draft("new.bin"), TestContext.Current.CancellationToken);
        Assert.True(newer.Succeeded, string.Join(" | ", newer.Issues));
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(session.CurrentSnapshot);
        AuthoringPublicationLease lease = session.CapturePublicationLease(AuthoringDerivedResultKind.Validation);

        oldCapture.SetResult(Capture());
        GeneralAuthoringSessionPreparation late = await older.WaitAsync(TestContext.Current.CancellationToken);

        AssertStale(late);
        Assert.Same(accepted, session.CurrentSnapshot);
        Assert.True(session.IsPublicationCurrent(lease));
        Assert.True(newer.Readiness!.Build.IsAvailable);
        Assert.Equal("new.bin", Assert.Single(accepted.Slots).SelectedPath);
        Assert.Equal(Capture().AcceptedBytes!.Value.ToArray(), Assert.Single(accepted.Slots).AcceptedBytes!.Value.ToArray());
        Assert.Contains(accepted.DerivedPublications, static publication => publication.Kind == AuthoringDerivedResultKind.Validation);
    }

    /// <summary>Input and host transitions reject a late capture without changing the transitioned state.</summary>
    [Theory]
    [InlineData("input", true)]
    [InlineData("context", true)]
    [InlineData("mode", true)]
    [InlineData("ic", true)]
    [InlineData("catalog", true)]
    [InlineData("mode", false)]
    [InlineData("ic", false)]
    [InlineData("catalog", false)]
    public async Task LatePreparationPreservesTransition(string transition, bool initiallyActive)
    {
        ArgumentNullException.ThrowIfNull(transition);
        TaskCompletionSource<SelectedFileContentInspection> oldCapture = new(
            TaskCreationOptions.RunContinuationsAsynchronously);
        PreparationInspector inspector = new(path => path == "old.bin"
            ? new ValueTask<SelectedFileContentInspection>(oldCapture.Task)
            : ValueTask.FromResult(Capture()));
        GeneralAuthoringExperience experience = CreateExperience(inspector);
        AuthoringSessionState session = await CreateSessionAsync(experience, initiallyActive);
        Task<GeneralAuthoringSessionPreparation> older = experience.PrepareMergeSessionAsync(
            session, "NT-HEADLESS", Draft("old.bin"), TestContext.Current.CancellationToken).AsTask();
        Assert.False(older.IsCompleted);

        ApplyTransition(session, transition);
        ActiveSessionSnapshot? transitioned = session.CurrentSnapshot;
        AuthoringRevision revision = session.CurrentAuthoringRevision;
        oldCapture.SetResult(Capture());
        GeneralAuthoringSessionPreparation late = await older.WaitAsync(TestContext.Current.CancellationToken);

        AssertStale(late);
        Assert.Same(transitioned, session.CurrentSnapshot);
        Assert.Equal(revision, session.CurrentAuthoringRevision);
    }

    /// <summary>Preparation after revocation retains the input revision that prevents old leases from reviving.</summary>
    [Fact]
    public async Task PreparationAfterInvalidationKeepsExistingRevisionOwner()
    {
        PreparationInspector inspector = new(_ => ValueTask.FromResult(Capture()));
        GeneralAuthoringExperience experience = CreateExperience(inspector);
        AuthoringSessionState session = await CreateSessionAsync(experience, true);
        AuthoringPublicationLease revoked = session.CapturePublicationLease(AuthoringDerivedResultKind.Validation);
        session.InvalidateCanonicalPublication();
        session.InvalidateCanonicalPublication();
        AuthoringRevision emptyRevision = session.CurrentAuthoringRevision;

        GeneralAuthoringSessionPreparation prepared = await experience.PrepareMergeSessionAsync(
            session, "NT-HEADLESS", Draft("new.bin"), TestContext.Current.CancellationToken);

        Assert.True(prepared.Succeeded, string.Join(" | ", prepared.Issues));
        Assert.True(session.CurrentAuthoringRevision.Value > emptyRevision.Value);
        Assert.False(session.IsPublicationCurrent(revoked));
        Assert.Same(prepared.AcceptedSession, session.CurrentSnapshot);
        Assert.Equal(session.CurrentAuthoringRevision, prepared.Readiness!.PublicationIdentity.AuthoringRevision);
    }

    /// <summary>Invalidating derived results revokes a pending preparation even when no session is active.</summary>
    [Fact]
    public void DerivedInvalidationRevokesPreparationWithoutActiveSession()
    {
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        GeneralMergePreparationClaim claim = session.BeginGeneralMergePreparation();
        Assert.Null(session.CurrentSnapshot);
        AuthoringCapabilityCatalogSnapshot catalog = AuthoringCapabilityCatalogSnapshot.FromResolvedCapability(
            AuthoringInputSlotInspectionTestSupport.CreateCapability(ExperienceIds.GeneralMerge));

        session.InvalidateDerivedPublications();
        AuthoringSessionTransitionResult accepted = session.TryAcceptGeneralMerge(
            claim, catalog, Draft("new.bin"),
            new Dictionary<string, GeneralSelectedFileInspection>(StringComparer.Ordinal));

        Assert.Equal(AuthoringSessionIssueCodes.StalePublication, Assert.IsType<AuthoringSessionIssue>(accepted.Issue).Code);
        Assert.Null(session.CurrentSnapshot);
    }

    private static async Task<AuthoringSessionState> CreateSessionAsync(
        GeneralAuthoringExperience experience, bool initiallyActive)
    {
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        if (initiallyActive)
        {
            GeneralAuthoringSessionPreparation initial = await experience.PrepareMergeSessionAsync(
                session, "NT-HEADLESS", Draft("initial.bin"), TestContext.Current.CancellationToken);
            Assert.True(initial.Succeeded, string.Join(" | ", initial.Issues));
        }

        return session;
    }

    private static void ApplyTransition(AuthoringSessionState session, string transition)
    {
        switch (transition)
        {
            case "input":
                Assert.True(session.SetSlotFile("mapping-1", "changed.bin", Capture().FileStamp).Succeeded);
                break;
            case "context":
                Assert.True(session.SetDraft(Draft("changed.bin")).Succeeded);
                break;
            case "catalog":
                ResolvedCapability capability = AuthoringInputSlotInspectionTestSupport.CreateCapability(
                    ExperienceIds.GeneralMerge, publicationToken: "reloaded-catalog", sourceSpaceId: "mapping-1");
                Assert.True(session.Activate(AuthoringCapabilityCatalogSnapshot.FromResolvedCapability(
                    capability, new Dictionary<string, long>(StringComparer.Ordinal) { ["mapping-1"] = 4 })).Succeeded);
                break;
            case "ic":
            case "mode":
                // Both host transitions revoke the retained publication before rebinding selections.
                session.InvalidateCanonicalPublication();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(transition));
        }
    }

    private static void AssertStale(GeneralAuthoringSessionPreparation preparation)
    {
        Assert.False(preparation.Succeeded);
        Assert.Null(preparation.AcceptedSession);
        Assert.Null(preparation.Readiness);
        Assert.Equal(AuthoringSessionIssueCodes.StalePublication, Assert.Single(preparation.Issues).Code);
    }
}
