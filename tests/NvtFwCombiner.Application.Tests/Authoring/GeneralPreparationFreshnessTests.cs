using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.Authoring;

/// <summary>Verifies General preparation cannot overwrite a newer accepted session.</summary>
public sealed partial class GeneralPreparationFreshnessTests
{
    private const string IcId = "NT-HEADLESS";
    private const string MappingId = "mapping-1";
    private const string SourcePath = "source.bin";
    private static readonly byte[] SourceBytes = [0x11, 0x12, 0x13];

    /// <summary>A terminal request must not keep the prior snapshot alive after its slot is cleared.</summary>
    [Theory]
    [InlineData("accepted")]
    [InlineData("capture-failure")]
    [InlineData("late-failure")]
    [InlineData("entry-cancellation")]
    [InlineData("late-cancellation")]
    [InlineData("snapshot-mismatch")]
    [InlineData("progress-exception")]
    public async Task TerminatedPreparationReleasesStartingSnapshot(string termination)
    {
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        WeakReference<ActiveSessionSnapshot> previous = await PrepareSnapshotReferenceAsync(session);
        using CancellationTokenSource cancellation = new();
        GeneralAuthoringExperience experience = Experience(
            new Planner(mismatchMapping: termination == "late-failure"),
            new Inspector(failCapture: termination == "capture-failure"));
        InlineProgress progress = new(value =>
        {
            if (value.CompletedWork != 1)
            {
                return;
            }
            switch (termination)
            {
                case "late-cancellation":
                    cancellation.Cancel();
                    break;
                case "snapshot-mismatch":
                    Assert.True(session.SetSlotFile(MappingId, null, null).Succeeded);
                    break;
                case "progress-exception":
                    throw new InvalidOperationException("Synthetic progress failure.");
                default:
                    break;
            }
        });
        if (termination == "entry-cancellation")
        {
            cancellation.Cancel();
        }

        if (termination is "entry-cancellation" or "late-cancellation")
        {
            _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
                await experience.PrepareMergeSessionAsync(session, IcId, Draft(0x5), cancellation.Token, progress));
        }
        else if (termination == "progress-exception")
        {
            InvalidOperationException failure = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await experience.PrepareMergeSessionAsync(session, IcId, Draft(0x5), cancellation.Token, progress));
            Assert.Equal("Synthetic progress failure.", failure.Message);
        }
        else
        {
            GeneralAuthoringSessionPreparation result = await experience.PrepareMergeSessionAsync(
                session, IcId, Draft(0x5), cancellation.Token, progress);
            if (termination == "accepted")
            {
                AssertAccepted(result, session, 0x5);
            }
            else if (termination == "snapshot-mismatch")
            {
                AssertSuperseded(result);
            }
            else
            {
                Assert.False(result.Succeeded);
                Assert.Null(result.AcceptedSession);
                Assert.Null(result.Readiness);
                _ = Assert.Single(result.Issues);
            }
        }

        Assert.True(session.SetSlotFile(MappingId, null, null).Succeeded);
        AuthoringSlotState cleared = Assert.Single(session.CurrentSnapshot!.Slots);
        Assert.Equal(AuthoringSlotLifecycle.Empty, cleared.Lifecycle);
        Assert.Null(cleared.SelectedPath);
        Assert.Null(cleared.FileStamp);
        Assert.Null(cleared.AcceptedByteArray);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(previous.TryGetTarget(out _), "The terminated request retained its starting snapshot.");
        GC.KeepAlive(session);
    }

    /// <summary>Old request cleanup must preserve ownership of a newer request still awaiting capture.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OlderTerminationDoesNotReleaseNewerPreparation(bool cancelOld)
    {
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        GeneralAuthoringExperience experience = Experience(new Planner(), new Inspector());
        AssertAccepted(await experience.PrepareMergeSessionAsync(session, IcId, Draft(0x3), CancellationToken.None),
            session, 0x3);
        using CancellationTokenSource cancellation = new();
        ProgressGate oldGate = new(completedWork: 1, CancellationToken.None);
        ProgressGate newGate = new(completedWork: 1, CancellationToken.None);
        Task<GeneralAuthoringSessionPreparation> old = Task.Run(async () =>
            await experience.PrepareMergeSessionAsync(session, IcId, Draft(0x5), cancellation.Token, oldGate));
        try
        {
            await oldGate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
            Task<GeneralAuthoringSessionPreparation> newest = Task.Run(async () =>
                await experience.PrepareMergeSessionAsync(session, IcId, Draft(0x4), CancellationToken.None, newGate));
            await newGate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
            if (cancelOld)
            {
                cancellation.Cancel();
            }
            oldGate.Release.SetResult();
            if (cancelOld)
            {
                _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await old);
            }
            else
            {
                AssertSuperseded(await old);
            }
            newGate.Release.SetResult();
            AssertAccepted(await newest, session, 0x4);
        }
        finally
        {
            _ = oldGate.Release.TrySetResult();
            _ = newGate.Release.TrySetResult();
        }
    }

    private static async ValueTask<WeakReference<ActiveSessionSnapshot>> PrepareSnapshotReferenceAsync(
        AuthoringSessionState session)
    {
        GeneralAuthoringExperience experience = Experience(new Planner(), new Inspector());
        GeneralAuthoringSessionPreparation accepted = await experience.PrepareMergeSessionAsync(
            session, IcId, Draft(0x4), CancellationToken.None);
        AssertAccepted(accepted, session, 0x4);
        return new WeakReference<ActiveSessionSnapshot>(accepted.AcceptedSession!);
    }

    /// <summary>The bug's late progress window cannot publish 0x5 over accepted 0x4.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PreparationHeldAfterLastProgressCannotOverwriteNewerAcceptance(bool cancelOld)
    {
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        GeneralAuthoringExperience experience = Experience(new Planner(), new Inspector());
        using CancellationTokenSource cancellation = new();
        ProgressGate gate = new(completedWork: 1, cancellation.Token);
        Task<GeneralAuthoringSessionPreparation> old = Task.Run(async () =>
            await experience.PrepareMergeSessionAsync(session, IcId, Draft(0x5), cancellation.Token, gate));
        try
        {
            await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
            GeneralAuthoringSessionPreparation newest = await experience.PrepareMergeSessionAsync(
                session, IcId, Draft(0x4), CancellationToken.None);
            AssertAccepted(newest, session, 0x4);
            if (cancelOld)
            {
                cancellation.Cancel();
            }
            gate.Release.SetResult();
            if (cancelOld)
            {
                _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await old);
            }
            else
            {
                AssertSuperseded(await old);
            }
            Assert.Same(newest.AcceptedSession, session.CurrentSnapshot);
        }
        finally
        {
            _ = gate.Release.TrySetResult();
        }
    }

    /// <summary>Cancellation after the last check alone also leaves the accepted state intact.</summary>
    [Fact]
    public async Task LatestPreparationCancelledAfterLastProgressLeavesAcceptedSessionUnchanged()
    {
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        GeneralAuthoringExperience experience = Experience(new Planner(), new Inspector());
        GeneralAuthoringSessionPreparation accepted = await experience.PrepareMergeSessionAsync(
            session, IcId, Draft(0x4), CancellationToken.None);
        AssertAccepted(accepted, session, 0x4);
        using CancellationTokenSource cancellation = new();
        ProgressGate gate = new(completedWork: 1, cancellation.Token);
        Task<GeneralAuthoringSessionPreparation> pending = Task.Run(async () =>
            await experience.PrepareMergeSessionAsync(session, IcId, Draft(0x5), cancellation.Token, gate));
        try
        {
            await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
            Assert.Same(accepted.AcceptedSession, session.CurrentSnapshot);
            cancellation.Cancel();
            gate.Release.SetResult();
            _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await pending);
            Assert.Same(accepted.AcceptedSession, session.CurrentSnapshot);
        }
        finally
        {
            _ = gate.Release.TrySetResult();
        }
    }

    /// <summary>A direct accepted-state transition also invalidates the preparation's starting snapshot.</summary>
    [Fact]
    public async Task PreparationCannotOverwriteAcceptedDraftChangedDuringCapture()
    {
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        GeneralAuthoringExperience experience = Experience(new Planner(), new Inspector());
        AssertAccepted(await experience.PrepareMergeSessionAsync(session, IcId, Draft(0x3), CancellationToken.None),
            session, 0x3);
        ProgressGate gate = new(completedWork: 1, CancellationToken.None);
        Task<GeneralAuthoringSessionPreparation> pending = Task.Run(async () =>
            await experience.PrepareMergeSessionAsync(session, IcId, Draft(0x5), CancellationToken.None, gate));
        try
        {
            await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
            AuthoringSessionTransitionResult edited = session.SetDraft(Draft(0x4));
            Assert.True(edited.Succeeded);
            gate.Release.SetResult();
            AssertSuperseded(await pending);
            Assert.Same(edited.Snapshot, session.CurrentSnapshot);
        }
        finally
        {
            _ = gate.Release.TrySetResult();
        }
    }

    /// <summary>A queued request revokes the predecessor even before the successor can finish.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OnlyNewestRequestAdoptsRegardlessOfCompletionOrder(bool newestFinishesFirst)
    {
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        GeneralAuthoringExperience experience = Experience(new Planner(), new Inspector());
        GeneralAuthoringSessionPreparation accepted = await experience.PrepareMergeSessionAsync(
            session, IcId, Draft(0x3), CancellationToken.None);
        AssertAccepted(accepted, session, 0x3);
        ProgressGate oldGate = new(completedWork: 1, CancellationToken.None);
        ProgressGate newGate = new(completedWork: 1, CancellationToken.None);
        Task<GeneralAuthoringSessionPreparation> old = Task.Run(async () =>
            await experience.PrepareMergeSessionAsync(session, IcId, Draft(0x5), CancellationToken.None, oldGate));
        try
        {
            await oldGate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
            Task<GeneralAuthoringSessionPreparation> newest = Task.Run(async () =>
                await experience.PrepareMergeSessionAsync(session, IcId, Draft(0x4), CancellationToken.None, newGate));
            await newGate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
            Assert.Same(accepted.AcceptedSession, session.CurrentSnapshot);
            if (newestFinishesFirst)
            {
                newGate.Release.SetResult();
                GeneralAuthoringSessionPreparation result = await newest;
                AssertAccepted(result, session, 0x4);
                oldGate.Release.SetResult();
                AssertSuperseded(await old);
                Assert.Same(result.AcceptedSession, session.CurrentSnapshot);
            }
            else
            {
                oldGate.Release.SetResult();
                AssertSuperseded(await old);
                Assert.Same(accepted.AcceptedSession, session.CurrentSnapshot);
                newGate.Release.SetResult();
                AssertAccepted(await newest, session, 0x4);
            }
        }
        finally
        {
            _ = oldGate.Release.TrySetResult();
            _ = newGate.Release.TrySetResult();
        }
    }

    /// <summary>Supersession before the first read rejects work without reading or adopting it.</summary>
    [Fact]
    public async Task PreparationSupersededBeforeReadingDoesNotReadOrAdopt()
    {
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        Inspector inspector = new();
        GeneralAuthoringExperience experience = Experience(new Planner(), inspector);
        ProgressGate gate = new(completedWork: 0, CancellationToken.None);
        Task<GeneralAuthoringSessionPreparation> old = Task.Run(async () =>
            await experience.PrepareMergeSessionAsync(session, IcId, Draft(0x5), CancellationToken.None, gate));
        try
        {
            await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
            Assert.Equal(0, inspector.ReadCount);
            GeneralAuthoringSessionPreparation newest = await experience.PrepareMergeSessionAsync(
                session, IcId, Draft(0x4), CancellationToken.None);
            AssertAccepted(newest, session, 0x4);
            gate.Release.SetResult();
            AssertSuperseded(await old);
            Assert.Equal(1, inspector.ReadCount);
            Assert.Same(newest.AcceptedSession, session.CurrentSnapshot);
        }
        finally
        {
            _ = gate.Release.TrySetResult();
        }
    }

    /// <summary>Even after all pre-adoption checks pass, cancellation or supersession rejects the candidate.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PreparationRevokedDuringCandidateConstructionCannotAdopt(bool cancelOld)
    {
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        ResourceGate resources = new();
        GeneralAuthoringExperience oldExperience = Experience(new Planner(resources), new Inspector());
        GeneralAuthoringExperience newestExperience = Experience(new Planner(), new Inspector());
        using CancellationTokenSource cancellation = new();
        Task<GeneralAuthoringSessionPreparation> old = Task.Run(async () =>
            await oldExperience.PrepareMergeSessionAsync(session, IcId, Draft(0x5), cancellation.Token));
        try
        {
            await resources.Reached.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
            GeneralAuthoringSessionPreparation newest = await newestExperience.PrepareMergeSessionAsync(
                session, IcId, Draft(0x4), CancellationToken.None);
            AssertAccepted(newest, session, 0x4);
            if (cancelOld)
            {
                cancellation.Cancel();
            }
            resources.Release.SetResult();
            if (cancelOld)
            {
                _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await old);
            }
            else
            {
                AssertSuperseded(await old);
            }
            Assert.Same(newest.AcceptedSession, session.CurrentSnapshot);
        }
        finally
        {
            _ = resources.Release.TrySetResult();
        }
    }


}
