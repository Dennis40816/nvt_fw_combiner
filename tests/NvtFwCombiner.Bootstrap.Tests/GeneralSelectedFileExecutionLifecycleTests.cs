using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// Verifies that desktop-style Preview and Build consume one explicitly
/// accepted General selected-file draft until Reload/Rebind replaces it.
/// </summary>
public sealed class GeneralSelectedFileExecutionLifecycleTests
{
    /// <summary>The canonical preparation path rejects a missing file before accepting a session.</summary>
    [Fact]
    public async Task CanonicalPreparationRejectsUnboundSelectedFile()
    {
        var unboundDraft = new GeneralMappingDraftState(
        [
            new GeneralMappingDraftRow(
                "mapping-1",
                ExplicitMappingOperationKind.CopyRange,
                GeneralMappingSource.File(@"C:\does-not-exist\source.bin"),
                new ByteRange(0, 1),
                CompositionAddressSpaceIds.OutputImage,
                new ByteRange(0, 1),
                OverlapPolicy.Reject,
                alignment: 1,
                "Unbound content snapshot test."),
        ]);

        var session = new AuthoringSessionState(
            ExperienceIds.GeneralMerge);
        var progress = new RecordingAuthoringInspectionProgress();
        GeneralAuthoringSessionPreparation prepared =
            await BootstrapTestHost.Services.GeneralAuthoring
                .PrepareMergeSessionAsync(
                session,
                    "NT51950",
                    GeneralMergeAuthoringUseCase.CreateDraft(
                        ResolveGeneralMergeInitializer("0x10"),
                        unboundDraft),
                    TestContext.Current.CancellationToken,
                    progress);

        Assert.False(prepared.Succeeded);
        Assert.Equal(
            [new AuthoringInspectionProgress(0, 1), new AuthoringInspectionProgress(1, 1)],
            progress.Updates);
        Assert.Null(prepared.AcceptedSession);
        Assert.False(File.Exists(@"C:\does-not-exist\source.bin"));
    }

    /// <summary>
    /// Customized Merge Preview and Build reuse the immutable bytes accepted by one session.
    /// </summary>
    [Fact]
    public async Task GeneralMergeBuildReusesAcceptedBytesAfterSelectedPathChanges()
    {
        using var workspace = TempWorkspace.Create("nfc-customized-merge-content-lifecycle");
        string sourcePath = workspace.Write("source.bin", [0x10, 0x11, 0x12, 0x13]);
        AuthoringMappingState[] inputs =
        [
            GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState(
                "mapping-1", sourcePath, "0x0", "0x0", "0x4"),
        ];
        GeneralMergeDraftState pending = GeneralTestDraftFactory.CreateMergeDraft("0x10", inputs);
        var session = new AuthoringSessionState(
            ExperienceIds.GeneralMerge);
        RecordingAuthoringInspectionProgress progress = new();
        ActiveSessionSnapshot acceptedSession = await AcceptGeneralMergeSessionAsync(
            session, "NT51950", pending, progress);
        Assert.Equal(
            [new AuthoringInspectionProgress(0, 1), new AuthoringInspectionProgress(1, 1)],
            progress.Updates);
        GeneralMergeDraftState accepted = Assert.IsType<GeneralMergeDraftState>(
            acceptedSession.DraftState);
        ResolvedCapability capability =
            Assert.IsType<ResolvedCapability>(
                acceptedSession.GetAcceptedCapability(AuthoringDerivedResultKind.Validation));
        CompositionRunResult preview =
            Assert.IsType<CompositionRunResult>(await BootstrapTestHost.Services.CompositionExecution.ExecuteAsync(
                new AcceptedCompositionExecutionRequest(
                    acceptedSession,
                    new RunDestination.Preview()),
                new CompositionRunProgressFeed(),
                TestContext.Current.CancellationToken));

        Assert.True(preview.Succeeded, CompositionRunReportJson.Serialize(preview));
        Assert.Same(capability, preview.ResolvedCapability);
        GeneralMappingDraftState acceptedDraft =
            Assert.IsType<GeneralMappingDraftState>(
                preview.AcceptedGeneralMappingDraft);
        GeneralMappingDraftRow acceptedRow = Assert.Single(acceptedDraft.Rows);
        FileStamp acceptedStamp = Assert.IsType<FileStamp>(
            acceptedRow.Source.AcceptedFileStamp);
        await File.WriteAllBytesAsync(
            sourcePath,
            [0x10, 0x11, 0x99, 0x13],
            TestContext.Current.CancellationToken);
        string outputPath = workspace.PathFor("output.bin");

        CompositionRunResult build =
            Assert.IsType<CompositionRunResult>(await BootstrapTestHost.Services.CompositionExecution.ExecuteAsync(
                new AcceptedCompositionExecutionRequest(
                    acceptedSession,
                    new RunDestination.Loose(OutputTarget.FromPath(outputPath))),
                new CompositionRunProgressFeed(),
                TestContext.Current.CancellationToken));

        Assert.True(build.Succeeded, CompositionRunReportJson.Serialize(build));
        Assert.Equal(
            [0x10, 0x11, 0x12, 0x13, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF],
            await File.ReadAllBytesAsync(
                outputPath,
                TestContext.Current.CancellationToken));
        AssertReportInputHash(
            build,
            Path.GetFileName(sourcePath),
            acceptedStamp.Sha256);

        progress.Updates.Clear();
        GeneralAuthoringSessionPreparation rebound =
            await BootstrapTestHost.Services.GeneralAuthoring
                .PrepareMergeSessionAsync(
                    session,
                    "NT51950",
                    pending,
                    TestContext.Current.CancellationToken,
                    progress);
        Assert.True(
            rebound.Succeeded,
            string.Join(" | ", rebound.Issues.Select(static issue => issue.Message)));
        Assert.Same(
            capability,
            rebound.AcceptedSession!.GetAcceptedCapability(
                AuthoringDerivedResultKind.Validation));
        Assert.Same(capability.CompiledComposition, rebound.AcceptedSession.ExactCapability!.CompiledComposition);
        Assert.Equal(
            [new AuthoringInspectionProgress(0, 1), new AuthoringInspectionProgress(1, 1)],
            progress.Updates);
        Assert.NotEqual(acceptedStamp, Assert.Single(rebound.AcceptedSession.Slots).FileStamp);
        Assert.Equal(
            FileStamp.FromBytes([0x10, 0x11, 0x99, 0x13]),
            Assert.Single(rebound.AcceptedSession.Slots).FileStamp);
    }

