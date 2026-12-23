using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class AbMergeCliCommandTests
{
    /// <summary>
    /// N-139 reproduction through the CLI: a host operation that fails while it runs is reported as Skipped.
    /// OperationRunStatus documents Skipped as "did not run" and Failed as "ran but failed". This pins today's
    /// behavior; a fix changes the last assertion to Failed.
    /// </summary>
    [Fact]
    public async Task FailedRelocationOperationIsReportedAsSkippedAsync()
    {
        using var workspace = TempWorkspace.Create("ab-failed-operation-status");
        byte[] tpB = CreateTp(0x81, 0x02);
        Dictionary<string, string> paths = new(StringComparer.Ordinal)
        {
            [CompositionAddressSpaceIds.DpAbInput] = workspace.Write("dp.bin", new byte[0x80000]),
            [CompositionAddressSpaceIds.TpAInput] = workspace.Write("a.bin", CreateTp(0x80, 0x04)),
            [CompositionAddressSpaceIds.TpBInput] = workspace.Write("b.bin", tpB),
        };
        CompiledAuthoringSessionPreparation prepared = await AbMergeTestSupport.PrepareAsync(
            BootstrapTestHost.Services, "NT51929", paths, TestContext.Current.CancellationToken);
        CompositionOperation relocation = prepared.Snapshot!
            .GetAcceptedCapability(AuthoringDerivedResultKind.Inspection)!
            .CompiledComposition.Plan.OrderedOperations
            .First(static operation => operation.Kind == CompositionOperationKind.TransformScalar);

        // The TP B field the relocation reads now looks erased, so adding the bank offset overflows.
        ByteRange field = relocation.SourceRange!.Value;
        tpB.AsSpan(checked((int)field.Start), checked((int)field.Length)).Fill(0xFF);
        _ = workspace.Write("b.bin", tpB);
        string reportPath = workspace.PathFor("report.json");

        CliRunResult result = await CliTestHarness.RunAbAsync(BootstrapTestHost.Services,
            ["preview", "--profile", "NT51929",
                "--dp-ab", paths[CompositionAddressSpaceIds.DpAbInput],
                "--tp-a", paths[CompositionAddressSpaceIds.TpAInput],
                "--tp-b", paths[CompositionAddressSpaceIds.TpBInput],
                "--output", workspace.PathFor("out.bin"), "--report", reportPath],
            TestContext.Current.CancellationToken);

        Assert.NotEqual(0, result.ExitCode);
        using var report = JsonDocument.Parse(
            await File.ReadAllBytesAsync(reportPath, TestContext.Current.CancellationToken));
        Assert.Contains(report.RootElement.GetProperty("Issues").EnumerateArray(), static issue =>
            issue.GetProperty("Code").GetString() == CompositionIssueCodes.ExecutionScalarTransformOverflow);
        JsonElement[] operations = [.. report.RootElement.GetProperty("Operations").EnumerateArray()];
        string[] statuses = [.. operations.Select(static operation => operation.GetProperty("Status").ToString())];
        int failed = Array.FindIndex(operations,
            operation => operation.GetProperty("OperationId").GetString() == relocation.OperationId);
        TestContext.Current.TestOutputHelper?.WriteLine($"exit {result.ExitCode}; failing index {failed}; {string.Join(",", statuses)}");

        Assert.True(failed > 0);
        Assert.All(statuses[..failed], static status => Assert.Equal("Succeeded", status));
        Assert.Equal("Skipped", statuses[failed]);
    }
}
