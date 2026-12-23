// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Files;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Default intermediate delivery through the shared Application use case.</summary>
public sealed partial class AbMergeRuntimeAdmissionTests
{
    /// <summary>The intermediate matches the complete explicit Dummy output for identical accepted TP inputs.</summary>
    [Theory]
    [InlineData("NT51919")]
    [InlineData("NT51929")]
    [InlineData("NT51932")]
    public async Task NormalBuildSavesByteIdenticalDummyIntermediateAsync(string icId)
    {
        using var workspace = TempWorkspace.Create("ab-intermediate-bytes");
        Dictionary<string, string> paths = WriteInputs(workspace);
        CompositionRunResult dummy = await PreviewDummyIntermediateAsync(icId, paths);
        CompositionRunResult normal = await AbMergeTestSupport.RunAsync(BootstrapTestHost.Services,
            icId, paths, true, TestContext.Current.CancellationToken, outputPath: workspace.PathFor("output/normal.bin"));

        Assert.True(normal.Succeeded, CompositionRunReportJson.Serialize(normal));
        CompositionOutputBundleDeliverySummary manifest = Assert.IsType<CompositionOutputBundleDeliverySummary>(normal.Report.BundleDelivery);
        CompositionOutputBundleDeliveredArtifactSummary intermediate = Assert.Single(manifest.Artifacts, static artifact => artifact.Role == "intermediate");
        ReadOnlyMemory<byte> written = await new FileArtifactReader([workspace.Root]).ReadAsync(
            Path.Combine(manifest.ResolvedDirectory, intermediate.DeliveredFileName), TestContext.Current.CancellationToken);
        Assert.Equal(dummy.OutputBytes.ToArray(), written.ToArray());
        Assert.Equal(dummy.OutputSize, intermediate.Size);
        Assert.Equal(dummy.OutputSha256, intermediate.Sha256);
        Assert.Equal(ExpectedTpFirmwareName(icId, dummy), intermediate.DeliveredFileName);
        Assert.Equal("normal.bin", normal.OutputFileName);
        Assert.Equal(2, Directory.EnumerateFiles(manifest.ResolvedDirectory).Count());
        using JsonDocument report = JsonDocument.Parse(CompositionRunReportJson.Serialize(normal));
        JsonElement recorded = Assert.Single(report.RootElement.GetProperty("BundleDelivery").GetProperty("Artifacts").EnumerateArray(),
            static artifact => artifact.GetProperty("Role").GetString() == "intermediate");
        Assert.Equal(intermediate.DeliveredFileName, recorded.GetProperty("DeliveredFileName").GetString());
        Assert.Equal(intermediate.Size, recorded.GetProperty("Size").GetInt64());
        Assert.Equal(intermediate.Sha256, recorded.GetProperty("Sha256").GetString());
    }