    /// <summary>Customized Merge batch preparation accepts two files under one exact compilation.</summary>
    [Fact]
    public async Task GeneralMergeTwoFilesRetainExactCompilationAndReachReadiness()
    {
        using var workspace = TempWorkspace.Create("nfc-customized-merge-two-files");
        string firstPath = workspace.Write("first.bin", [0x11, 0x12]);
        string secondPath = workspace.Write("second.bin", [0x21, 0x22]);
        GeneralMergeDraftState pending = GeneralTestDraftFactory.CreateMergeDraft(
            "0x10",
            [
                GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState(
                    "mapping-1", firstPath, "0x0", "0x0", "0x2"),
                GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState(
                    "mapping-2", secondPath, "0x0", "0x2", "0x2"),
            ]);
        var session = new AuthoringSessionState(
            ExperienceIds.GeneralMerge);

        GeneralAuthoringSessionPreparation prepared =
            await BootstrapTestHost.Services.GeneralAuthoring
                .PrepareMergeSessionAsync(
                session,
                "NT51950",
                pending,
                TestContext.Current.CancellationToken);

        Assert.True(prepared.Succeeded, string.Join(
            " | ",
            prepared.Issues.Select(static issue => $"{issue.Code}: {issue.Message}")));
        Assert.All(prepared.AcceptedSession!.Slots, static slot => Assert.True(
            slot.Lifecycle is AuthoringSlotLifecycle.Verified or AuthoringSlotLifecycle.Warning));
        Assert.True(prepared.Readiness!.Build.IsAvailable);
        Assert.NotNull(prepared.AcceptedSession.GetAcceptedCapability(
            AuthoringDerivedResultKind.Validation));
    }

    /// <summary>One source that changed length makes the whole Customized Merge compile again.</summary>
    [Fact]
    public async Task GeneralMergeOneChangedSourceLengthCompilesAgain()
    {
        using var workspace = TempWorkspace.Create("nfc-customized-merge-length-change");
        string firstPath = workspace.Write("first.bin", [0x11, 0x12]);
        string secondPath = workspace.Write("second.bin", [0x21, 0x22]);
        GeneralMergeDraftState draft = GeneralTestDraftFactory.CreateMergeDraft(
            "0x10",
            [
                GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState(
                    "mapping-1", firstPath, "0x0", "0x0", "0x2"),
                GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState(
                    "mapping-2", secondPath, "0x0", "0x2", "0x2"),
            ]);
        var session = new AuthoringSessionState(ExperienceIds.GeneralMerge);
        ActiveSessionSnapshot first = await AcceptGeneralMergeSessionAsync(session, "NT51950", draft);
        await File.WriteAllBytesAsync(secondPath, [0x21, 0x22, 0x23, 0x24], TestContext.Current.CancellationToken);

        ActiveSessionSnapshot second = await AcceptGeneralMergeSessionAsync(session, "NT51950", draft);

        Assert.NotSame(first.ExactCapability, second.ExactCapability);
    }

    private static async Task<ActiveSessionSnapshot> AcceptGeneralMergeSessionAsync(
        AuthoringSessionState session,
        string icId,
        GeneralMergeDraftState draft,
        IProgress<AuthoringInspectionProgress>? progress = null)
    {
        GeneralAuthoringSessionPreparation prepared =
            await BootstrapTestHost.Services.GeneralAuthoring
                .PrepareMergeSessionAsync(
                session,
                icId,
                draft,
                TestContext.Current.CancellationToken,
                progress);
        Assert.True(prepared.Succeeded, string.Join(" | ", prepared.Issues.Select(static issue => $"{issue.Code}: {issue.Message}")));
        return prepared.AcceptedSession!;
    }

    private static GeneralMergeInitializer ResolveGeneralMergeInitializer(
        string outputLength)
    {
        Assert.True(
            GeneralMergeAuthoringUseCase.TryResolveOutputInitializer(
                outputLength,
                outputFillByte: null,
                out GeneralMergeInitializer? initializer));
        return initializer;
    }

    private static void AssertReportInputHash(
        CompositionRunResult result,
        string originalFileName,
        string expectedSha256)
    {
        using var report = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
        JsonElement input = Assert.Single(
            report.RootElement.GetProperty("Inputs").EnumerateArray(),
            input => StringComparer.Ordinal.Equals(
                input.GetProperty("OriginalFileName").GetString(),
                originalFileName));
        Assert.Equal(expectedSha256, input.GetProperty("Sha256").GetString());
    }
}
