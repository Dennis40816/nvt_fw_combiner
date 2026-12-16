using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>AB Merge runtime admission and byte-preservation coverage.</summary>
public sealed partial class AbMergeRuntimeAdmissionTests
{
    /// <summary>AB Merge retains the replaced B DiffDLM and reference-owned Diff NF bytes.</summary>
    [Fact]
    public async Task AbMergePreservesReplacedTpBDiffDlmAndDiffNfAsync()
    {
        // The declared 950 cascade record has no integrity fields; AB moves it by one bank.
        const int diffStart = 0x33200;
        const int dlmLength = 0x0910;
        const int recordLength = 0x1400;
        const int bBankStart = 0x80000;
        using TempWorkspace workspace = TempWorkspace.Create("ab-replaced-tpb");
        CompositionHostServices host = await CreateFormatTestHostAsync(workspace);
        byte[] reference = new byte[0x37000];
        // Reuse the valid Common FW 2.0.0 FWConfig at the fixed 950-family locations.
        Nt51925CtrlRamCountTests.CreateReference(2, 2, 0x30000)
            .AsSpan(0x2F000, 0x1000).CopyTo(reference.AsSpan(TpBackupStart));
        reference.AsSpan(TpBackupStart, 0x0780).CopyTo(reference.AsSpan(0x22200));
        reference[0x2220C] = 0x84;
        CreatePattern(recordLength, 0x63).CopyTo(reference, diffStart);
        byte[] diff = CreatePattern(recordLength, 0xA7);
        Dictionary<string, string> replacePaths = new(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = workspace.Write("reference.bin", reference),
            ["replace-ctrlram-diff"] = workspace.Write("diff.bin", diff),
        };

        CompositionRunResult replaced = await CtrlRamReplaceTestSupport.RunWithProcessorAsync(
            BootstrapTestHost.Canonical, "NT51950", "cascade", replacePaths,
            build: true, outputPath: workspace.PathFor("replaced-tpb.bin"),
            firmwareVersionEdit: null, externalProcessor: new CanonicalFormalRuntimePassThroughProcessor(),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(replaced.Succeeded, CompositionRunReportJson.Serialize(replaced));
        byte[] tpB = replaced.OutputBytes.ToArray();
        Assert.Equal(diff[..dlmLength], tpB.AsSpan(diffStart, dlmLength).ToArray());
        Assert.Equal(reference.AsSpan(diffStart + dlmLength, recordLength - dlmLength).ToArray(),
            tpB.AsSpan(diffStart + dlmLength, recordLength - dlmLength).ToArray());
        Dictionary<string, string> abPaths = new(StringComparer.Ordinal)
        {
            [CompositionAddressSpaceIds.DpAbInput] = workspace.Write("dp-ab.bin", CreatePattern(2 * bBankStart, 0x31)),
            [CompositionAddressSpaceIds.TpAInput] = workspace.Write("tp-a.bin", CreateFormatTpImage(0x81, 0, chipCount: 2)),
            [CompositionAddressSpaceIds.TpBInput] = workspace.PathFor("replaced-tpb.bin"),
        };

        CompositionRunResult merged = await AbMergeTestSupport.RunAsync(
            host, "NT51950", abPaths, build: true, TestContext.Current.CancellationToken,
            outputPath: workspace.PathFor("ab-output.bin"),
            topologySelection: RequestedTopology("NT51950", "cascade"));
        Assert.True(merged.Succeeded, CompositionRunReportJson.Serialize(merged));
        IReadOnlyList<ByteRange> differences = ByteDiff.FindChangedRanges(
            tpB.AsSpan(diffStart, recordLength),
            merged.OutputBytes.Span.Slice(bBankStart + diffStart, recordLength));
        Assert.True(differences.Count == 0, "DiffDLM/Diff NF changed in output-image: " +
            string.Join(", ", differences.Select(range =>
                $"[0x{bBankStart + diffStart + range.Start:X}, 0x{bBankStart + diffStart + range.EndExclusive:X})")));
    }
}
