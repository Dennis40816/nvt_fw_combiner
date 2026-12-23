// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Closes Customized Merge mapping boundaries through Application and CLI entry points.</summary>
public sealed class GeneralMergeMappingBoundaryTests
{
    /// <summary>Reordered adjacent writes reuse one file and include the exact source and output ends.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ApplicationBuildPreservesAdjacentEndpointMappings(bool reverse)
    {
        using var workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10, 0x11, 0x12, 0x13]);
        string output = workspace.PathFor("out.bin");
        GeneralMergeDraftState draft = BoundaryDraft(source, reverse, "0x3", "0x4", "0x1");

        CompositionRunResult result = await GeneralWorkflowTestSupport.RunGeneralMergeAsync(
            BootstrapTestHost.Canonical, "NT51950", draft, build: true,
            TestContext.Current.CancellationToken, output);

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        Assert.Equal([0xA5, 0xA5, 0x11, 0x12, 0x13], result.OutputBytes.ToArray());
        Assert.Equal([0xA5, 0xA5, 0x11, 0x12, 0x13],
            await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken));
        string[] expectedIds = reverse ? ["tail", "body"] : ["body", "tail"];
        Assert.Equal(expectedIds,
            result.Report.Operations.Select(static operation => operation.OperationId));
        Assert.Equal([0x10, 0x11, 0x12, 0x13],
            await File.ReadAllBytesAsync(source, TestContext.Current.CancellationToken));
    }

    /// <summary>The shared authoring entry and CLI preserve endpoint order and reject a one-byte intersection.</summary>
    [Theory]
    [InlineData(false, "0x3", "0x4", "0x1", null)]
    [InlineData(true, "0x3", "0x4", "0x1", null)]
    [InlineData(false, "0x3", "0x3", "0x1", GeneralAuthoringIssueCodes.TargetIntersection)]
    [InlineData(true, "0x3", "0x3", "0x1", GeneralAuthoringIssueCodes.TargetIntersection)]
    [InlineData(false, "0x3", "0x0", "0x2", GeneralAuthoringIssueCodes.SourceOutOfBounds)]
    [InlineData(false, "0x2", "0x4", "0x2", GeneralAuthoringIssueCodes.TargetOutOfBounds)]
    public async Task GeneralAdmissionOwnsMappingBounds(
        bool reverse, string tailSource, string tailTarget, string length, string? refusal)
    {
        ArgumentNullException.ThrowIfNull(tailSource);
        ArgumentNullException.ThrowIfNull(tailTarget);
        ArgumentNullException.ThrowIfNull(length);
        using var workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10, 0x11, 0x12, 0x13]);
        string output = workspace.PathFor("out.bin");
        GeneralMergeDraftState draft = BoundaryDraft(source, reverse, tailSource, tailTarget, length);
        GeneralAuthoringSessionPreparation prepared = await GeneralWorkflowTestSupport.PrepareGeneralMergeAsync(
            BootstrapTestHost.Canonical, "NT51950", draft, TestContext.Current.CancellationToken);
        string body = $"0x1+0x2+0x2={source}";
        string tail = $"{tailSource}+{tailTarget}+{length}={source}";
        CliRunResult cli = await CliTestHarness.RunAsync(
            ["customized-merge", "build", "--profile", "NT51950", "--size", "0x5", "--fill", "0xA5",
                "--mapping", reverse ? tail : body, "--mapping", reverse ? body : tail, "--output", output],
            TestContext.Current.CancellationToken);

        if (refusal is not null)
        {
            Assert.Null(prepared.AcceptedSession);
            Assert.Equal(refusal, Assert.Single(prepared.Issues).Code);
            Assert.Equal(1, cli.ExitCode);
            Assert.Contains(refusal, cli.Error, StringComparison.Ordinal);
            Assert.False(File.Exists(output));
            return;
        }

        ActiveSessionSnapshot session = Assert.IsType<ActiveSessionSnapshot>(prepared.AcceptedSession);
        Assert.Equal(0, cli.ExitCode);
        CompositionRunResult preview = Assert.IsType<CompositionRunResult>(await CompositionExecutionTestSupport.Create(BootstrapTestHost.Canonical).ExecuteAsync(
            new AcceptedCompositionExecutionRequest(session, new RunDestination.Preview()),
            new CompositionRunProgressFeed(), TestContext.Current.CancellationToken));
        Assert.True(preview.Succeeded);
        string[] ids = reverse ? ["tail", "body"] : ["body", "tail"];
        Assert.Equal(ids, preview.Report.Operations.Select(static operation => operation.OperationId));
        Assert.Equal([0xA5, 0xA5, 0x11, 0x12, 0x13], preview.OutputBytes.ToArray());
        Assert.Equal(preview.OutputBytes.ToArray(), await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken));
    }

    private static GeneralMergeDraftState BoundaryDraft(
        string source, bool reverse, string tailSource, string tailTarget, string length)
    {
        AuthoringMappingState body = GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState(
            "body", source, "0x1", "0x2", "0x2");
        AuthoringMappingState tail = GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState(
            "tail", source, tailSource, tailTarget, length);
        return GeneralTestDraftFactory.CreateMergeDraft(
            "0x5", reverse ? [tail, body] : [body, tail], "0xA5");
    }

    /// <summary>CLI lowering preserves adjacent writes from a repeated file at the final output byte.</summary>
    [Fact]
    public async Task CliBuildPreservesAdjacentEndpointMappings()
    {
        using var workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10, 0x11, 0x12, 0x13]);
        string output = workspace.PathFor("out.bin");
        string report = workspace.PathFor("report.json");

        CliRunResult result = await CliTestHarness.RunAsync(
            ["customized-merge", "build", "--profile", "NT51950", "--size", "0x5", "--fill", "0xA5",
                "--mapping", $"0x3+0x4+0x1={source}", "--mapping", $"0x1+0x2+0x2={source}",
                "--output", output, "--report", report], TestContext.Current.CancellationToken);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal([0xA5, 0xA5, 0x11, 0x12, 0x13],
            await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken));
        Assert.Equal([0x10, 0x11, 0x12, 0x13],
            await File.ReadAllBytesAsync(source, TestContext.Current.CancellationToken));

        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(report, TestContext.Current.CancellationToken));
        JsonElement operations = document.RootElement.GetProperty("Operations");
        string[] expectedIds = ["customized-merge-map-1", "customized-merge-map-2"];
        Assert.Equal(expectedIds, operations.EnumerateArray().Select(static operation =>
            operation.GetProperty("OperationId").GetString()));
        Assert.Equal(expectedIds, operations.EnumerateArray().Select(static operation =>
            operation.GetProperty("Provenance").GetProperty("SourceId").GetString()));
    }

    /// <summary>Build refuses one-byte source or output overruns before creating an output file.</summary>
    [Theory]
    [InlineData("0x3", "0x0", GeneralAuthoringIssueCodes.SourceOutOfBounds)]
    [InlineData("0x0", "0x4", GeneralAuthoringIssueCodes.TargetOutOfBounds)]
    public async Task BuildRefusesEndpointOverrunWithoutOutput(string sourceStart, string targetStart, string code)
    {
        ArgumentNullException.ThrowIfNull(sourceStart);
        ArgumentNullException.ThrowIfNull(targetStart);
        ArgumentNullException.ThrowIfNull(code);
        using var workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10, 0x11, 0x12, 0x13]);
        string output = workspace.PathFor("out.bin");
        GeneralMergeDraftState draft = GeneralTestDraftFactory.CreateMergeDraft("0x5",
            [GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState(
                "boundary", source, sourceStart, targetStart, "0x2")]);

        GeneralAuthoringSessionPreparation prepared = await GeneralWorkflowTestSupport.PrepareGeneralMergeAsync(
            BootstrapTestHost.Canonical, "NT51950", draft, TestContext.Current.CancellationToken);
        CliRunResult result = await CliTestHarness.RunAsync(
            ["customized-merge", "build", "--profile", "NT51950", "--size", "0x5",
                "--mapping", $"{sourceStart}+{targetStart}+0x2={source}", "--output", output],
            TestContext.Current.CancellationToken);

        Assert.False(prepared.Succeeded);
        Assert.Null(prepared.AcceptedSession);
        Assert.Equal(code, Assert.Single(prepared.Issues).Code);
        Assert.Equal(1, result.ExitCode);
        Assert.Contains(code, result.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(output));
        Assert.Equal([0x10, 0x11, 0x12, 0x13],
            await File.ReadAllBytesAsync(source, TestContext.Current.CancellationToken));
    }
}
