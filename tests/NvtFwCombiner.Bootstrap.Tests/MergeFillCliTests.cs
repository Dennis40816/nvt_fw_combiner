using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Exercises the shared fill request through fixed-workflow CLI builds.</summary>
public sealed class MergeFillCliTests
{
    /// <summary>The same session fill field overrides Customized Merge without mutating the authored draft.</summary>
    [Fact]
    public async Task CustomizedPreparationUsesSessionFill()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10, 0x11]);
        GeneralMappingDraftRow mapping = GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState(
            "mapping-1", source, "0", "1", "2").Mapping!;
        GeneralMergeDraftState draft = new(new GeneralMergeOutputInitializer(4, 0), new GeneralMappingDraftState([mapping]));
        AuthoringSessionState session = new(ExperienceIds.GeneralMerge) { OutputFillByte = 0x5A };

        GeneralAuthoringSessionPreparation prepared = await BootstrapTestHost.Services.GeneralAuthoring.PrepareMergeSessionAsync(
            session, "NT51923", draft, TestContext.Current.CancellationToken);

        Assert.True(prepared.Succeeded, string.Join("; ", prepared.Issues.Select(static issue => issue.Message)));
        Assert.Equal((byte)0x5A, prepared.AcceptedSession!.ExactCapability!.CompiledComposition.Plan.OutputInitialization.FillByte);
        Assert.Equal((byte)0, draft.OutputInitializer.FillByte);
    }

    /// <summary>Standard Merge copies mapped bytes and uses the session fill for every gap.</summary>
    [Theory]
    [InlineData(null, 0xFF)]
    [InlineData("0x00", 0x00)]
    [InlineData("90", 0x5A)]
    public async Task StandardBuildUsesFillForUnmappedBytes(string? fill, byte expectedFill)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        byte[] dp = new byte[0x40000];
        dp[0x3E000] = 0x11;
        byte[] tp = new byte[0x3C000];
        StandardMergeTestSupport.StampValidSingleIcFirmwareConfig(tp);
        string output = workspace.PathFor("out.bin");
        string[] fillOptions = fill is null ? [] : ["--fill", fill];

        CliRunResult result = await CliTestHarness.RunAsync(
            ["standard-merge", "build", "--profile", "NT51923",
                "--dp", workspace.Write("dp.bin", dp), "--tp", workspace.Write("tp.bin", tp),
                "--output", output, .. fillOptions],
            TestContext.Current.CancellationToken);

        Assert.True(result.ExitCode == 0, result.Error);
        byte[] expected = new byte[0x40000];
        expected.AsSpan().Fill(expectedFill);
        tp.CopyTo(expected, 0);
        dp.AsSpan(0x3E000, 0x2000).CopyTo(expected.AsSpan(0x3E000));
        Assert.Equal(expected, await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken));
    }

    /// <summary>Fixed merge commands reject invalid fills through the existing initializer validation.</summary>
    [Theory]
    [InlineData("standard-merge", "-1")]
    [InlineData("standard-merge", "0x100")]
    [InlineData("ab-merge", "not-a-byte")]
    [InlineData("ab-merge", "0x100")]
    public async Task FixedMergeRejectsInvalidFill(string workflow, string fill)
    {
        CliRunResult result = await CliTestHarness.RunAsync(
            [workflow, "build", "--profile", "NT51923", "--fill", fill],
            TestContext.Current.CancellationToken);

        Assert.Equal(64, result.ExitCode);
        Assert.Contains(GeneralMergeInitializerIssueCodes.FillByteInvalid, result.Error, StringComparison.Ordinal);
    }
}
