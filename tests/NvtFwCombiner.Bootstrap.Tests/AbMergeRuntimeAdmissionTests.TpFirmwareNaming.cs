// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Bootstrap.Tests.IcFiles;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Profile-owned TP-firmware names share the FlashCode's accepted tokens and instant.</summary>
public sealed partial class AbMergeRuntimeAdmissionTests
{
    /// <summary>Every IC and topology retains its own IC number and known or unknown TP versions.</summary>
    [Theory]
    [InlineData("NT51919", null, 1, 0x80000, "T8203")]
    [InlineData("NT51929", null, 1, 0x80000, "T8203")]
    [InlineData("NT51932", null, 1, 0x80000, "T8203")]
    [InlineData("NT51950", "single", 1, 0x80000, "T8201")]
    [InlineData("NT51950", "cascade", 2, 0x100000, "T8201")]
    [InlineData("NT51951", null, 1, 0x100000, "T8201")]
    public async Task TpFirmwareNamesSharePrimaryTokensAndOneLocalInstantAsync(
        string icId, string? topologyToken, byte count, int dpLength, string tpBVersion)
    {
        ArgumentNullException.ThrowIfNull(icId);
        ArgumentNullException.ThrowIfNull(tpBVersion);
        using TempWorkspace workspace = TempWorkspace.Create("ab-tpfw-naming");
        CompositionHostServices host = await CreateFormatTestHostAsync(workspace);
        Dictionary<string, string> paths = icId is "NT51950" or "NT51951"
            ? WriteNt51950Inputs(workspace, count, count) : WriteInputs(workspace);
        paths[CompositionAddressSpaceIds.DpAbInput] = workspace.Write("inputs/dp-ab.bin", new byte[dpLength]);
        TopologySelection? topology = host.Compiler.ResolveAbMergeTopologySelection(icId, topologyToken);
        CompiledAuthoringSessionPreparation prepared = await AbMergeTestSupport.PrepareAsync(host, icId, paths,
            TestContext.Current.CancellationToken, topology);
        Assert.True(prepared.Succeeded);
        ActiveSessionSnapshot session = prepared.Snapshot!;
        CapabilityActionReadinessSnapshot? readiness = await host.AbMergeAuthoring.GetActionReadinessAsync(
            session, TestContext.Current.CancellationToken);
        DateTimeOffset instant = new(2026, 12, 8, 16, 0, 0, TimeSpan.Zero);
        TimeZoneInfo zone = TimeZoneInfo.CreateCustomTimeZone("ab-naming", TimeSpan.FromHours(8), "AB", "AB");
        FakeClock clock = new([instant, instant, instant, .. Enumerable.Repeat(instant.AddDays(1), 32)], zone);

        (CompositionOutputBundleProposal proposal, CompositionRunResult result, _) =
            await IcRuleRouteComparisonTests.PrepareAndExecuteNamingProposalHostAsync(
                host, session, paths, readiness, clock, workspace, "output");

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        OutputNamingSummary primary = Assert.IsType<OutputNamingSummary>(result.Report.OutputNaming);
        Assert.Equal(instant, primary.ResolvedAtUtc);
        Assert.Equal(proposal.ResolvedAtUtc, primary.ResolvedAtUtc);
        Assert.Equal("run-date-local", primary.DateSource);
        Assert.Equal("20261209", Assert.Single(primary.Tokens, static token => token.TokenId == "date").Value);
        CompositionOutputBundleDeliverySummary bundle = Assert.IsType<CompositionOutputBundleDeliverySummary>(result.Report.BundleDelivery);
        CompositionOutputBundleDeliveredArtifactSummary intermediate = Assert.Single(bundle.Artifacts, static artifact => artifact.Role == "intermediate");
        Assert.Equal($"{icId}_TPFW_A_T8100_B_{tpBVersion}_20261209.bin", intermediate.DeliveredFileName);
        Assert.Equal(proposal.TpFirmwareFileName, intermediate.DeliveredFileName);
        Assert.True(File.Exists(Path.Combine(bundle.ResolvedDirectory, proposal.TpFirmwareFileName!)));
        Assert.Contains("T8100", result.OutputFileName, StringComparison.Ordinal);
        Assert.Contains(tpBVersion, result.OutputFileName, StringComparison.Ordinal);

        AbMergeAuthoringExperience authoring = Assert.IsType<AbMergeAuthoringExperience>(host.AbMergeAuthoring);
        _ = authoring.CompileIntermediateCapability(session, out CompiledOutputNamingRequirement? naming);
        CompiledOutputNamingRequirement declaration = Assert.IsType<CompiledOutputNamingRequirement>(naming);
        Assert.Equal(CompiledOutputArtifactType.TpFirmware, declaration.OutputArtifactType);
        CompiledComposition composition = session.ExactCapability!.CompiledComposition;
        InputArtifactBinding[] bindings = [.. paths.Select(pair =>
            AcceptedSessionExecutionInputs.CreateCompiledBinding(composition, pair.Key, pair.Value))];
        CompositionRunRequest unknownRequest = new("unknown-naming", composition,
            bindings, CompiledOutputNamingRequirement.AbCodeV1Template, abMergeTopologySelection: topology,
            resolvedCapability: session.ExactCapability);
        OutputNameResolution unknown = CompiledOutputNameResolver.Resolve(unknownRequest,
            new Dictionary<string, byte[]>(StringComparer.Ordinal), [], instant, runDateLocal: instant.ToOffset(TimeSpan.FromHours(8)));
        string unknownName = CompiledOutputNameResolver.ResolveAbTpFirmwareFileName(declaration, unknown.Summary!);
        Assert.Equal($"{icId}_TPFW_A_Txxxx_B_Txxxx_20261209.bin", unknownName);
    }
}
