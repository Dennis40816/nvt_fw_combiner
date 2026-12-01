using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Exercises General Merge preparation failures through the shared Application boundary.</summary>
public sealed class GeneralMergePreparationErrorTests
{
    /// <summary>Every unreadable row is reported with its stable id and file name only.</summary>
    [Fact]
    public async Task TwoUnreadableFilesReportBothRowsAndFileNames()
    {
        using TempWorkspace workspace = TempWorkspace.Create("general-merge-unreadable");
        string firstPath = workspace.PathFor("first.bin");
        string secondPath = workspace.PathFor("second.bin");
        GeneralMergeDraftState draft = Draft(firstPath, secondPath);
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        RecordingAuthoringInspectionProgress progress = new();

        GeneralAuthoringSessionPreparation prepared =
            await BootstrapTestHost.Services.GeneralAuthoring.PrepareMergeSessionAsync(
                session, "NT51950", draft, TestContext.Current.CancellationToken, progress);

        Assert.False(prepared.Succeeded);
        Assert.Null(prepared.AcceptedSession);
        Assert.Null(session.CurrentSnapshot);
        Assert.Collection(prepared.Issues,
            issue => AssertUnreadable(issue, "mapping-1", "first.bin", workspace),
            issue => AssertUnreadable(issue, "mapping-2", "second.bin", workspace));
        Assert.Equal(
            [new AuthoringInspectionProgress(0, 2), new AuthoringInspectionProgress(1, 2),
                new AuthoringInspectionProgress(2, 2)],
            progress.Updates);
    }

    /// <summary>Different accepted contents at one locator fail through the typed run verifier.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SamePathChangedBetweenCapturesReturnsTypedMismatch(bool build)
    {
        using TempWorkspace workspace = TempWorkspace.Create("general-merge-conflicting-captures");
        string source = workspace.Write("source.bin", [0x11, 0x12]);
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        InlineProgress progress = new(value =>
        {
            if (value.CompletedWork == 1)
            {
                _ = workspace.Write("source.bin", [0x21, 0x22]);
            }
        });

        GeneralAuthoringSessionPreparation prepared =
            await BootstrapTestHost.Services.GeneralAuthoring.PrepareMergeSessionAsync(
                session, "NT51950", Draft(source, source), TestContext.Current.CancellationToken, progress);

        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        Assert.NotEqual(prepared.AcceptedSession!.Slots[0].FileStamp,
            prepared.AcceptedSession.Slots[1].FileStamp);
        string outputPath = workspace.PathFor("conflict.bin");
        CompositionRunResult result = await ExecuteAsync(prepared, build, build ? outputPath : null);
        Assert.False(result.Succeeded);
        Assert.Contains(result.Report.Issues, static issue =>
            issue.Code == CompositionRunIssueCodes.InputArtifactContentSnapshotMismatch);
        Assert.Empty(result.OutputBytes.ToArray());
        Assert.Null(result.CommittedOutputId);
        Assert.False(File.Exists(outputPath));
    }

