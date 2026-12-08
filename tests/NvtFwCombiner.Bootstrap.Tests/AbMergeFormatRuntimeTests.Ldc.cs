// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Exercises optional LDC through the public production AB authoring route.</summary>
public sealed partial class AbMergeFormatRuntimeTests
{
    /// <summary>Both DP modes retain the canonical overlap severity and named half-open location.</summary>
    [Theory]
    [InlineData(AbMergeDpMode.Normal, true)]
    [InlineData(AbMergeDpMode.Normal, false)]
    [InlineData(AbMergeDpMode.Dummy, true)]
    [InlineData(AbMergeDpMode.Dummy, false)]
    public async Task PublicLdcOverlapRetainsTypedLocationAsync(AbMergeDpMode mode, bool equal)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-public-ldc-overlap");
        CompositionHostServices host = CreatePublicLdcHost(workspace);
        CompiledAuthoringSelectedInput[] inputs = PublicLdcInputs(workspace, mode);
        byte[] ldc = inputs[^1].Bytes!.Value.ToArray();
        ldc[0xA000] = equal ? (byte)0 : (byte)1;
        inputs[^1] = inputs[^1] with { Bytes = ldc };
        CompiledAuthoringSessionPreparation prepared = await host.AbMergeAuthoring.PrepareSessionAsync(
            new AuthoringSessionState(ExperienceIds.AbMerge), "NT51951", null, inputs, mode, TestContext.Current.CancellationToken);
        Assert.True(prepared.Succeeded, string.Join(" | ", prepared.Issues.Select(static issue => issue.Message)));
        CompositionPlan plan = prepared.Snapshot!.ExactCapability!.CompiledComposition.Plan;
        CompositionExecutionResult result = await CompositionEngine.ExecuteAsync(plan, new CompositionExecutionInput(
            inputs.ToDictionary(static input => input.SlotId, static input => input.Bytes!.Value.ToArray(), StringComparer.Ordinal)),
            static (_, staged, _, _, _) => ValueTask.FromResult(CompositionExternalProcessorResult.Success(staged.ToArray())),
            TestContext.Current.CancellationToken);

