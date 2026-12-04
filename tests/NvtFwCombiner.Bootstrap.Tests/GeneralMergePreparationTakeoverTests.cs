using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>General Merge preparation retains one exact compilation across source reinspection.</summary>
public sealed class GeneralMergePreparationTakeoverTests
{
    /// <summary>Synthetic source used for the initial accepted session.</summary>
    private static readonly byte[] InitialSourceBytes = [0xA5, 0x5A];

    /// <summary>Same-length source used to rebind the accepted content stamp.</summary>
    private static readonly byte[] ChangedSourceBytes = [0xA5, 0xC3];

    /// <summary>Preparation starts and completes exactly one selected-file inspection.</summary>
    private static readonly AuthoringInspectionProgress[] SingleSourceProgress = [new(0, 1), new(1, 1)];

    /// <summary>Preparation reports every selected file and rebinds its stamp without replacing the compilation.</summary>
    [Fact]
    public async Task GeneralMergePreparationPublishesOneAcceptedSession()
    {
        using var workspace = TempWorkspace.Create("general-merge-preparation");
        string sourcePath = workspace.Write("source.bin", InitialSourceBytes);
        GeneralMergeDraftState draft = GeneralTestDraftFactory.CreateMergeDraft(
            "0x10",
            [
                GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState(
                    "general-map-1", sourcePath, "0x0", "0x4", "0x2"),
            ]);
        var session = new AuthoringSessionState(ExperienceIds.GeneralMerge);
        var progress = new RecordingAuthoringInspectionProgress();

        GeneralAuthoringSessionPreparation prepared =
            await BootstrapTestHost.Services.GeneralAuthoring.PrepareMergeSessionAsync(
                session, "NT51926", draft, TestContext.Current.CancellationToken, progress);

        Assert.True(prepared.Succeeded, string.Join(" | ", prepared.Issues.Select(static issue => issue.Message)));
        Assert.Same(prepared.AcceptedSession, session.CurrentSnapshot);
        Assert.Equal(SingleSourceProgress, progress.Updates);
        ResolvedCapability initialCapability = Assert.IsType<ResolvedCapability>(
            prepared.AcceptedSession!.GetAcceptedCapability(AuthoringDerivedResultKind.Validation));
        InputArtifactBinding plannedSource = Assert.Single(
            initialCapability.GeneralExecutionPlan!.InputBindings,
            static binding => StringComparer.Ordinal.Equals(binding.BindingId, "general-map-1"));
        Assert.Null(plannedSource.AcceptedContentStamp);

        await File.WriteAllBytesAsync(sourcePath, ChangedSourceBytes, TestContext.Current.CancellationToken);
        GeneralAuthoringSessionPreparation rebound =
            await BootstrapTestHost.Services.GeneralAuthoring.PrepareMergeSessionAsync(
                session, "NT51926", draft, TestContext.Current.CancellationToken);

        Assert.True(rebound.Succeeded, string.Join(" | ", rebound.Issues.Select(static issue => issue.Message)));
        Assert.Same(rebound.AcceptedSession, session.CurrentSnapshot);
        Assert.Same(initialCapability,
            rebound.AcceptedSession!.GetAcceptedCapability(AuthoringDerivedResultKind.Validation));
        Assert.Same(initialCapability.CompiledComposition, rebound.AcceptedSession.ExactCapability!.CompiledComposition);
        Assert.Equal(FileStamp.FromBytes(ChangedSourceBytes),
            Assert.Single(rebound.AcceptedSession.Slots,
                static slot => StringComparer.Ordinal.Equals(slot.DefinitionId, "general-map-1")).FileStamp);
    }
}
