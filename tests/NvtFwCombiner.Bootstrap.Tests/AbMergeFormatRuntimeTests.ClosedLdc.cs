// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Optional LDC follows the published AB authoring contract.</summary>
public sealed partial class AbMergeFormatRuntimeTests
{
    /// <summary>Normal and Dummy accept the optional LDC and retain the same route.</summary>
    [Theory]
    [InlineData(AbMergeDpMode.Normal, false)]
    [InlineData(AbMergeDpMode.Normal, true)]
    [InlineData(AbMergeDpMode.Dummy, false)]
    [InlineData(AbMergeDpMode.Dummy, true)]
    public async Task OptionalLdcAbAuthoringAcceptsPublishedInputAsync(AbMergeDpMode mode, bool supplyLdc)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-closed-ldc");
        CompositionHostServices host = CompositionHostServices.Create(new ExternalProcessorEnvironmentLoader(),
            loadPolicy: null, localStateDirectory: IsolatedLocalState.CreateDirectory(), configurationPath: workspace.PathFor("format.json"));
        CompiledAuthoringSelectedInput[] dp = mode == AbMergeDpMode.Normal ? [new("dp-ab-input", "dp.bin", new byte[0x100000])] : [];
        CompiledAuthoringSelectedInput[] ldc = supplyLdc ? [new("ldc-input", "ldc.bin", new byte[0xE1000])] : [];
        CompiledAuthoringSelectedInput[] inputs = [.. dp,
            new("tp-a-input", "a.bin", CreateTp(0x84, 2)), new("tp-b-input", "b.bin", CreateTp(0x84, 2)), .. ldc];

        CompiledAuthoringSessionPreparation prepared = await host.AbMergeAuthoring.PrepareSessionAsync(
            new AuthoringSessionState(ExperienceIds.AbMerge), "NT51951", null, inputs, mode, TestContext.Current.CancellationToken);

        Assert.True(prepared.Succeeded, string.Join("; ", prepared.Issues));
        string[] expectedIssues = [];
        Assert.Equal(expectedIssues, prepared.Issues.Select(static issue => issue.Code));
        Assert.Equal("nt51951-ab-merge-1024k", prepared.Snapshot?.ExactCapability?.Identity.MapVariant);
        Assert.Equal(supplyLdc, prepared.Snapshot!.ExactCapability!.CompiledComposition.V2Details.InputContract.Slots
            .Any(static slot => slot.SlotId == "ldc-input"));
        CompiledAuthoringSelectionSnapshot current = host.AbMergeAuthoring.GetAuthoringSnapshot("NT51951", null,
            [.. inputs.Select(static input => input.SlotId)], new Dictionary<string, FileStamp>(),
            prepared.Snapshot.AuthoringRevision, prepared.Snapshot, mode);
        InputSelectionMemberReadiness optional = Assert.Single(current.Slots, static member => member.SlotId == "ldc-input");
        Assert.True(optional.CanSelect);
        Assert.False(optional.IsRequired);
        Assert.Contains(current.InputBindings, static binding => binding.SlotId == "ldc-input");
    }

    /// <summary>The production CLI Dummy path needs only TP-A and TP-B on the closed NT51951 route.</summary>
    [Fact]
    public async Task ClosedLdcAbDummyCliPreviewSucceedsAsync()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-closed-ldc-cli");
        var environment = new ExternalProcessorEnvironmentLoader(RepositoryPaths.FromRepositoryRoot("external-tools"));
        Assert.True((await ((IExternalProcessorEnvironmentLoader)environment)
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
