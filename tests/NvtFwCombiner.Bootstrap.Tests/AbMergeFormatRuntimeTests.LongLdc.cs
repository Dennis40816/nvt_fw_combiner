// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Exercises captured whole-file LDC geometry through public AB authoring and execution.</summary>
public sealed partial class AbMergeFormatRuntimeTests
{
    /// <summary>Preview and Build retain the complete captured LDC in either DP mode despite caller mutation.</summary>
    [Theory]
    [InlineData(AbMergeDpMode.Normal)]
    [InlineData(AbMergeDpMode.Dummy)]
    public async Task PublicLongLdcPreviewAndBuildUseCapturedWholeFileAsync(AbMergeDpMode mode)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-public-long-ldc");
        ExternalProcessorEnvironmentLoader environment = new(RepositoryPaths.FromRepositoryRoot("external-tools"));
        Assert.True((await ((NvtFwCombiner.Application.ExternalTools.IExternalProcessorEnvironmentLoader)environment)
            .LoadToCompletionAsync(null, TestContext.Current.CancellationToken)).Succeeded);
        CompositionHostServices host = CompositionHostServices.Create(environment, loadPolicy: null,
            localStateDirectory: IsolatedLocalState.CreateDirectory(), configurationPath: workspace.PathFor("format.json"));
        CompiledAuthoringSelectedInput[] inputs = PublicLdcInputs(workspace, mode);
        byte[] ldc = [.. inputs[^1].Bytes!.Value.ToArray(), .. Enumerable.Repeat((byte)0xFF, 0xA3001)];
        ldc[^1] = 0x71;
        inputs[^1] = inputs[^1] with { Bytes = ldc, SelectedPathHint = workspace.Write("long-ldc.bin", ldc) };
        CompiledAuthoringSessionPreparation prepared = await host.AbMergeAuthoring.PrepareSessionAsync(
            new AuthoringSessionState(ExperienceIds.AbMerge), "NT51951", null, inputs, mode, TestContext.Current.CancellationToken);
        Assert.True(prepared.Succeeded, string.Join(" | ", prepared.Issues.Select(static issue => issue.Message)));
        CompositionPlan plan = prepared.Snapshot!.ExactCapability!.CompiledComposition.Plan;
        Assert.Equal(0x100001, plan.OutputInitialization.Capacity);
        Assert.Equal(0x100001, Assert.Single(plan.AddressSpaces, static space => space.AddressSpaceId == "ldc-input").Length);
        // Counterexample: caller-owned memory must not replace the accepted capture.
        ldc[^1] = 0x72;
        CapabilityActionReadinessSnapshot? readiness = await host.AbMergeAuthoring.GetActionReadinessAsync(
            prepared.Snapshot, TestContext.Current.CancellationToken);
        Dictionary<string, string> paths = inputs.ToDictionary(static input => input.SlotId,
            static input => input.SelectedPathHint, StringComparer.Ordinal);
        CompositionRunResult preview = await host.CompositionExecution.ExecuteAsync(new AcceptedCompositionExecutionRequest(
            prepared.Snapshot, paths, build: false, actionReadiness: readiness),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);
        Assert.True(preview.Succeeded, CompositionRunReportJson.Serialize(preview));
        string output = workspace.PathFor("output.bin");
        CompositionRunResult build = await host.CompositionExecution.ExecuteAsync(new AcceptedCompositionExecutionRequest(
            prepared.Snapshot, paths, build: true, outputPath: output, actionReadiness: readiness),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken);
        Assert.True(build.Succeeded, CompositionRunReportJson.Serialize(build));
        byte[] actual = File.ReadAllBytes(output);
        Assert.Equal(preview.OutputBytes.ToArray(), actual);
        Assert.Equal(0x100001, actual.Length);
        Assert.Equal((byte)0x71, actual[^1]);
    }
}
