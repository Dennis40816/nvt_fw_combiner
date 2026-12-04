// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Closed auxiliary inputs stay outside AB authoring and are refused when supplied.</summary>
public sealed partial class AbMergeFormatRuntimeTests
{
    /// <summary>Normal and Dummy reach the exact route with offered inputs and refuse an unoffered LDC file.</summary>
    [Theory]
    [InlineData(AbMergeDpMode.Normal, false)]
    [InlineData(AbMergeDpMode.Normal, true)]
    [InlineData(AbMergeDpMode.Dummy, false)]
    [InlineData(AbMergeDpMode.Dummy, true)]
    public async Task ClosedLdcAbAuthoringRefusesUnofferedInputAsync(AbMergeDpMode mode, bool supplyLdc)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-closed-ldc");
        CompositionHostServices host = CompositionHostServices.Create(new ExternalProcessorEnvironmentLoader(),
            loadPolicy: null, localStateDirectory: IsolatedLocalState.CreateDirectory(), configurationPath: workspace.PathFor("format.json"));
        CompiledAuthoringSelectedInput[] dp = mode == AbMergeDpMode.Normal ? [new("dp-ab-input", "dp.bin", new byte[0x100000])] : [];
        CompiledAuthoringSelectedInput[] ldc = supplyLdc ? [new("ldc-input", "ldc.bin", new byte[0x5D000])] : [];
        CompiledAuthoringSelectedInput[] inputs = [.. dp,
            new("tp-a-input", "a.bin", CreateTp(0x84, 2)), new("tp-b-input", "b.bin", CreateTp(0x84, 2)), .. ldc];

        CompiledAuthoringSessionPreparation prepared = await host.AbMergeAuthoring.PrepareSessionAsync(
            new AuthoringSessionState(ExperienceIds.AbMerge), "NT51951", null, inputs, mode, TestContext.Current.CancellationToken);

        Assert.Equal(!supplyLdc, prepared.Succeeded);
        string[] expectedIssues = supplyLdc ? ["AB_FORMAT_INPUT_INVALID"] : [];
        Assert.Equal(expectedIssues, prepared.Issues.Select(static issue => issue.Code));
        Assert.Equal(supplyLdc ? null : "nt51951-ab-merge-1024k", prepared.Snapshot?.ExactCapability?.Identity.MapVariant);
        Assert.DoesNotContain(prepared.Selection.InputBindings, static binding => binding.SlotId == "ldc-input");
    }

    /// <summary>The production CLI Dummy path needs only TP-A and TP-B on the closed NT51951 route.</summary>
    [Fact]
    public async Task ClosedLdcAbDummyCliPreviewSucceedsAsync()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-closed-ldc-cli");
        var environment = new ExternalProcessorEnvironmentLoader(RepositoryPaths.FromRepositoryRoot("external-tools"));
        Assert.True((await ((NvtFwCombiner.Application.ExternalTools.IExternalProcessorEnvironmentLoader)environment)
            .LoadToCompletionAsync(null, TestContext.Current.CancellationToken)).Succeeded);
        CompositionHostServices host = CompositionHostServices.Create(environment,
            loadPolicy: null, localStateDirectory: IsolatedLocalState.CreateDirectory(), configurationPath: workspace.PathFor("format.json"));

        CliRunResult result = await CliTestHarness.RunAbAsync(host,
            ["preview", "--profile", "NT51951", "--dp-mode", "dummy", "--acknowledge-non-tp-ff",
                "--tp-a", workspace.Write("a.bin", CreateTp(0x84, 2)),
                "--tp-b", workspace.Write("b.bin", CreateTp(0x84, 2)), "--output", workspace.PathFor("output.bin")],
            TestContext.Current.CancellationToken);

        TestContext.Current.TestOutputHelper!.WriteLine($"CLI exit code: {result.ExitCode}; Error stream: {result.Error}");
        Assert.Equal(0, result.ExitCode);
        // V2 writes every report issue, including this notice, to the error stream.
        Assert.Equal(
            $"Issues:{Environment.NewLine}  output-naming.dummy-dp: Dummy DP: non-TP output regions are filled with 0xFF.{Environment.NewLine}",
            result.Error);
    }
}
