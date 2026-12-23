// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>A Merge input footer is proposed to the output dialog only; the CLI and the execution owner never inherit it.</summary>
public sealed class MergeOutputFooterProposalTests
{
    private static readonly VendorFooterIntent Checksum = new("inx", "inx-footer", "checksum32");

    /// <summary>DP decides, TP decides only without a DP footer, and a method other than 0x0 proposes nothing.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge, "", "", false)]
    [InlineData(ExperienceIds.StandardMerge, "checksum32", "", true)]
    [InlineData(ExperienceIds.StandardMerge, "", "checksum32", true)]
    [InlineData(ExperienceIds.StandardMerge, "checksum32", "sha256", true)]
    [InlineData(ExperienceIds.StandardMerge, "sha256", "checksum32", false)]
    [InlineData(ExperienceIds.StandardMerge, "", "sha256", false)]
    [InlineData(ExperienceIds.AbMerge, "", "", false)]
    [InlineData(ExperienceIds.AbMerge, "checksum32", "", true)]
    [InlineData(ExperienceIds.AbMerge, "", "checksum32", true)]
    [InlineData(ExperienceIds.AbMerge, "sha256", "checksum32", false)]
    public async Task DialogProposesTheDecidingFooterAndTheCliAddsNone(string workflow, string dp, string tp, bool proposed)
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        bool ab = workflow == ExperienceIds.AbMerge;
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase(workflow, ab ? "nt51929-ab-t05-d06" : "nt51929-gen-flash");
        string Input(string artifactId, string method)
        {
            byte[] payload = File.ReadAllBytes(CliGoldenByteEvidence.ArtifactPath(goldenCase, artifactId));
            return workspace.Write(artifactId + ".bin", method switch
            {
                "" => payload,
                "checksum32" => ChecksumFooter.AppendTo(payload),
                _ => [.. payload, .. VendorFooterBuilder.Build(payload, 4, method, new DateTime(2026, 12, 11, 15, 30, 0)).Bytes],
            });
        }

        string[] inputs = ab
            ? ["--dp-ab", Input("dp-ab-input", dp), "--tp-a", Input("tp-a-input", tp), "--tp-b", Input("tp-b-input", tp), "--loose-files"]
            : ["--dp", Input("dp-input", dp), "--tp", Input("tp-input", tp)];
        CompositionHostServices host = await CompositionTestHost.CreateLoadedHostAsync();
        CliChoiceRecordingExecution recording = new(host.CompositionExecution);
        CliRunResult run = await CliTestHarness.RunAsync(host, workflow,
            ["build", "--profile", "NT51929", .. inputs, "--output", workspace.PathFor("out.bin")],
            TestContext.Current.CancellationToken, recording);

        Assert.True(run.ExitCode == 0, run.Error);
        AcceptedCompositionExecutionRequest request = Assert.Single(recording.Requests);
        Assert.Null(request.FooterIntent);
        Assert.False(request.DisableFooter);
        Assert.Null(request.AcceptedSession.ReferenceFooter);
        byte[] golden = File.ReadAllBytes(workspace.PathFor("out.bin"));
        CliGoldenByteEvidence.EqualGolden(goldenCase, golden);

        IVendorOptionsSession options = host.CreateVendorOptionsSession(request.AcceptedSession);
        Assert.Equal(proposed ? Checksum : null, options.BaseFooter);
        Assert.Equal(proposed ? Checksum : null, options.EffectiveFooter);
        Assert.Equal(golden.Length + (proposed ? 16 : 0), options.OutputLength);
        Assert.Equal(proposed ? "out_INX.bin" : "out.bin", options.ResolveOutputFileName("out.bin"));
        options.DisableFooter = true;
        Assert.Null(options.EffectiveFooter);
        Assert.Equal(golden.Length, options.OutputLength);
        Assert.Equal("out.bin", options.ResolveOutputFileName("out.bin"));
        // The next proposal starts from the inputs again; the choice above is not remembered.
        Assert.Equal(proposed ? Checksum : null, host.CreateVendorOptionsSession(request.AcceptedSession).EffectiveFooter);
    }

    /// <summary>A footer on the DP input proposes nothing on a route that declares no vendor.</summary>
    /// <remarks>Every shipped Merge route declares INX, so the accepted session is restated on an undeclared route.</remarks>
    [Fact]
    public async Task RouteWithoutADeclaredVendorProposesNothing()
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase("standard-merge", "nt51929-gen-flash");
        byte[] dp = File.ReadAllBytes(CliGoldenByteEvidence.ArtifactPath(goldenCase, "dp-input"));
        CompositionHostServices host = await CompositionTestHost.CreateLoadedHostAsync();
        CliChoiceRecordingExecution recording = new(host.CompositionExecution);
        CliRunResult run = await CliTestHarness.RunAsync(host, ExperienceIds.StandardMerge,
            ["build", "--profile", "NT51929", "--dp", workspace.Write("dp.bin", ChecksumFooter.AppendTo(dp)),
                "--tp", CliGoldenByteEvidence.ArtifactPath(goldenCase, "tp-input"), "--output", workspace.PathFor("out.bin")],
            TestContext.Current.CancellationToken, recording);
        Assert.True(run.ExitCode == 0, run.Error);
        ActiveSessionSnapshot accepted = Assert.Single(recording.Requests).AcceptedSession;
        Assert.Equal(Checksum, host.CreateVendorOptionsSession(accepted).BaseFooter);

        ActiveSessionSnapshot undeclared = new(accepted.WorkflowId, accepted.ResolutionToken, accepted.AuthoringRevision,
            "route-without-vendor", accepted.CapabilityFingerprint, accepted.ExecutionAdmitted, accepted.SelectedIc,
            accepted.SelectedIcCount, accepted.SelectedMapVariant, accepted.IcChoices, accepted.IcCountChoices, accepted.Slots,
            accepted.DraftState, accepted.DraftCapabilityFingerprint, accepted.DerivedPublications, accepted.CompilationFingerprint,
            accepted.ExactCapability, accepted.InputSlotStatuses, accepted.InputSelectionReadiness, accepted.MetadataInspection);
        IVendorOptionsSession options = host.CreateVendorOptionsSession(undeclared);
        Assert.Equal(Checksum, undeclared.MergeOutputFooter);
        Assert.Empty(options.Vendors);
        Assert.Null(options.BaseFooter);
        Assert.Null(options.EffectiveFooter);
        Assert.Equal("out.bin", options.ResolveOutputFileName("out.bin"));
    }
}