    /// <summary>Two rows may use the same immutable file snapshot without a false conflict.</summary>
    [Fact]
    public async Task SamePathWithMatchingCapturesExecutesBothRows()
    {
        using TempWorkspace workspace = TempWorkspace.Create("general-merge-matching-captures");
        string source = workspace.Write("source.bin", [0x11, 0x12]);
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        GeneralAuthoringSessionPreparation prepared =
            await BootstrapTestHost.Services.GeneralAuthoring.PrepareMergeSessionAsync(
                session, "NT51950", Draft(source, source), TestContext.Current.CancellationToken);
        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));

        CompositionRunResult result = await ExecuteAsync(prepared, build: false);

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        byte[] expected = [0x11, 0x12, 0x11, 0x12, 0, 0, 0, 0];
        Assert.Equal(expected, result.OutputBytes.ToArray());
    }

    /// <summary>An address edit retains the accepted content identity and refuses changed input bytes.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AddressEditAfterFileChangeReturnsContentSnapshotMismatch(bool changeLength)
    {
        using TempWorkspace workspace = TempWorkspace.Create("general-merge-address-edit");
        string source = workspace.Write("source.bin", [0x11, 0x12]);
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        GeneralMergeDraftState initial = SingleRowDraft(source);
        GeneralAuthoringSessionPreparation accepted =
            await BootstrapTestHost.Services.GeneralAuthoring.PrepareMergeSessionAsync(
                session, "NT51950", initial, TestContext.Current.CancellationToken);
        Assert.True(accepted.Succeeded, CompositionExecutionTestSupport.FormatIssues(accepted.Issues));
        GeneralMergeDraftState bound = Assert.IsType<GeneralMergeDraftState>(accepted.AcceptedSession!.DraftState);
        GeneralMappingDraftRow row = Assert.Single(bound.Mappings.Rows);
        byte[] changed = changeLength ? [0x21, 0x22, 0x23] : [0x21, 0x22];
        _ = workspace.Write("source.bin", changed);
        GeneralMergeDraftState edited = new(bound.OutputInitializer, new GeneralMappingDraftState(
        [
            new GeneralMappingDraftRow(row.MappingId, ExplicitMappingOperationKind.CopyRange, row.Source, row.SourceRange,
                row.TargetAddressSpaceId, new ByteRange(2, row.TargetRange.Length), row.OverlapPolicy,
                row.Alignment, row.Reason),
        ]));

        GeneralAuthoringSessionPreparation prepared =
            await BootstrapTestHost.Services.GeneralAuthoring.PrepareMergeSessionAsync(
                session, "NT51950", edited, TestContext.Current.CancellationToken);

        Assert.False(prepared.Succeeded);
        Assert.Null(prepared.AcceptedSession);
        Assert.Same(accepted.AcceptedSession, session.CurrentSnapshot);
        Assert.Equal(CompositionRunIssueCodes.InputArtifactContentSnapshotMismatch,
            Assert.Single(prepared.Issues).Code);
    }

    /// <summary>Preview and Build do not replace the Application draft of the accepted session.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FinishedRunPreservesAcceptedDraftIdentity(bool build)
    {
        using TempWorkspace workspace = TempWorkspace.Create("general-merge-draft-identity");
        string source = workspace.Write("source.bin", [0x11, 0x12]);
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        GeneralAuthoringSessionPreparation prepared =
            await BootstrapTestHost.Services.GeneralAuthoring.PrepareMergeSessionAsync(
                session, "NT51950", SingleRowDraft(source), TestContext.Current.CancellationToken);
        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        GeneralMergeDraftState draft = Assert.IsType<GeneralMergeDraftState>(prepared.AcceptedSession!.DraftState);

        CompositionRunResult result = await ExecuteAsync(prepared, build,
            build ? workspace.PathFor("output.bin") : null);

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        Assert.Same(prepared.AcceptedSession, session.CurrentSnapshot);
        Assert.Same(draft, session.CurrentSnapshot!.DraftState);
        Assert.Same(draft.Mappings, result.AcceptedGeneralMappingDraft);
    }

    private static void AssertUnreadable(CompositionIssue issue, string mappingId, string fileName,
        TempWorkspace workspace)
    {
        Assert.Equal(GeneralSelectedFileInspectionIssueCodes.InspectionFailed, issue.Code);
        Assert.Equal(mappingId, issue.OperationId);
        Assert.Contains(mappingId, issue.Message, StringComparison.Ordinal);
        Assert.Contains(fileName, issue.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(Path.GetDirectoryName(workspace.PathFor(fileName))!, issue.Message, StringComparison.Ordinal);
    }

    private static GeneralMergeDraftState SingleRowDraft(string source)
    {
        return GeneralTestDraftFactory.CreateMergeDraft("8",
        [
            GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState("mapping-1", source, "0", "0", "2"),
        ]);
    }

    private static GeneralMergeDraftState Draft(string first, string second)
    {
        return GeneralTestDraftFactory.CreateMergeDraft("8",
        [
            GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState("mapping-1", first, "0", "0", "2"),
            GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState("mapping-2", second, "0", "2", "2"),
        ]);
    }

    private static ValueTask<CompositionRunResult> ExecuteAsync(
        GeneralAuthoringSessionPreparation prepared, bool build, string? outputPath = null)
    {
        return BootstrapTestHost.Services.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(prepared.AcceptedSession!,
                new Dictionary<string, string>(StringComparer.Ordinal), build, outputPath: outputPath,
                actionReadiness: prepared.Readiness),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);
    }

    private sealed class InlineProgress(Action<AuthoringInspectionProgress> report) : IProgress<AuthoringInspectionProgress>
    {
        public void Report(AuthoringInspectionProgress value)
        {
            report(value);
        }
    }
}
