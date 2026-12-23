using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class ReplaceCliCommandTests
{
    /// <summary>Hidden DP Replace is absent from help and rejects before file option validation.</summary>
    [Fact]
    public async Task DpReplaceIsHiddenAndFailsClosedBeforeReadingInputs()
    {
        CliRunResult help = await CliTestHarness.RunAsync(
            ["--help"],
            TestContext.Current.CancellationToken);
        CliRunResult direct = await CliTestHarness.RunAsync([
            "dp-replace",
            "preview",
            "--profile",
            "NT51950",
        ], TestContext.Current.CancellationToken);

        Assert.DoesNotContain("dp-replace", help.Output, StringComparison.Ordinal);
        Assert.Equal(64, direct.ExitCode);
        Assert.Contains("cli.retired-experience", direct.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("--ic-num is required", direct.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("--base is required", direct.Error, StringComparison.Ordinal);
    }

    /// <summary>Atomically replaces an unrelated existing Replace output.</summary>
    [Fact]
    public async Task CtrlRamReplaceBuildReplacesExistingOutputWithoutOverwrite()
    {
        using var workspace = TempWorkspace.Create();
        Nt51926SelectiveVnRegression fixture = LoadNt51926SelectiveVnRegression();
        string output = workspace.Write("out.bin", [0xA5, 0x5A]);

        CliRunResult result = await RunCliAsync([
            .. CreateCtrlRamBuildArguments(CanonicalGoldenTestData.ArtifactPath(fixture.BaseArtifact), fixture),
            "--output",
            output,
        ]);

        Assert.True(result.ExitCode == 0, result.Error + Environment.NewLine + result.Output);
        GoldenAssert.AssertEqualsGolden(
            await File.ReadAllBytesAsync(
                CanonicalGoldenTestData.ArtifactPath(fixture.ExpectedArtifact),
                TestContext.Current.CancellationToken),
            await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken));
    }

    /// <summary>Rejects Replace build outputs that would overwrite an input BIN.</summary>
    [Fact]
    public async Task CtrlRamReplaceBuildRejectsOutputPathThatAliasesInput()
    {
        using var workspace = TempWorkspace.Create();
        Nt51926SelectiveVnRegression fixture = LoadNt51926SelectiveVnRegression();
        byte[] referenceBytes = File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(fixture.BaseArtifact));
        string reference = workspace.Write("reference.bin", referenceBytes);

        CliRunResult result = await RunCliAsync([
            .. CreateCtrlRamBuildArguments(reference, fixture),
            "--output",
            reference,
        ]);

        Assert.Equal(70, result.ExitCode);
        Assert.Contains("Output path must not overwrite input artifact", result.Error, StringComparison.Ordinal);
        GoldenAssert.AssertEqualsGolden(referenceBytes, await File.ReadAllBytesAsync(reference, TestContext.Current.CancellationToken));
    }

    /// <summary>Rejects Replace report paths that would overwrite the build output.</summary>
    [Fact]
    public async Task CtrlRamReplaceBuildRejectsReportPathThatAliasesOutput()
    {
        using var workspace = TempWorkspace.Create();
        Nt51926SelectiveVnRegression fixture = LoadNt51926SelectiveVnRegression();
        string output = workspace.PathFor("out.bin");

        CliRunResult result = await RunCliAsync([
            .. CreateCtrlRamBuildArguments(CanonicalGoldenTestData.ArtifactPath(fixture.BaseArtifact), fixture),
            "--output",
            output,
            "--report",
            output,
        ]);

        Assert.Equal(70, result.ExitCode);
        Assert.Contains("Report path must not overwrite built firmware output", result.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(output));
    }

    /// <summary>Verifies Replace commands require IC number selection before planning.</summary>
    [Fact]
    public async Task ReplacePreviewRejectsMissingIcNumber()
    {
        using var workspace = TempWorkspace.Create();

        CliRunResult result = await RunCliAsync([
            "ctrlram-replace",
            "preview",
            "--profile",
            "NT51926",
            "--base",
            workspace.PathFor("unread-base.bin"),
            "--ctrlram",
            $"replace-ctrlram-vn={workspace.PathFor("unread-vn.bin")}",
        ]);

        Assert.Equal(64, result.ExitCode);
        Assert.Contains("--ic-num is required", result.Error, StringComparison.Ordinal);
    }

    /// <summary>The removed General Replace command is handled exactly like any unknown command.</summary>
    [Fact]
    public async Task GeneralReplaceIsAnUnknownCommand()
    {
        CliRunResult help = await RunCliAsync(["--help"]);
        CliRunResult removed = await RunCliAsync(["general-replace", "preview", "--profile", "NT51926"]);
        CliRunResult unknown = await RunCliAsync(["not-a-command", "preview", "--profile", "NT51926"]);

        Assert.DoesNotContain("general-replace", help.Output, StringComparison.Ordinal);
        Assert.Equal(64, removed.ExitCode);
        Assert.Equal(unknown.ExitCode, removed.ExitCode);
        Assert.Empty(removed.Output);
        Assert.Equal(
            unknown.Error.Replace("not-a-command", "general-replace", StringComparison.Ordinal),
            removed.Error);
    }

    /// <summary>Rejects General-only authoring options in CtrlRAM Replace.</summary>
    [Fact]
    public async Task CtrlRamReplaceRejectsGeneralAuthoringOptions()
    {
        CliRunResult result = await RunCliAsync([
            "ctrlram-replace",
            "preview",
            "--fill",
            "0x100+0x1=FF",
        ]);

        Assert.Equal(64, result.ExitCode);
        Assert.Contains("unknown option '--fill'", result.Error, StringComparison.Ordinal);
    }

    /// <summary>Verifies each Replace workflow rejects firmware options owned by another workflow.</summary>
    [Fact]
    public async Task ReplacePreviewRejectsForeignFirmwareInputOption()
    {
        CliRunResult result = await RunCliAsync([
            "ctrlram-replace",
            "preview",
            "--dp",
            "ignored.bin",
        ]);

        Assert.Equal(64, result.ExitCode);
        Assert.Contains("unknown option '--dp'", result.Error, StringComparison.Ordinal);
    }

    private static string[] CreateCtrlRamBuildArguments(string basePath, Nt51926SelectiveVnRegression fixture)
    {
        return
        [
            "ctrlram-replace", "build", "--profile", "NT51926", "--ic-num", "cascade", "--base", basePath,
            "--ctrlram", $"replace-ctrlram-vn={CanonicalGoldenTestData.ArtifactPath(fixture.VnArtifact)}",
        ];
    }
}
