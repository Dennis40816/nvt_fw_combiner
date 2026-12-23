// Copyright (c) 2026. All rights reserved.

using System.Buffers.Binary;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class AbMergeRuntimeAdmissionTests
{
    /// <summary>The actual AB host finishes main and A independently in bundle and loose modes, before their destination checks.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task AbFooterFinishesEachPublishedFlashCode(bool bundle, bool enabled)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        CompositionHostServices host = await CompositionTestHost.CreateLoadedHostAsync();
        Dictionary<string, string> paths = WriteInputs(workspace);
        CompiledAuthoringSessionPreparation prepared = await AbMergeTestSupport.PrepareAsync(host, "NT51929", paths,
            TestContext.Current.CancellationToken);
        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        ActiveSessionSnapshot session = prepared.Snapshot!;
        CapabilityActionReadinessSnapshot? readiness = await host.AbMergeAuthoring.GetActionReadinessAsync(session, TestContext.Current.CancellationToken);
        CompositionRunResult off = Assert.IsType<CompositionRunResult>(await host.CompositionExecution.ExecuteAsync(new(session, new RunDestination.Preview(), actionReadiness: readiness), new(),
            TestContext.Current.CancellationToken));
        Assert.True(off.Succeeded, CompositionExecutionTestSupport.FormatIssues(off.Report.Issues));
        CompositionOutputBundleIntent? intent = null;
        if (bundle)
        {
            CompositionOutputBundleProposal proposal = (await host.CompositionOutputNaming.PrepareBundleProposalAsync(session, TestContext.Current.CancellationToken)).Proposal!;
            intent = proposal.CreateIntent(workspace.Root, "bundle", CompiledAdditionalDelivery.AbAFlashCodeKind,
                "main.bin", "aside.bin", enabled ? new VendorFooterDefinition(0, "checksum32", "INX") : null);
            Assert.Equal(enabled ? "main_INX.bin" : "main.bin", intent.OutputFileName);
            Assert.Equal(enabled ? "aside_INX.bin" : "aside.bin", intent.AdditionalDelivery!.FileName);
        }
        AcceptedCompositionExecutionRequest request = new(session, intent is not null ? new RunDestination.Bundle(intent)
            : new RunDestination.Loose(OutputTarget.FromPath(workspace.PathFor("output/main.bin")),
                OutputTarget.FromPath(workspace.PathFor("output/aside.bin"))),
            actionReadiness: readiness)
        { FooterIntent = enabled ? new VendorFooterIntent("inx", "inx-footer", "checksum32") : null };
        CompositionRunResult result = Assert.IsType<CompositionRunResult>(await host.CompositionExecution.ExecuteAsync(request, new(), TestContext.Current.CancellationToken));
        Assert.True(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Report.Issues));
        byte[] main = File.ReadAllBytes(result.CommittedOutputId!);
        CompositionDeliveryArtifact a = Assert.Single(result.DeliveryArtifacts,
            static file => file.Role == "additional-delivery");
        CompositionDeliveryArtifact tpFirmware = Assert.Single(result.DeliveryArtifacts,
            static file => file.Role == "intermediate");
        Assert.All(result.DeliveryArtifacts.Where(file => file != a && file != tpFirmware),
            static file => Assert.Equal("source", file.Role));
        if (!bundle)
        {
            Assert.Equal([tpFirmware, a], result.DeliveryArtifacts);
        }
        byte[] aside = File.ReadAllBytes(a.OutputPath);
        int aLength = checked((int)Assert.Single(result.Report.DeliveryArtifacts!).SourceRange.Length);
        Assert.Equal(off.OutputBytes.ToArray(), main[..off.OutputBytes.Length]);
        Assert.Equal(AFlashCodeByteOracle.Create(off.OutputBytes.ToArray()), aside[..aLength]);
        Assert.Equal(off.OutputBytes.Length + (enabled ? 16 : 0), main.Length);
        Assert.Equal(aLength + (enabled ? 16 : 0), aside.Length);
        Assert.Equal(CanonicalSha256.Compute(main), result.Report.Output.Sha256);
        Assert.Equal(CanonicalSha256.Compute(aside), a.Sha256);
        if (enabled)
        {
            Assert.Equal(main.AsSpan(main.Length - 16, 7).ToArray(), aside.AsSpan(aside.Length - 16, 7).ToArray());
            AssertChecksumFooter(main);
            AssertChecksumFooter(aside);
        }
    }

    private static void AssertChecksumFooter(byte[] image)
    {
        uint sum = 0;
        foreach (byte value in image.AsSpan(0, image.Length - 16)) { sum = unchecked(sum + value); }
        Assert.Equal(unchecked(0u - sum), BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(image.Length - 8, 4)));
        Assert.Equal(new byte[4], image[^4..]);
    }
}
