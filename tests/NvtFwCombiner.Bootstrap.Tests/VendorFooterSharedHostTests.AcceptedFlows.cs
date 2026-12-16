// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class VendorFooterSharedHostTests
{
    /// <summary>NT51929 CtrlRAM accepts the payload but refuses the same FlashCode with its declared INX footer.</summary>
    [Fact]
    public async Task Nt51929CtrlRamReplaceRefusesFlashCodeWithDeclaredInxFooter()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        byte[] dp = new byte[0x6000];
        dp[0] = 0x11;
        byte[] tp = new byte[0x40000];
        tp[0x7000] = 0x22;
        NvtEndFlagTestData.WriteBackup(tp, 0x2EFFC);
        tp[0x2E000 + FirmwareConfigLayout.CommonFwMajorVersionOffset] = 2;
        FooterFixture fixture = CreateFooterFixture(workspace, 0x40000, "nt51929-standard-merge-256k", false,
            icId: "NT51929", goldenInputs: new Dictionary<string, byte[]> { ["dp-input"] = dp, ["tp-input"] = tp });
        CompositionRunResult merged = await BuildAsync(fixture, workspace, Bind(fixture));
        Assert.True(merged.Succeeded, CompositionExecutionTestSupport.FormatIssues(merged.Report.Issues));
        Assert.Equal(0x40010, merged.OutputBytes.Length);
        Assert.Equal(CompositionOperationKind.AppendVendorFooter, merged.Report.Mutations[^1].Kind);
        Assert.Equal(new ByteRange(0x40000, 16), merged.Report.Mutations[^1].TargetRange);

        CompositionHostServices host = await CompositionTestHost.CreateLoadedHostAsync();
        byte[] nf = new byte[0x1F90];
        nf[0] = 0xA5;
        Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = merged.OutputBytes[..0x40000].ToArray(),
            ["replace-ctrlram-nf"] = nf,
        };
        Dictionary<string, string> paths = CompositionExecutionTestSupport.WriteInputFiles(workspace, inputs);
        CtrlRamAuthoringSessionPreparation plain = host.CtrlRamAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace), "NT51929", "single", paths, inputs);
        Assert.True(plain.Succeeded, CompositionExecutionTestSupport.FormatIssues(plain.Issues));

        inputs[CompositionSlotIds.ReplaceBase] = merged.OutputBytes.ToArray();
        paths[CompositionSlotIds.ReplaceBase] = workspace.Write("flashcode_INX.bin", inputs[CompositionSlotIds.ReplaceBase]);
        CtrlRamAuthoringSessionPreparation refused = host.CtrlRamAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace), "NT51929", "single", paths, inputs);

        Assert.False(refused.Succeeded);
        Assert.Null(refused.AcceptedSession);
        CompositionIssue issue = Assert.Single(refused.Issues);
        Assert.Equal("input.reference.unrecognized", issue.Code);
        Assert.Equal(CompositionSlotIds.ReplaceBase, issue.OperationId);
        Assert.Equal(CompositionIssueSeverity.Error, issue.Severity);
    }

    /// <summary>A real full-flash CtrlRAM Replace keeps its reference and accepted processor/mapping plan.</summary>
    [Fact]
    public async Task AcceptedCtrlRamReplaceKeepsCompletePayloadAndImmutableReference()
    {
        CompositionHostServices host = await CompositionTestHost.CreateLoadedHostAsync();
        JsonElement fixture = CanonicalGoldenTestData.LoadDirectEvidenceCase("ctrlram-replace", "nt51927-3chip-self-20260705");
        Dictionary<string, string> paths = fixture.GetProperty("artifacts").EnumerateArray().ToDictionary(
            artifact => artifact.GetProperty("slotId").GetString()!, CanonicalGoldenTestData.ArtifactPath);
        Dictionary<string, byte[]> bytes = paths.ToDictionary(static pair => pair.Key, static pair => File.ReadAllBytes(pair.Value));
        CtrlRamAuthoringSessionPreparation prepared = host.CtrlRamAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace), "NT51927", "3", paths, bytes);
        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        ActiveSessionSnapshot accepted = prepared.AcceptedSession!;
        CapabilityActionReadinessSnapshot? readiness = await host.CtrlRamAuthoring.GetActionReadinessAsync("NT51927", "3", paths, accepted, TestContext.Current.CancellationToken);
        CompositionRunResult off = await host.CompositionExecution.ExecuteAsync(new(accepted, false, actionReadiness: readiness), new(),
            TestContext.Current.CancellationToken);
        CompositionRunResult on = await host.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(accepted, false, actionReadiness: readiness)
            { FooterIntent = new VendorFooterIntent("inx", "inx-footer", "checksum32") }, new(), TestContext.Current.CancellationToken);
        Assert.True(off.Succeeded, CompositionExecutionTestSupport.FormatIssues(off.Report.Issues));
        Assert.True(on.Succeeded, CompositionExecutionTestSupport.FormatIssues(on.Report.Issues));
        Assert.Equal(off.OutputBytes.ToArray(), on.OutputBytes[..off.OutputBytes.Length].ToArray());
        Assert.Equal(off.OutputBytes.Length + 16, on.OutputBytes.Length);
        Assert.Equal(off.Report.CompilationFingerprint, on.Report.CompilationFingerprint);
        Assert.Equal(off.InspectionSnapshot!.ReferenceBytes.ToArray(), on.InspectionSnapshot!.ReferenceBytes.ToArray());
        Assert.Equal(off.OutputBytes.ToArray(), on.InspectionSnapshot.OutputBytes.ToArray());
        foreach (KeyValuePair<string, string> pair in paths) { Assert.Equal(bytes[pair.Key], File.ReadAllBytes(pair.Value)); }
    }

    /// <summary>General Merge retains its accepted mapping, initializer and payload when the finishing intent is enabled.</summary>
    [Fact]
    public async Task AcceptedGeneralMergeUsesSharedFinishingWithoutRecompilingMappings()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        CompositionHostServices host = await CompositionTestHost.CreateLoadedHostAsync();
        byte[] source = [1, 2, 3, 4];
        string path = workspace.Write("source.bin", source);
        GeneralMappingDraftState mappings = new([
            new GeneralMappingDraftRow("copy", ExplicitMappingOperationKind.CopyRange, GeneralMappingSource.File(path),
                new ByteRange(0, 4), CompositionAddressSpaceIds.OutputImage, new ByteRange(3, 4),
                OverlapPolicy.Reject, 1, "Accepted General mapping.")]);
        GeneralAuthoringSessionPreparation preparation = await host.GeneralAuthoring.PrepareMergeSessionAsync(
            new AuthoringSessionState(ExperienceIds.GeneralMerge), "NT51926",
            new GeneralMergeDraftState(new GeneralMergeOutputInitializer(16), mappings), TestContext.Current.CancellationToken);
        Assert.True(preparation.Succeeded, CompositionExecutionTestSupport.FormatIssues(preparation.Issues));
        ActiveSessionSnapshot accepted = preparation.AcceptedSession!;
        CompositionRunResult off = await host.CompositionExecution.ExecuteAsync(
            new(accepted, false, actionReadiness: preparation.Readiness), new(), TestContext.Current.CancellationToken);
        CompositionRunResult on = await host.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(accepted, false, actionReadiness: preparation.Readiness)
            { FooterIntent = new VendorFooterIntent("inx", "inx-footer", "checksum32") }, new(), TestContext.Current.CancellationToken);
        byte[] expected = new byte[16];
        source.CopyTo(expected, 3);
        Assert.True(off.Succeeded, CompositionExecutionTestSupport.FormatIssues(off.Report.Issues));
        Assert.True(on.Succeeded, CompositionExecutionTestSupport.FormatIssues(on.Report.Issues));
        Assert.Equal(expected, off.OutputBytes.ToArray());
        Assert.Equal(expected, on.OutputBytes[..16].ToArray());
        Assert.Equal(32, on.OutputBytes.Length);
        Assert.Equal(off.Report.CompilationFingerprint, on.Report.CompilationFingerprint);
        Assert.Equal("INX.bin", on.Report.Output.FileName[^7..]);
    }
}
