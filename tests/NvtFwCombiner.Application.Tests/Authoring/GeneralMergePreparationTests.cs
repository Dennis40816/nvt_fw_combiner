// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests.Authoring;

/// <summary>General Merge preparation publishes only current, complete captures.</summary>
public sealed class GeneralMergePreparationTests
{
    /// <summary>A late older capture cannot replace the newer accepted session.</summary>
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
        ActiveSessionSnapshot accepted = session.CurrentSnapshot!;

        oldCapture.SetResult(Capture());
        GeneralAuthoringSessionPreparation late = await older.WaitAsync(TestContext.Current.CancellationToken);

        Assert.False(late.Succeeded);
        Assert.Null(late.AcceptedSession);
        Assert.Equal(AuthoringSessionIssueCodes.StalePublication, Assert.Single(late.Issues).Code);
        Assert.Same(accepted, session.CurrentSnapshot);
        Assert.Equal("new.bin", Assert.Single(session.CurrentSnapshot!.Slots).SelectedPath);
    }

    /// <summary>Every unreadable mapping is reported without adopting a readable peer.</summary>
    [Fact]
    public async Task MappingReadFailuresRetainEveryOperationAndPreviousSession()
    {
        PreparationInspector inspector = new(path => path switch
        {
            "missing.bin" => throw new IOException("Synthetic unreadable mapping."),
            "denied.bin" => throw new UnauthorizedAccessException("Synthetic denied mapping."),
            _ => ValueTask.FromResult(Capture()),
        });
        GeneralAuthoringExperience experience = CreateExperience(inspector);
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        GeneralAuthoringSessionPreparation initial = await experience.PrepareMergeSessionAsync(
            session, "NT-HEADLESS", Draft("initial.bin"), TestContext.Current.CancellationToken);
        Assert.True(initial.Succeeded, string.Join(" | ", initial.Issues));
        ActiveSessionSnapshot accepted = session.CurrentSnapshot!;
        GeneralMergeDraftState draft = new(new GeneralMergeOutputInitializer(8), new GeneralMappingDraftState(
        [
            Row("missing-map", "missing.bin"),
            Row("readable-map", "readable.bin"),
            Row("denied-map", "denied.bin"),
        ]));

        GeneralAuthoringSessionPreparation failed = await experience.PrepareMergeSessionAsync(
            session, "NT-HEADLESS", draft, TestContext.Current.CancellationToken);

        Assert.False(failed.Succeeded);
        Assert.Null(failed.AcceptedSession);
        Assert.Equal(
            ["missing-map", "denied-map"],
            failed.Issues.Select(static issue => issue.OperationId));
        Assert.All(failed.Issues, static issue =>
            Assert.Equal(GeneralSelectedFileInspectionIssueCodes.InspectionFailed, issue.Code));
        Assert.Contains("IOException", failed.Issues[0].Message, StringComparison.Ordinal);
        Assert.Contains("UnauthorizedAccessException", failed.Issues[1].Message, StringComparison.Ordinal);
        Assert.Equal(["initial.bin", "missing.bin", "readable.bin", "denied.bin"], inspector.Paths);
        Assert.Same(accepted, session.CurrentSnapshot);
    }

    private static GeneralAuthoringExperience CreateExperience(PreparationInspector inspector)
    {
        PreparationPlanner planner = new();
        return new GeneralAuthoringExperience(planner, inspector, planner, new FakeClock([]));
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

    private static GeneralMergeDraftState Draft(string path)
    {
        return new GeneralMergeDraftState(new GeneralMergeOutputInitializer(8),
            new GeneralMappingDraftState([Row("mapping-1", path)]));
    }

    private static GeneralMappingDraftRow Row(string id, string path)
    {
        return new GeneralMappingDraftRow(id, ExplicitMappingOperationKind.CopyRange,
            GeneralMappingSource.File(path), new ByteRange(0, 4), CompositionAddressSpaceIds.OutputImage,
            new ByteRange(0, 4), OverlapPolicy.Reject, 1, "Synthetic preparation mapping.");
    }

    private static SelectedFileContentInspection Capture()
    {
        return new SelectedFileContentInspection(FileStamp.FromBytes([1, 2, 3, 4]),
            acceptedBytes: new ReadOnlyMemory<byte>([1, 2, 3, 4]));
    }

    private sealed class PreparationInspector(Func<string, ValueTask<SelectedFileContentInspection>> inspect)
        : ISelectedFileContentInspector
    {
        internal List<string> Paths { get; } = [];

        public ValueTask<SelectedFileContentInspection> InspectAsync(string selectedPath, long maximumBytes,
            CancellationToken cancellationToken,
            SelectedFileContentInspectionMode mode = SelectedFileContentInspectionMode.CaptureBytes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Assert.Equal(SelectedFileContentInspectionMode.CaptureBytes, mode);
            Paths.Add(selectedPath);
            return inspect(selectedPath);
        }
    }

    private sealed class PreparationPlanner : IGeneralAuthoringPlanner, IRuntimeDependencyReadinessLeaseProvider
    {
        private ResolvedCapability Capability { get; } = AuthoringInputSlotInspectionTestSupport.CreateCapability(
            ExperienceIds.GeneralMerge, sourceSpaceId: "mapping-1");

        public GeneralMergeAuthoringPlanResult PlanGeneralMerge(string icId, GeneralMergeDraftState draft,
            IReadOnlyDictionary<string, long> observedFileLengths, ResolvedCapability? retainedCapability)
        {
            return new GeneralMergeAuthoringPlanResult(new GeneralMergeAuthoringPlan(draft.Mappings, Capability,
                [.. observedFileLengths.Select(static pair => new GeneralInputResource(pair.Key, pair.Value))]), null, []);
        }

        public RuntimeDependencyReadinessLease AcquireCurrent()
        {
            throw new InvalidOperationException("General Merge preparation requires no runtime lease.");
        }

        public bool CanPlanGeneralReplace(string icId)
        {
            throw new NotSupportedException();
        }

        public GeneralAuthoringAdmissionResult GetGeneralMergeAdmission(string icId, GeneralMergeDraftState draft)
        {
            throw new NotSupportedException();
        }

        public GeneralAuthoringAdmissionResult? GetGeneralReplaceAdmission(string icId, long referenceCapacity,
            GeneralMappingDraftState mappingDraft)
        {
            throw new NotSupportedException();
        }

        public GeneralMergeOutputInitializer GetGeneralMergeDefaultOutputInitializer(string icId)
        {
            throw new NotSupportedException();
        }

        public GeneralReplaceAuthoringPlanResult PlanGeneralReplace(string icId, string number,
            GeneralMappingDraftState draft, ReadOnlyMemory<byte> referenceBytes,
            IReadOnlyDictionary<string, long> observedFileLengths, ResolvedCapability? retainedCapability)
        {
            throw new NotSupportedException();
        }
    }
}
