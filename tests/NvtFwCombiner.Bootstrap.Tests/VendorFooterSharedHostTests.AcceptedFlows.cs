// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class VendorFooterSharedHostTests
{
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
        CompositionRunResult off = Assert.IsType<CompositionRunResult>(await host.CompositionExecution.ExecuteAsync(new(accepted, new RunDestination.Preview(), actionReadiness: readiness), new(),
            TestContext.Current.CancellationToken));
        CompositionRunResult on = Assert.IsType<CompositionRunResult>(await host.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(accepted, new RunDestination.Preview(), actionReadiness: readiness)
            { FooterIntent = new VendorFooterIntent("inx", "inx-footer", "checksum32") }, new(), TestContext.Current.CancellationToken));
        Assert.True(off.Succeeded, CompositionExecutionTestSupport.FormatIssues(off.Report.Issues));
        Assert.True(on.Succeeded, CompositionExecutionTestSupport.FormatIssues(on.Report.Issues));
        GoldenAssert.AssertEqualsGolden(off.OutputBytes.ToArray(), on.OutputBytes[..off.OutputBytes.Length].ToArray());
        Assert.Equal(off.OutputBytes.Length + 16, on.OutputBytes.Length);
        Assert.Equal(off.Report.CompilationFingerprint, on.Report.CompilationFingerprint);
        GoldenAssert.AssertEqualsGolden(off.InspectionSnapshot!.ReferenceBytes.ToArray(), on.InspectionSnapshot!.ReferenceBytes.ToArray());
        GoldenAssert.AssertEqualsGolden(off.OutputBytes.ToArray(), on.InspectionSnapshot.OutputBytes.ToArray());
        foreach (KeyValuePair<string, string> pair in paths) { GoldenAssert.AssertEqualsGolden(bytes[pair.Key], File.ReadAllBytes(pair.Value)); }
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
        CompositionRunResult off = Assert.IsType<CompositionRunResult>(await host.CompositionExecution.ExecuteAsync(
            new(accepted, new RunDestination.Preview(), actionReadiness: preparation.Readiness), new(), TestContext.Current.CancellationToken));
        CompositionRunResult on = Assert.IsType<CompositionRunResult>(await host.CompositionExecution.ExecuteAsync(
            new AcceptedCompositionExecutionRequest(accepted, new RunDestination.Preview(), actionReadiness: preparation.Readiness)
            { FooterIntent = new VendorFooterIntent("inx", "inx-footer", "checksum32") }, new(), TestContext.Current.CancellationToken));
        byte[] expected = new byte[16];
        Array.Fill(expected, (byte)0xFF);
        source.CopyTo(expected, 3);
        Assert.True(off.Succeeded, CompositionExecutionTestSupport.FormatIssues(off.Report.Issues));
        Assert.True(on.Succeeded, CompositionExecutionTestSupport.FormatIssues(on.Report.Issues));
        GoldenAssert.AssertEqualsGolden(expected, off.OutputBytes.ToArray());
        GoldenAssert.AssertEqualsGolden(expected, on.OutputBytes[..16].ToArray());
        Assert.Equal(32, on.OutputBytes.Length);
        Assert.Equal(off.Report.CompilationFingerprint, on.Report.CompilationFingerprint);
        Assert.Equal("INX.bin", on.Report.Output.FileName[^7..]);
    }
}
