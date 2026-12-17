// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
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
        byte[] a = CreateTp(formatA, countA);
        byte[] b = CreateTp(formatB, countB);
        FirmwareInspectionBatchResult batch = await InspectPrecompileInputsAsync(workspace, a, b);
        Assert.Equal(code, batch.InspectionsById["a"].AuthoringCompilationIssues[0].Code);
        Assert.Null(batch.InspectionsById["a"].InputSlotStatus!.CompilationFingerprint);
        CompiledInputArtifactInspectionFinding[] aFindings = [.. batch.InspectionsById["a"].InputSlotStatus!.InspectionFindings];
        CompiledInputArtifactInspectionFinding[] bFindings = [.. batch.InspectionsById["b"].InputSlotStatus!.InspectionFindings];
        Assert.Equal(aFindings, batch.InspectionsById["a"].AuthoringCompilationFindings);
        Assert.Equal(bFindings, batch.InspectionsById["b"].AuthoringCompilationFindings);
        Assert.Equal(findingCount, aFindings.Length + bFindings.Length);
        CompiledInputArtifactInspectionFinding aFinding = Assert.Single(aFindings);
        Assert.Equal("tp-a-input", aFinding.ToLocation().AddressSpaceId);
        Assert.Equal("tp-a-input", aFinding.ToLocation().SlotId);
        Assert.Equal(new ByteRange(offset, 1), aFinding.ToLocation().SourceRange);
        if (findingCount == 1)
        {
            Assert.Empty(bFindings);
        }
        else
        {
            CompiledInputArtifactInspectionFinding bFinding = Assert.Single(bFindings);
            Assert.Equal("tp-b-input", bFinding.ToLocation().AddressSpaceId);
            Assert.Equal("tp-b-input", bFinding.ToLocation().SlotId);
            Assert.Equal(new ByteRange(offset, 1), bFinding.ToLocation().SourceRange);
        }
        Assert.Empty(batch.InspectionsById["dp"].InputSlotStatus!.InspectionFindings);
        Assert.Equal(a, batch.InspectionsById["a"].Capture!.Bytes.ToArray());
        Assert.Equal(b, batch.InspectionsById["b"].Capture!.Bytes.ToArray());
        Assert.Equal(batch.InspectionsById["a"].FileStamp, batch.InspectionsById["a"].Capture!.FileStamp);
        Assert.All(batch.InspectionsById.Values, static snapshot =>
        {
            Assert.Equal(ResolvedChildReadiness.Blocked, snapshot.InputSlotStatus!.Readiness);
            Assert.False(snapshot.InputSlotStatus.CanSelect);
            Assert.Null(snapshot.InputSlotStatus.AcceptedBytes);
        });
    }
}