        Assert.Equal(equal ? CompositionExecutionStatus.Succeeded : CompositionExecutionStatus.Failed, result.Status);
        CompositionIssue issue = Assert.Single(result.Issues, static issue => issue.ExclusiveMergeOverlap is not null);
        Assert.Equal(equal ? CompositionIssueCodes.ExecutionExclusiveMergeEqualValues : CompositionIssueCodes.ExecutionExclusiveMergeOverlap, issue.Code);
        Assert.Equal(equal ? CompositionIssueSeverity.Warning : CompositionIssueSeverity.Error, issue.Severity);
        ExclusiveMergeOverlapDiagnostic location = Assert.IsType<ExclusiveMergeOverlapDiagnostic>(issue.ExclusiveMergeOverlap);
        Assert.Equal("output-image", location.TargetSpaceId);
        Assert.Equal(new ByteRange(0xA000, 1), Assert.Single(location.Ranges).Range);
        Assert.Equal(["tp-a-input", "ldc-input"], Assert.Single(location.Ranges).SlotIds);
        Assert.Equal(equal ? 0x100000 : 0, result.OutputBytes.Length);
    }

    /// <summary>A short selected LDC remains an inspected input error with its source-space evidence.</summary>
    [Theory]
    [InlineData(AbMergeDpMode.Normal)]
    [InlineData(AbMergeDpMode.Dummy)]
    public async Task PublicLdcShortInputHasTypedSourceEvidenceAsync(AbMergeDpMode mode)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-public-ldc-short");
        CompositionHostServices host = CreatePublicLdcHost(workspace);
        CompiledAuthoringSelectedInput[] inputs = PublicLdcInputs(workspace, mode);
        inputs[^1] = inputs[^1] with { Bytes = new byte[0x5CFFF] };

        CompiledAuthoringSessionPreparation prepared = await host.AbMergeAuthoring.PrepareSessionAsync(
            new AuthoringSessionState(ExperienceIds.AbMerge), "NT51951", null, inputs, mode, TestContext.Current.CancellationToken);

        Assert.False(prepared.Succeeded);
        AuthoringInputSlotStatus status = prepared.Inspection!.Statuses["ldc-input"];
        Assert.True(status.BlocksBuild);
        Assert.Equal("ldc-input", status.Inspection!.DiagnosticEvidence!.AddressSpaceId);
        _ = Assert.NotNull(status.Inspection.DiagnosticEvidence.SourceRange);
        Assert.NotEmpty(prepared.Issues);
    }

    /// <summary>A public preview persists the route's unverified evidence without gaining certification on reload.</summary>
    [Theory]
    [InlineData(AbMergeDpMode.Normal)]
    [InlineData(AbMergeDpMode.Dummy)]
    public async Task PublicLdcPreviewPersistsUnverifiedEvidenceAsync(AbMergeDpMode mode)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-public-ldc-report");
        ExternalProcessorEnvironmentLoader environment = new(RepositoryPaths.FromRepositoryRoot("external-tools"));
        Assert.True((await ((NvtFwCombiner.Application.ExternalTools.IExternalProcessorEnvironmentLoader)environment)
            .LoadToCompletionAsync(null, TestContext.Current.CancellationToken)).Succeeded);
        CompositionHostServices host = CompositionHostServices.Create(environment, loadPolicy: null,
            localStateDirectory: IsolatedLocalState.CreateDirectory(), configurationPath: workspace.PathFor("format.json"));
        CompiledAuthoringSelectedInput[] inputs = PublicLdcInputs(workspace, mode);
        CompiledAuthoringSessionPreparation prepared = await host.AbMergeAuthoring.PrepareSessionAsync(
            new AuthoringSessionState(ExperienceIds.AbMerge), "NT51951", null, inputs, mode, TestContext.Current.CancellationToken);
        Assert.True(prepared.Succeeded, string.Join(" | ", prepared.Issues.Select(static issue => issue.Message)));
        CapabilityActionReadinessSnapshot? readiness = await host.AbMergeAuthoring.GetActionReadinessAsync(
            prepared.Snapshot!, TestContext.Current.CancellationToken);

        CompositionRunResult result = await host.CompositionExecution.ExecuteAsync(new AcceptedCompositionExecutionRequest(
            prepared.Snapshot!, inputs.ToDictionary(static input => input.SlotId, static input => input.SelectedPathHint, StringComparer.Ordinal),
            build: false, actionReadiness: readiness), new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        CapabilityRunSummary summary = Assert.IsType<CapabilityRunSummary>(result.Report.Capability);
        Assert.Contains("nt51951", summary.RouteId, StringComparison.Ordinal);
        Assert.Equal("unverified", summary.VerificationStatus);
        using JsonDocument json = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
        CapabilityRunSummary loaded = Assert.IsType<CapabilityRunSummary>(CompositionRunReportJson.ReadCapabilitySummary(json.RootElement));
        Assert.Equal(JsonSerializer.Serialize(summary), JsonSerializer.Serialize(loaded));
    }

    /// <summary>Clearing an optional input invalidates the outstanding inspection lease in either DP mode.</summary>
    [Theory]
    [InlineData(AbMergeDpMode.Normal)]
    [InlineData(AbMergeDpMode.Dummy)]
    public async Task PublicLdcClearRejectsEarlierInspectionResultAsync(AbMergeDpMode mode)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-public-ldc-stale");
        CompositionHostServices host = CreatePublicLdcHost(workspace);
        CompiledAuthoringSelectedInput[] inputs = PublicLdcInputs(workspace, mode);
        AuthoringSessionState session = new(ExperienceIds.AbMerge);
        CompiledAuthoringSessionPreparation prepared = await host.AbMergeAuthoring.PrepareSessionAsync(
            session, "NT51951", null, inputs, mode, TestContext.Current.CancellationToken);
        Assert.True(prepared.Succeeded);
        Dictionary<string, string> paths = inputs.ToDictionary(static input => input.SlotId, static input => input.SelectedPathHint, StringComparer.Ordinal);
        AuthoringSlotInspectionBatchStartResult started = session.BeginSlotFileInspections(paths);
        Assert.True(started.Succeeded);
        AbMergeAuthoringExperience owner = Assert.IsType<AbMergeAuthoringExperience>(host.AbMergeAuthoring);
        AbMergeInspectionBatch pending = owner.InspectInputSlotsCaptured("NT51951",
            [.. inputs.Select(input => new FirmwareInspectionSnapshotInput(input.SlotId, input.SelectedPathHint,
                AbMergeAddressSpaceId: input.SlotId, AuthoringRevision: started.Snapshot!.AuthoringRevision.Value,
                ExactCapability: started.Snapshot.ExactCapability))], File.ReadAllBytes, configuration: null);

        Assert.True(session.SetSlotFile("ldc-input", null, null).Succeeded);
        ActiveSessionSnapshot current = session.CurrentSnapshot!;
        AuthoringSessionTransitionResult completed = session.TryCompleteSlotFileInspectionBatch(pending.Catalog!, started.Leases, pending.Statuses);

        Assert.False(completed.Succeeded);
        Assert.Same(current, session.CurrentSnapshot);
        Assert.Empty(current.InputSlotStatuses);
        Assert.Null(Assert.Single(current.Slots, static slot => slot.DefinitionId == "ldc-input").SelectedPath);
    }

    /// <summary>Observed Desay input with LDC remains a typed refusal in both DP modes.</summary>
    [Theory]
    [InlineData(AbMergeDpMode.Normal)]
    [InlineData(AbMergeDpMode.Dummy)]
    public async Task PublicLdcDesayInputsRemainRefusedAsync(AbMergeDpMode mode)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-public-ldc-desay");
        CompositionHostServices host = CreatePublicLdcHost(workspace);
        CompiledAuthoringSelectedInput[] inputs = PublicLdcInputs(workspace, mode);
        CompiledAuthoringSelectedInput[] desay = [.. inputs.Select(input =>
            input.SlotId is "tp-a-input" or "tp-b-input" ? input with { Bytes = CreateTp(0x97, 2) } : input)];

        CompiledAuthoringSessionPreparation prepared = await host.AbMergeAuthoring.PrepareSessionAsync(
            new AuthoringSessionState(ExperienceIds.AbMerge), "NT51951", null, desay, mode, TestContext.Current.CancellationToken);

        Assert.False(prepared.Succeeded);
        Assert.Contains(prepared.Issues, static issue => issue.Code == InputSelectionReadinessIssueCodes.SelectionNotApplicable &&
            issue.Severity == CompositionIssueSeverity.Error);
    }

    private static CompositionHostServices CreatePublicLdcHost(TempWorkspace workspace)
    {
        return CompositionHostServices.Create(new ExternalProcessorEnvironmentLoader(), loadPolicy: null,
            localStateDirectory: IsolatedLocalState.CreateDirectory(), configurationPath: workspace.PathFor("format.json"));
    }

    private static CompiledAuthoringSelectedInput[] PublicLdcInputs(TempWorkspace workspace, AbMergeDpMode mode)
    {
        byte[] ldc = [.. Enumerable.Repeat((byte)0xFF, 0x5D000)];
        ldc[0] = 0x61;
        ldc[0x41000] = 0x62;
        ldc[0x41001] = 0x63;
        byte[] tp = CreateTp(0x84, 2);
        byte[] dp = [.. Enumerable.Repeat((byte)0xFF, 0x100000)];
        CompiledAuthoringSelectedInput[] normal = mode == AbMergeDpMode.Normal
            ? [new CompiledAuthoringSelectedInput("dp-ab-input", workspace.Write("dp.bin", dp), dp)] : [];
        string sharedTp = workspace.Write("tp.bin", tp);
        return [.. normal, new("tp-a-input", sharedTp, tp), new("tp-b-input", sharedTp, tp),
            new("ldc-input", workspace.Write("ldc.bin", ldc), ldc)];
    }
}
