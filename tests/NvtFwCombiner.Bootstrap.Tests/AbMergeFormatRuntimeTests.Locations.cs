// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class AbMergeFormatRuntimeTests
{
    /// <summary>Precompile diagnostics retain each real source, and never label the DP input with a TP range.</summary>
    [Theory]
    [InlineData(0, 2, 0x97, 0x97, "firmware-config.chip-count-required", 1, 0x36017)]
    [InlineData(1, 2, 0x97, 0x97, "AB_TP_TOPOLOGY_MISMATCH", 2, 0x36017)]
    [InlineData(2, 2, 0x97, 0x97, "AB_TP_TOPOLOGY_SELECTION_MISMATCH", 2, 0x36017)]
    [InlineData(1, 1, 0x97, 0x84, "AB_FORMAT_MISMATCH", 2, 0x2220C)]
    public async Task PrecompileLocationsBelongToTheirCapturedInputs(
        byte countA, byte countB, byte formatA, byte formatB, string code, int findingCount, long offset)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-blocking-locations");
        CompositionHostServices host = CompositionHostServices.Create(new ExternalProcessorEnvironmentLoader(),
            loadPolicy: null, localStateDirectory: IsolatedLocalState.CreateDirectory(), configurationPath: workspace.PathFor("format.json"));
        byte[] a = CreateTp(formatA, countA);
        byte[] b = CreateTp(formatB, countB);
        string pathA = workspace.Write("a.bin", a);
        string pathB = workspace.Write("b.bin", b);
        string pathDp = workspace.Write("dp.bin", new byte[0x80000]);
        FirmwareInspectionBatchResult batch = await host.FirmwareInspectionExperience.InspectFirmwareBatchAsync("NT51950",
            [new("a", pathA, AbMergeAddressSpaceId: "tp-a-input", AbMergeTopologyToken: "single"),
                new("b", pathB, AbMergeAddressSpaceId: "tp-b-input", AbMergeTopologyToken: "single"),
                new("dp", pathDp, AbMergeAddressSpaceId: "dp-ab-input", AbMergeTopologyToken: "single")],
            TestContext.Current.CancellationToken);
        Assert.Equal(code, batch.InspectionsById["a"].AuthoringCompilationIssues[0].Code);
        Assert.Null(batch.InspectionsById["a"].InputSlotStatus!.CompilationFingerprint);
        CompiledInputArtifactInspectionFinding[] findings = [.. batch.InspectionsById.Values.SelectMany(
            static snapshot => snapshot.InputSlotStatus!.InspectionFindings)];
        Assert.Equal(findingCount, findings.Length);
        Assert.All(findings, finding => Assert.Equal(new ByteRange(offset, 1), finding.ToLocation().SourceRange));
        Assert.Equal("tp-a-input", findings[0].ToLocation().AddressSpaceId);
        Assert.Equal(findingCount == 1 ? "tp-a-input" : "tp-b-input", findings[^1].ToLocation().AddressSpaceId);
        Assert.Empty(batch.InspectionsById["dp"].InputSlotStatus!.InspectionFindings);
        Assert.Equal(a, batch.InspectionsById["a"].Capture!.Bytes.ToArray());
        Assert.Equal(b, batch.InspectionsById["b"].Capture!.Bytes.ToArray());
        Assert.Equal(batch.InspectionsById["a"].FileStamp, batch.InspectionsById["a"].Capture!.FileStamp);
        Assert.All(batch.InspectionsById.Values, static snapshot =>
        {
            Assert.True(snapshot.InputSlotStatus!.Readiness == ResolvedChildReadiness.Blocked);
            Assert.False(snapshot.InputSlotStatus.CanSelect);
            Assert.Null(snapshot.InputSlotStatus.AcceptedBytes);
        });
    }
}
