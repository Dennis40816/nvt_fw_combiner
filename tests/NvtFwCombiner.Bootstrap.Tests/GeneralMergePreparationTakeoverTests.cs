using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>General Merge preparation retains one exact compilation across source reinspection.</summary>
public sealed class GeneralMergePreparationTakeoverTests
{
    /// <summary>Reselecting a same-length source retains compilation and executes current accepted bytes.</summary>
    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task SameLengthReselectionRetainsExactCompilationAndUsesCurrentSource(bool differentPath, bool sameBytes)
    {
        using TempWorkspace workspace = TempWorkspace.Create("general-merge-reselection");
        string first = workspace.Write("first.bin", [1, 2, 3, 4]);
        string second = differentPath ? workspace.PathFor("second.bin") : first;
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge);
        CompositionHostServices host = BootstrapTestHost.Services;
        await VerifyReselectionAsync(host, session, path => host.GeneralAuthoring.PrepareMergeSessionAsync(
            session, "NT51926", GeneralTestDraftFactory.CreateMergeDraft("0x10",
                [GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState(
                    "mapping-1", path, "0", "4", "4")]), TestContext.Current.CancellationToken),
            first, second, sameBytes ? [1, 2, 3, 4] : [5, 6, 7, 8], workspace.PathFor("output.bin"), 4, 16);
    }

    /// <summary>A catalog reload invalidates the retained IC compilation even when the mapping length still matches.</summary>
    [Fact]
    public async Task SameLengthReselectionRefusesReloadedGeneralMergeCompilation()
    {
        using TempWorkspace workspace = TempWorkspace.Create("general-merge-reload");
        var host = new IsolatedBootstrapTestHost();
        var session = new AuthoringSessionState(ExperienceIds.GeneralMerge);
        string source = workspace.Write("source.bin", [1, 2, 3, 4]);
        GeneralMergeDraftState draft = GeneralTestDraftFactory.CreateMergeDraft("0x10",
            [GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState("mapping-1", source, "0", "4", "4")]);
        GeneralAuthoringSessionPreparation accepted = await host.Services.GeneralAuthoring.PrepareMergeSessionAsync(
            session, "NT51926", draft, TestContext.Current.CancellationToken);
        Assert.True(accepted.Succeeded, CompositionExecutionTestSupport.FormatIssues(accepted.Issues));
        Assert.True(host.Catalog.Reload(TestContext.Current.CancellationToken).Succeeded);

        GeneralAuthoringSessionPreparation result = await host.Services.GeneralAuthoring.PrepareMergeSessionAsync(
            session, "NT51926", draft, TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Null(result.AcceptedSession);
        CompositionIssue issue = Assert.Single(result.Issues);
        Assert.Equal("general-merge.v2-candidate.compilation-unexpected", issue.Code);
        Assert.Equal("The retained General Merge compilation belongs to another publication.", issue.Message);
    }

    internal static async Task VerifyReselectionAsync(
        CompositionHostServices host,
        AuthoringSessionState session,
        Func<string, ValueTask<GeneralAuthoringSessionPreparation>> prepare,
        string first,
        string second,
        byte[] selectedBytes,
        string outputPath,
        int targetStart,
        int outputLength)
    {
        GeneralAuthoringSessionPreparation initial = await prepare(first);
        Assert.True(initial.Succeeded, string.Join(" | ", initial.Issues.Select(static issue => issue.Message)));
        ActiveSessionSnapshot previous = Assert.IsType<ActiveSessionSnapshot>(initial.AcceptedSession);
        ResolvedCapability capability = Assert.IsType<ResolvedCapability>(previous.ExactCapability);
        AuthoringPublicationLease oldLease = session.CapturePublicationLease(AuthoringDerivedResultKind.Preview);
        Assert.True(session.TryPublish(oldLease,
            new AuthoringDerivedPublication(AuthoringDerivedResultKind.Preview, "old-preview")).Succeeded);
        await File.WriteAllBytesAsync(second, selectedBytes, TestContext.Current.CancellationToken);

        GeneralAuthoringSessionPreparation rebound = await prepare(second);

        Assert.True(rebound.Succeeded, string.Join(" | ", rebound.Issues.Select(static issue => issue.Message)));
        Assert.Empty(rebound.Issues);
        Assert.True(rebound.Readiness!.Build.IsAvailable);
        ActiveSessionSnapshot current = Assert.IsType<ActiveSessionSnapshot>(rebound.AcceptedSession);
        Assert.Same(current, session.CurrentSnapshot);
        Assert.Same(capability, current.ExactCapability);
        Assert.Same(capability.CompiledComposition, current.ExactCapability!.CompiledComposition);
        Assert.True(current.AuthoringRevision.Value > previous.AuthoringRevision.Value);
        Assert.False(session.IsPublicationCurrent(oldLease));
        AuthoringPublicationResult stale = session.TryPublish(oldLease,
            new AuthoringDerivedPublication(AuthoringDerivedResultKind.Preview, "stale-preview"));
        Assert.False(stale.Succeeded);
        Assert.Equal(AuthoringSessionIssueCodes.StalePublication, stale.Issue!.Code);
        Assert.DoesNotContain(current.DerivedPublications, static publication =>
            publication.Kind == AuthoringDerivedResultKind.Preview);
        GeneralMappingDraftState mappings = current.DraftState is GeneralMergeDraftState merge
            ? merge.Mappings : Assert.IsType<GeneralMappingDraftState>(current.DraftState);
        GeneralMappingDraftRow row = Assert.Single(mappings.Rows);
        Assert.Equal(second, row.Source.Reference);
        Assert.Equal(FileStamp.FromBytes(selectedBytes), row.Source.AcceptedFileStamp);
        AuthoringSlotState slot = Assert.Single(current.Slots, static slot => slot.DefinitionId == "mapping-1");
        Assert.Equal(second, slot.SelectedPath);
        Assert.Equal(row.Source.AcceptedFileStamp, slot.FileStamp);
        await VerifyReselectedExecutionAsync(host, rebound, second, selectedBytes, outputPath, targetStart, outputLength);
    }

    private static async Task VerifyReselectedExecutionAsync(CompositionHostServices host,
        GeneralAuthoringSessionPreparation prepared, string selectedPath, byte[] selectedBytes,
        string outputPath, int targetStart, int outputLength)
    {
        ActiveSessionSnapshot current = prepared.AcceptedSession!;
        CompositionOutputBundleProposal proposal = host.CompositionOutputNaming.ResolveAcceptedBundleProposal(current);
        CompositionOutputBundleSourceSummary source = Assert.Single(proposal.Sources,
            source => source.OriginalFileName == Path.GetFileName(selectedPath));
        Assert.Equal(FileStamp.FromBytes(selectedBytes).Sha256, source.Sha256);
        byte[] expected = new byte[outputLength];
        selectedBytes.CopyTo(expected, targetStart);
        await File.WriteAllBytesAsync(selectedPath, [9, 9, 9, 9], TestContext.Current.CancellationToken);
        CompositionRunResult preview = await host.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(current, new Dictionary<string, string>(StringComparer.Ordinal),
                build: false, actionReadiness: prepared.Readiness),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);
        Assert.True(preview.Succeeded, CompositionRunReportJson.Serialize(preview));
        Assert.Same(current.ExactCapability, preview.ResolvedCapability);
        Assert.Equal(expected, preview.OutputBytes.ToArray());
        CompositionRunResult build = await host.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(current, new Dictionary<string, string>(StringComparer.Ordinal),
                build: true, actionReadiness: prepared.Readiness,
                outputBundle: proposal.CreateIntent(Path.GetDirectoryName(outputPath)!, "bundle")),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);
        Assert.True(build.Succeeded, CompositionRunReportJson.Serialize(build));
        Assert.True(build.IsDeliveryComplete, build.DeliveryFailureMessage);
        Assert.Equal(expected, build.OutputBytes.ToArray());
        CompositionOutputBundleDeliverySummary delivered = Assert.IsType<CompositionOutputBundleDeliverySummary>(build.Report.BundleDelivery);
        Assert.Equal(expected, await File.ReadAllBytesAsync(Path.Combine(delivered.ResolvedDirectory, build.OutputFileName),
            TestContext.Current.CancellationToken));
        CompositionOutputBundleDeliveredArtifactSummary deliveredSource = Assert.Single(delivered.Artifacts,
            artifact => artifact.BindingId == source.BindingId);
        Assert.Equal(Path.GetFileName(selectedPath), deliveredSource.DeliveredFileName);
        Assert.Equal(selectedBytes, await File.ReadAllBytesAsync(Path.Combine(delivered.ResolvedDirectory, deliveredSource.DeliveredFileName),
            TestContext.Current.CancellationToken));
    }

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
