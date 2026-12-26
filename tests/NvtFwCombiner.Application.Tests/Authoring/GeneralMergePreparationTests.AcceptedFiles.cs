// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.Authoring;

/// <summary>General Merge edits retain selected content until selection or context changes.</summary>
public sealed partial class GeneralMergePreparationTests
{
    /// <summary>Range and initializer edits never read or replace the accepted selected file.</summary>
    [Theory]
    [InlineData(1, 0, 3, 8, 255)]
    [InlineData(0, 4, 4, 8, 255)]
    [InlineData(0, 0, 2, 8, 255)]
    [InlineData(0, 0, 4, 16, 255)]
    [InlineData(0, 0, 4, 8, 165)]
    public async Task AuthoringEditsPreserveAcceptedCapture(
        long sourceStart, long targetStart, long length, long capacity, byte fill)
    {
        SelectedFileContentInspection capture = Capture();
        PreparationInspector inspector = new(_ => ValueTask.FromResult(capture));
        GeneralAuthoringExperience experience = CreateExperience(inspector);
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        GeneralAuthoringSessionPreparation initial = await experience.PrepareMergeSessionAsync(
            session, "NT-HEADLESS", Draft("selected.bin"), TestContext.Current.CancellationToken);
        Assert.True(initial.Succeeded, string.Join(" | ", initial.Issues));
        AuthoringSlotState accepted = Assert.Single(initial.AcceptedSession!.Slots);
        Assert.Same(capture.AcceptedByteArray, accepted.AcceptedByteArray);
        capture = new SelectedFileContentInspection(FileStamp.FromBytes([5, 6, 7, 8]),
            acceptedBytes: new ReadOnlyMemory<byte>([5, 6, 7, 8]));
        session.InvalidateDerivedPublications();
        GeneralMappingDraftRow edited = new("mapping-1", "selected.bin", new ByteRange(sourceStart, length),
            new ByteRange(targetStart, length), 1, "Synthetic authoring edit.", acceptedFileStamp: accepted.FileStamp);

        GeneralAuthoringSessionPreparation prepared = await experience.PrepareMergeSessionAsync(
            session, "NT-HEADLESS", new GeneralMergeDraftState(new GeneralMergeOutputInitializer(capacity, fill),
                new GeneralMappingDraftState([edited])), TestContext.Current.CancellationToken);

        Assert.True(prepared.Succeeded, string.Join(" | ", prepared.Issues));
        AuthoringSlotState retained = Assert.Single(prepared.AcceptedSession!.Slots);
        Assert.Equal(accepted.FileStamp, retained.FileStamp);
        Assert.Equal(accepted.AcceptedBytes!.Value.ToArray(), retained.AcceptedBytes!.Value.ToArray());
        Assert.Same(accepted.AcceptedByteArray, retained.AcceptedByteArray);
        Assert.Equal(["selected.bin"], inspector.Paths);
        GeneralMergeDraftState draft = Assert.IsType<GeneralMergeDraftState>(prepared.AcceptedSession.DraftState);
        Assert.Equal(edited, Assert.Single(draft.Mappings.Rows));
        Assert.Equal(new GeneralMergeOutputInitializer(capacity, fill), draft.OutputInitializer);
    }

    /// <summary>Reselection, removal and context invalidation still capture current content.</summary>
    [Theory]
    [InlineData("reselect")]
    [InlineData("different-path")]
    [InlineData("remove")]
    [InlineData("context")]
    [InlineData("ic")]
    public async Task SelectionAndContextChangesRefreshAcceptedCapture(string transition)
    {
        ArgumentNullException.ThrowIfNull(transition);
        SelectedFileContentInspection capture = Capture();
        PreparationInspector inspector = new(_ => ValueTask.FromResult(capture));
        GeneralAuthoringExperience experience = CreateExperience(inspector);
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        GeneralAuthoringSessionPreparation initial = await experience.PrepareMergeSessionAsync(
            session, "NT-HEADLESS", Draft("selected.bin"), TestContext.Current.CancellationToken);
        Assert.True(initial.Succeeded, string.Join(" | ", initial.Issues));
        GeneralMergeDraftState draft = Assert.IsType<GeneralMergeDraftState>(initial.AcceptedSession!.DraftState);
        capture = new SelectedFileContentInspection(FileStamp.FromBytes([5, 6, 7, 8]),
            acceptedBytes: new ReadOnlyMemory<byte>([5, 6, 7, 8]));
        switch (transition)
        {
            case "reselect":
                draft = Draft("selected.bin");
                break;
            case "different-path":
                draft = Draft("another.bin");
                break;
            case "remove":
                Assert.True(session.SetSlotFile("mapping-1", null, null).Succeeded);
                break;
            case "context":
                session.InvalidateCanonicalPublication();
                break;
            default:
                break;
        }

        GeneralAuthoringSessionPreparation prepared = await experience.PrepareMergeSessionAsync(
            session, transition == "ic" ? "NT-OTHER" : "NT-HEADLESS", draft,
            TestContext.Current.CancellationToken);

        Assert.True(prepared.Succeeded, string.Join(" | ", prepared.Issues));
        AuthoringSlotState refreshed = Assert.Single(prepared.AcceptedSession!.Slots);
        Assert.Equal(capture.FileStamp, refreshed.FileStamp);
        Assert.Equal(capture.AcceptedBytes!.Value.ToArray(), refreshed.AcceptedBytes!.Value.ToArray());
        Assert.Equal(["selected.bin", transition == "different-path" ? "another.bin" : "selected.bin"], inspector.Paths);
    }
}
