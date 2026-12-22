// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.Authoring;

/// <summary>General Merge acceptance requires a captured selected-file identity.</summary>
public sealed partial class GeneralMergePreparationTests
{
    /// <summary>GM4-30: an unstamped row cannot pass admission until preparation accepts its bytes.</summary>
    [Fact]
    public async Task GeneralMergeMissingAcceptedStampBlocksAdmissionUntilCapture()
    {
        GeneralMergeDraftState pending = Draft("selected.bin");
        Assert.Null(Assert.Single(pending.Mappings.Rows).Source.AcceptedFileStamp);
        GeneralTrustedParentResourcePolicy parent = GeneralAuthoringAdmissionUseCase.CreateTrustedParentPolicy(
            "synthetic-parent", pending.Mappings);
        GeneralAuthoringAdmissionResult blocked = GeneralAuthoringAdmissionUseCase.Resolve(
            pending.Mappings, pending.OutputInitializer.Capacity, parent);
        Assert.False(blocked.IsAdmitted);
        Assert.Empty(blocked.InputResources);
        GeneralAuthoringAdmissionIssue issue = Assert.Single(blocked.Issues);
        Assert.Equal(GeneralAuthoringIssueCodes.InputResourceMissing, issue.Code);
        Assert.Equal("mapping-1", issue.SlotId);
        Assert.Equal(["mapping-1"], issue.MappingIds);
        _ = Assert.Throws<InvalidOperationException>(blocked.RequireAdmittedDraft);
        SelectedFileContentInspection capture = Capture();
        PreparationInspector inspector = new(_ => ValueTask.FromResult(capture));
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);

        GeneralAuthoringSessionPreparation prepared = await CreateExperience(inspector).PrepareMergeSessionAsync(
            session, "NT-HEADLESS", pending, TestContext.Current.CancellationToken);

        Assert.True(prepared.Succeeded, string.Join(" | ", prepared.Issues));
        GeneralMergeDraftState accepted = Assert.IsType<GeneralMergeDraftState>(prepared.AcceptedSession!.DraftState);
        Assert.Equal(capture.FileStamp, Assert.Single(accepted.Mappings.Rows).Source.AcceptedFileStamp);
        AuthoringSlotState slot = Assert.Single(prepared.AcceptedSession.Slots);
        Assert.Equal(capture.FileStamp, slot.FileStamp);
        Assert.Equal(capture.AcceptedBytes!.Value.ToArray(), slot.AcceptedBytes!.Value.ToArray());
        Assert.Equal(["selected.bin"], inspector.Paths);
        GeneralAuthoringAdmissionResult admitted = GeneralAuthoringAdmissionUseCase.Resolve(
            accepted.Mappings, accepted.OutputInitializer.Capacity, parent);
        Assert.True(admitted.IsAdmitted);
        Assert.Empty(admitted.Issues);
        Assert.Equal(new GeneralInputResource("mapping-1", 4), Assert.Single(admitted.InputResources));
    }
}
