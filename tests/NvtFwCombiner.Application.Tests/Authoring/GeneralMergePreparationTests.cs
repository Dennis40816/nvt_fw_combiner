// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.Authoring;

/// <summary>General Merge read failures preserve all mapping issues and the accepted session.</summary>
public sealed partial class GeneralMergePreparationTests
{
    /// <summary>A size or fill rule finishes the check; a file that could not be read does not, even beside one.</summary>
    [Fact]
    public void OnlyAnUnfinishedCheckIsAnInspectionFailure()
    {
        CompositionIssue oversized = new(GeneralAuthoringIssueCodes.FileSizeExceeded, "Synthetic size refusal.");
        CompositionIssue fillOff = new(CompositionPlanningIssueCodes.MergeFillDisabled, "Synthetic fill refusal.");
        CompositionIssue unread = new(GeneralSelectedFileInspectionIssueCodes.InspectionFailed, "Synthetic read failure.");

        Assert.Null(new GeneralAuthoringSessionPreparation(null, [oversized]).InspectionFailure);
        Assert.Null(new GeneralAuthoringSessionPreparation(null, [fillOff]).InspectionFailure);
        Assert.Equal(unread.Code,
            new GeneralAuthoringSessionPreparation(null, [oversized, unread]).InspectionFailure?.Code);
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

    /// <summary>The planner's initializer reaches the caller whole, without another default fill.</summary>
    [Fact]
    public void DefaultOutputInitializerComesOnlyFromThePlanner()
    {
        GeneralAuthoringExperience experience = CreateExperience(new(static _ => throw new NotSupportedException()));

        Assert.Equal(new GeneralMergeOutputInitializer(0x200, 0x05), experience.GetDefaultOutputInitializer("NT-HEADLESS"));
        Assert.Equal("0x05", experience.GetDefaultOutputFillByte("NT-HEADLESS"));
    }

    private static GeneralAuthoringExperience CreateExperience(PreparationInspector inspector)
    {
        PreparationPlanner planner = new();
        return new GeneralAuthoringExperience(planner, inspector);
    }

    private static GeneralMergeDraftState Draft(string path)
    {
        return new GeneralMergeDraftState(new GeneralMergeOutputInitializer(8),
            new GeneralMappingDraftState([Row("mapping-1", path)]));
    }

    private static GeneralMappingDraftRow Row(string id, string path)
    {
        return new GeneralMappingDraftRow(id, path, new ByteRange(0, 4), new ByteRange(0, 4), 1, "Synthetic preparation mapping.");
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

    private sealed class PreparationPlanner : IGeneralAuthoringPlanner
    {
        private ResolvedCapability Capability { get; } = AuthoringInputSlotInspectionTestSupport.CreateCapability(
            ExperienceIds.GeneralMerge, sourceSpaceId: "mapping-1");

        public GeneralMergeAuthoringPlanResult PlanGeneralMerge(string icId, GeneralMergeDraftState draft,
            IReadOnlyDictionary<string, long> observedFileLengths, ResolvedCapability? retainedCapability)
        {
            return new GeneralMergeAuthoringPlanResult(new GeneralMergeAuthoringPlan(draft.Mappings, Capability,
                [.. observedFileLengths.Select(static pair => new GeneralInputResource(pair.Key, pair.Value))]), null, []);
        }

        public GeneralAuthoringAdmissionResult GetGeneralMergeAdmission(string icId, GeneralMergeDraftState draft)
        {
            throw new NotSupportedException();
        }

        public GeneralMergeOutputInitializer GetGeneralMergeDefaultOutputInitializer(string icId)
        {
            return new GeneralMergeOutputInitializer(0x200, 0x05);
        }
    }
}
