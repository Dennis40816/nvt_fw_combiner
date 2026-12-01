// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>CLI Build warnings preserve complete accepted output and successful exit status.</summary>
public sealed partial class GeneralMergeCliCommandTests
{
    /// <summary>The real CLI prints every changed or missing row and persists identical warnings in JSON.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GeneralMergeCliWarnsAfterSelectionAndBuildsAcceptedBytes(bool removeSource)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-general-selected-warning");
        string source = workspace.Write("source.bin", [0x10, 0x11, 0x12, 0x13]);
        CompositionHostServices host = BootstrapTestHost.Services;
        CliCompositionServices baselineServices = WarningCliServices(host, host.CompositionExecution);
        using StringWriter baselineOutput = new();
        using StringWriter baselineError = new();
        int baselineExit = await MergeCliCommandHandler.RunAsync(baselineServices,
            WarningCliArguments(workspace, source, "baseline"), baselineOutput, baselineError,
            TestContext.Current.CancellationToken);
        Assert.Equal(0, baselineExit);
        Action<AcceptedCompositionExecutionRequest> change = removeSource
            ? _ => File.Delete(source)
            : request => { _ = workspace.Write("source.bin", [0x99, 0x98, 0x97, 0x96]); };
        CliChoiceRecordingExecution execution = new(host.CompositionExecution, change);
        using StringWriter output = new();
        using StringWriter error = new();

        int exitCode = await MergeCliCommandHandler.RunAsync(WarningCliServices(host, execution),
            WarningCliArguments(workspace, source, "changed"), output, error,
            TestContext.Current.CancellationToken);

        Assert.Equal(0, exitCode);
        Assert.Empty(error.ToString());
        Assert.Contains("Warnings:", output.ToString(), StringComparison.Ordinal);
        string code = removeSource ? GeneralSelectedFileWarningCodes.Unavailable : GeneralSelectedFileWarningCodes.Changed;
        Assert.Contains(code, output.ToString(), StringComparison.Ordinal);
        await using FileStream baselineFile = File.OpenRead(workspace.PathFor("baseline.bin"));
        await using FileStream changedFile = File.OpenRead(workspace.PathFor("changed.bin"));
        byte[] baselineBytes = new byte[checked((int)baselineFile.Length)];
        byte[] changedBytes = new byte[checked((int)changedFile.Length)];
        await baselineFile.ReadExactlyAsync(baselineBytes, TestContext.Current.CancellationToken);
        await changedFile.ReadExactlyAsync(changedBytes, TestContext.Current.CancellationToken);
        Assert.Equal(baselineBytes, changedBytes);
        await using FileStream reportFile = File.OpenRead(workspace.PathFor("changed.json"));
        using JsonDocument report = await JsonDocument.ParseAsync(reportFile,
            cancellationToken: TestContext.Current.CancellationToken);
        JsonElement[] warnings = [.. report.RootElement.GetProperty("Issues").EnumerateArray()
            .Where(issue => issue.GetProperty("Code").GetString() == code)];
        Assert.Equal(2, warnings.Length);
        Assert.Equal(["general-merge-map-1", "general-merge-map-2"],
            warnings.Select(static issue => issue.GetProperty("OperationId").GetString()));
        Assert.All(warnings, issue =>
        {
            Assert.Equal(CompositionIssueSeverity.Warning, issue.GetProperty("Severity").GetString());
            JsonElement[] arguments = [.. issue.GetProperty("Arguments").EnumerateArray()];
            string rowId = issue.GetProperty("OperationId").GetString()!;
            Assert.Equal(rowId, arguments[0].GetString());
            Assert.Equal("source.bin", arguments[1].GetString());
            Assert.Equal(FileStampPrefix(), arguments[2].GetString());
            Assert.Contains(rowId, output.ToString(), StringComparison.Ordinal);
            Assert.Contains("source.bin", output.ToString(), StringComparison.Ordinal);
        });
        Assert.Equal(2, warnings.Select(static issue => issue.GetProperty("OperationId").GetString()).Distinct().Count());
        _ = Assert.Single(execution.Requests);
    }

    private static string FileStampPrefix()
    {
        return NvtFwCombiner.Application.Authoring.FileStamp.FromBytes([0x10, 0x11, 0x12, 0x13]).Sha256[..12];
    }

    private static CliCompositionServices WarningCliServices(CompositionHostServices host, ICompositionExecution execution)
    {
        return new CliCompositionServices(host.CompositionCapabilityExperience, host.SavedRuleAuthoring,
            host.StandardMergeAuthoring, host.AbMergeAuthoring, host.CtrlRamAuthoring,
            host.GeneralAuthoring, host.CompositionOutputNaming, execution);
    }

    private static string[] WarningCliArguments(TempWorkspace workspace, string source, string stem)
    {
        return ["build", "--profile", "51950", "--size", "0x8",
            "--mapping", $"0x0+0x0+0x4={source}", "--mapping", $"0x0+0x4+0x4={source}",
            "--output", workspace.PathFor(stem + ".bin"), "--report", workspace.PathFor(stem + ".json")];
    }
}