    /// <summary>Explicit Dummy mode already is the intermediate and commits exactly one file.</summary>
    [Fact]
    public async Task ExplicitDummyBuildCommitsOnlyOneFileAsync()
    {
        using var workspace = TempWorkspace.Create("ab-intermediate-dummy-only");
        Dictionary<string, string> paths = WriteInputs(workspace);
        Dictionary<string, string> tpPaths = paths.Where(static pair => pair.Key != CompositionAddressSpaceIds.DpAbInput)
            .ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal);
        CompiledAuthoringSessionPreparation prepared = await AbMergeTestSupport.PrepareAsync(BootstrapTestHost.Services,
            "NT51929", tpPaths, TestContext.Current.CancellationToken, dpMode: AbMergeDpMode.Dummy);
        Assert.True(prepared.Succeeded);
        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await BootstrapTestHost.Services.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(prepared.Snapshot!, new RunDestination.Loose(OutputTarget.FromPath(workspace.PathFor("output/dummy.bin")))),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        Assert.Null(result.Report.BundleDelivery);
        Assert.Equal(workspace.PathFor("output/dummy.bin"), Assert.Single(Directory.EnumerateFiles(workspace.PathFor("output"))));
    }

    /// <summary>A preexisting intermediate follows the primary's overwrite policy.</summary>
    [Fact]
    public async Task ExistingIntermediateUsesThePrimaryOverwritePolicyAsync()
    {
        using var workspace = TempWorkspace.Create("ab-intermediate-existing");
        Dictionary<string, string> paths = WriteInputs(workspace);
        CompositionRunResult dummy = await PreviewDummyIntermediateAsync("NT51929", paths);
        string primary = workspace.Write("output/normal.bin", [1, 2, 3]);
        string intermediate = workspace.Write("output/" + ExpectedTpFirmwareName("NT51929", dummy), [4, 5, 6]);

        CompositionRunResult result = await AbMergeTestSupport.RunAsync(BootstrapTestHost.Services, "NT51929", paths, true,
            TestContext.Current.CancellationToken, outputPath: primary);

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        Assert.Equal(result.OutputBytes.ToArray(), (await new FileArtifactReader([workspace.Root]).ReadAsync(primary, TestContext.Current.CancellationToken)).ToArray());
        Assert.Equal(dummy.OutputBytes.ToArray(), (await new FileArtifactReader([workspace.Root]).ReadAsync(intermediate, TestContext.Current.CancellationToken)).ToArray());
        Assert.Equal(2, Directory.EnumerateFiles(workspace.PathFor("output")).Count());
    }

    /// <summary>A primary override equal to the canonical intermediate name fails closed.</summary>
    [Fact]
    public async Task PrimaryOverrideCannotAliasIntermediateAsync()
    {
        using var workspace = TempWorkspace.Create("ab-intermediate-name-alias");
        Dictionary<string, string> paths = WriteInputs(workspace);
        CompositionRunResult dummy = await PreviewDummyIntermediateAsync("NT51929", paths);
        string primary = workspace.PathFor("output/" + ExpectedTpFirmwareName("NT51929", dummy));

        CompositionRefusal refusal = await RefuseBuildAsync(paths, primary);

        Assert.Equal("ab-merge.intermediate.path-collision", Assert.Single(refusal.Issues).Code);
        Assert.False(File.Exists(primary));
        Assert.Empty(Directory.EnumerateFiles(workspace.PathFor("output")));
    }

    /// <summary>The future report path participates in intermediate alias protection before either output commits.</summary>
    [Fact]
    public async Task IntermediateCannotAliasReportPathAsync()
    {
        using var workspace = TempWorkspace.Create("ab-intermediate-report-alias");
        Dictionary<string, string> paths = WriteInputs(workspace);
        CompositionRunResult dummy = await PreviewDummyIntermediateAsync("NT51929", paths);
        string primary = workspace.PathFor("output/normal.bin");
        string report = workspace.PathFor("output/" + ExpectedTpFirmwareName("NT51929", dummy));

        CompositionRefusal refusal = await RefuseBuildAsync(paths, primary, report);

        Assert.Equal("ab-merge.intermediate.destination-refused", Assert.Single(refusal.Issues).Code);
        Assert.False(File.Exists(primary));
        Assert.False(File.Exists(report));
    }

    /// <summary>Processor-backed Single, Cascade and selector-free routes retain explicit Dummy byte behavior.</summary>
    [Theory]
    [InlineData("NT51950", "single", (byte)1, 0x80000)]
    [InlineData("NT51950", "cascade", (byte)2, 0x100000)]
    [InlineData("NT51951", null, (byte)1, 0x100000)]
    public async Task ProcessorBackedBuildSavesByteIdenticalIntermediateAsync(string icId, string? token, byte count, int dpLength)
    {
        using var workspace = TempWorkspace.Create("ab-intermediate-processed");
        CompositionHostServices host = await CreateFormatTestHostAsync(workspace);
        Dictionary<string, string> paths = WriteNt51950Inputs(workspace, count, count);
        paths[CompositionAddressSpaceIds.DpAbInput] = workspace.Write("inputs/dp-ab.bin",
            new byte[dpLength]);
        TopologySelection? topology = host.Compiler.ResolveAbMergeTopologySelection(icId, token);
        CompositionRunResult dummy = await PreviewDummyIntermediateAsync(icId, paths, host, topology);
        CompositionRunResult normal = await AbMergeTestSupport.RunAsync(host, icId, paths, true,
            TestContext.Current.CancellationToken, outputPath: workspace.PathFor("output/normal.bin"), topologySelection: topology);

        Assert.True(normal.Succeeded, CompositionRunReportJson.Serialize(normal));
        CompositionOutputBundleDeliverySummary manifest = Assert.IsType<CompositionOutputBundleDeliverySummary>(normal.Report.BundleDelivery);
        CompositionOutputBundleDeliveredArtifactSummary artifact = Assert.Single(manifest.Artifacts, static artifact => artifact.Role == "intermediate");
        ReadOnlyMemory<byte> written = await new FileArtifactReader([workspace.Root]).ReadAsync(
            Path.Combine(manifest.ResolvedDirectory, artifact.DeliveredFileName), TestContext.Current.CancellationToken);
        Assert.Equal(dummy.OutputBytes.ToArray(), written.ToArray());
        Assert.Equal(dummy.OutputSha256, artifact.Sha256);
        Assert.Equal(dummy.OutputSize, artifact.Size);
        Assert.Equal(2, Directory.EnumerateFiles(workspace.PathFor("output")).Count());
    }

    /// <summary>The intermediate shares input identity guards with the normal output.</summary>
    [Fact]
    public async Task IntermediateCannotOverwriteAcceptedTpInputAsync()
    {
        using var workspace = TempWorkspace.Create("ab-intermediate-input-alias");
        Dictionary<string, string> paths = WriteInputs(workspace);
        CompositionRunResult dummy = await PreviewDummyIntermediateAsync("NT51929", paths);
        byte[] tp = CreateTpImage(0x81, 0);
        paths[CompositionAddressSpaceIds.TpAInput] = workspace.Write("output/" + ExpectedTpFirmwareName("NT51929", dummy), tp);
        string primary = workspace.PathFor("output/normal.bin");

        CompositionRefusal refusal = await RefuseBuildAsync(paths, primary);

        Assert.Equal("ab-merge.intermediate.destination-refused", Assert.Single(refusal.Issues).Code);
        Assert.Equal(tp, (await new FileArtifactReader([workspace.Root]).ReadAsync(
            paths[CompositionAddressSpaceIds.TpAInput], TestContext.Current.CancellationToken)).ToArray());
        Assert.False(File.Exists(primary));
    }

    /// <summary>A prepared source bundle includes the mandatory intermediate in its one promoted directory.</summary>
    [Fact]
    public async Task PreparedBundleIncludesRequiredIntermediateAndAllSourcesAsync()
    {
        using var workspace = TempWorkspace.Create("ab-intermediate-bundle");
        Dictionary<string, string> paths = WriteInputs(workspace);
        CompositionRunResult dummy = await PreviewDummyIntermediateAsync("NT51929", paths);
        CompiledAuthoringSessionPreparation prepared = await AbMergeTestSupport.PrepareAsync(BootstrapTestHost.Services,
            "NT51929", paths, TestContext.Current.CancellationToken);
        Assert.True(prepared.Succeeded);
        CompositionOutputBundleProposal proposal = BootstrapTestHost.Services.CompositionOutputNaming.ResolveAcceptedBundleProposal(prepared.Snapshot!).Proposal!;
        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await BootstrapTestHost.Services.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(prepared.Snapshot!, new RunDestination.Bundle(proposal.CreateIntent(workspace.Root, "bundle"))),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        CompositionOutputBundleDeliverySummary manifest = Assert.IsType<CompositionOutputBundleDeliverySummary>(result.Report.BundleDelivery);
        CompositionOutputBundleDeliveredArtifactSummary artifact = Assert.Single(manifest.Artifacts, static artifact => artifact.Role == "intermediate");
        Assert.Equal(["output", "intermediate", "source", "source", "source"], manifest.Artifacts.Select(static entry => entry.Role));
        Assert.Equal(dummy.OutputBytes.ToArray(), (await new FileArtifactReader([workspace.Root]).ReadAsync(
            Path.Combine(manifest.ResolvedDirectory, artifact.DeliveredFileName), TestContext.Current.CancellationToken)).ToArray());
    }

    /// <summary>A future CLI report path cannot replace the intermediate inside a promoted source bundle.</summary>
    [Fact]
    public async Task BundleIntermediateCannotAliasReportPathAsync()
    {
        using var workspace = TempWorkspace.Create("ab-intermediate-bundle-report");
        Dictionary<string, string> paths = WriteInputs(workspace);
        CompositionRunResult dummy = await PreviewDummyIntermediateAsync("NT51929", paths);
        CompiledAuthoringSessionPreparation prepared = await AbMergeTestSupport.PrepareAsync(BootstrapTestHost.Services,
            "NT51929", paths, TestContext.Current.CancellationToken);
        Assert.True(prepared.Succeeded);
        CompositionOutputBundleProposal proposal = BootstrapTestHost.Services.CompositionOutputNaming.ResolveAcceptedBundleProposal(prepared.Snapshot!).Proposal!;
        string report = workspace.PathFor("bundle/" + ExpectedTpFirmwareName("NT51929", dummy));

        CompositionRefusal refusal = Assert.IsType<CompositionRefusal>(await BootstrapTestHost.Services.CompositionExecution.ExecuteAsync(
                new AcceptedCompositionExecutionRequest(prepared.Snapshot!, new RunDestination.Bundle(proposal.CreateIntent(workspace.Root, "bundle")), reportPath: report),
                new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));

        Assert.Equal("ab-merge.intermediate.destination-refused", Assert.Single(refusal.Issues).Code);
        Assert.False(Directory.Exists(workspace.PathFor("bundle")));
        Assert.False(File.Exists(report));
    }

    private static async Task<CompositionRefusal> RefuseBuildAsync(
        Dictionary<string, string> paths, string outputPath, string? reportPath = null)
    {
        CompositionHostServices host = BootstrapTestHost.Services;
        CompiledAuthoringSessionPreparation prepared = await AbMergeTestSupport.PrepareAsync(
            host, "NT51929", paths, TestContext.Current.CancellationToken);
        Assert.True(prepared.Succeeded);
        Application.Capabilities.CapabilityActionReadinessSnapshot? readiness =
            await host.AbMergeAuthoring.GetActionReadinessAsync(prepared.Snapshot!, TestContext.Current.CancellationToken);
        return Assert.IsType<CompositionRefusal>(await host.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(prepared.Snapshot!,
                new RunDestination.Loose(OutputTarget.FromPath(outputPath)), reportPath: reportPath, actionReadiness: readiness),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));
    }

    private static string ExpectedTpFirmwareName(string icId, CompositionRunResult dummy)
    {
        string date = Assert.Single(dummy.Report.OutputNaming!.Tokens, static token => token.TokenId == "date").Value;
        return $"{icId}_TPFW_A_T8100_B_T8203_{date}.bin";
    }

    private static async Task<CompositionRunResult> PreviewDummyIntermediateAsync(string icId, Dictionary<string, string> paths,
        CompositionHostServices? host = null, TopologySelection? topology = null)
    {
        CompositionHostServices services = host ?? BootstrapTestHost.Services;
        Dictionary<string, string> tpPaths = paths.Where(static pair => pair.Key != CompositionAddressSpaceIds.DpAbInput)
            .ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal);
        CompiledAuthoringSessionPreparation prepared = await AbMergeTestSupport.PrepareAsync(services,
            icId, tpPaths, TestContext.Current.CancellationToken, topology, AbMergeDpMode.Dummy);
        Assert.True(prepared.Succeeded);
        Application.Capabilities.CapabilityActionReadinessSnapshot? readiness =
            await services.AbMergeAuthoring.GetActionReadinessAsync(prepared.Snapshot!, TestContext.Current.CancellationToken);
        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await services.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(prepared.Snapshot!, new RunDestination.Preview(), actionReadiness: readiness),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));
        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        return result;
    }
}
