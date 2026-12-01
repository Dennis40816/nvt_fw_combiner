// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Mandatory intermediate processor failure leaves the entire output delivery unpublished.</summary>
public sealed partial class AbMergeFormatRuntimeTests
{
    /// <summary>An intermediate execution failure is typed and occurs before any output writer is prepared.</summary>
    [Fact]
    public async Task IntermediateProcessorFailureLeavesNoOutputAsync()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-intermediate-processor-failure");
        CompositionHostServices host = BootstrapTestHost.Services;
        Dictionary<string, string> paths = new(StringComparer.Ordinal)
        {
            [CompositionAddressSpaceIds.DpAbInput] = workspace.Write("inputs/dp.bin", new byte[0x80000]),
            [CompositionAddressSpaceIds.TpAInput] = workspace.Write("inputs/a.bin", CreateTp(0x84, 1)),
            [CompositionAddressSpaceIds.TpBInput] = workspace.Write("inputs/b.bin", CreateTp(0x84, 1)),
        };
        TopologySelection? topology = host.Compiler.ResolveAbMergeTopologySelection("NT51950", "single");
        CompiledAuthoringSessionPreparation prepared = await AbMergeTestSupport.PrepareAsync(host,
            "NT51950", paths, TestContext.Current.CancellationToken, topology);
        Assert.True(prepared.Succeeded);
        CapabilityActionReadinessSnapshot? readiness = await host.AbMergeAuthoring.GetActionReadinessAsync(
            prepared.Snapshot!, TestContext.Current.CancellationToken);
        ICompositionExecution execution = CompositionExecutionTestSupport.Create(new CanonicalTestContext(host), () =>
        {
            ExternalProcessorEnvironmentLease lease = host.ExternalEnvironment.AcquireCurrent();
            return new CompositionExternalProcessorLease(lease.Generation, new FailedFormatProcessor());
        }, host.ExternalEnvironment.IsCurrent);

        CompositionPreRunRefusalException refusal = await Assert.ThrowsAsync<CompositionPreRunRefusalException>(() =>
            execution.ExecuteAsync(new AcceptedCompositionExecutionRequest(prepared.Snapshot!, paths, true,
                outputPath: workspace.PathFor("output/normal.bin"), actionReadiness: readiness),
                new CompositionRunProgressFeed(), TestContext.Current.CancellationToken).AsTask());

        Assert.Contains(refusal.Issues, static issue => issue.Code == "ab-merge.intermediate.execution-failed");
        Assert.Contains(refusal.Issues, static issue => issue.Code == "TEST_FORMAT_PROCESSOR_FAILED");
        Assert.False(Directory.Exists(workspace.PathFor("output")));
    }
}
