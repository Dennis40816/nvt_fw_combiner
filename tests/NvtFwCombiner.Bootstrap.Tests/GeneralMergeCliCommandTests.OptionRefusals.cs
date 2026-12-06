// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>General Merge CLI option refusal regressions.</summary>
public sealed partial class GeneralMergeCliCommandTests
{
    /// <summary>Repeated scalar options are refused before preparation or output publication.</summary>
    [Theory]
    [InlineData("--profile")]
    [InlineData("--size")]
    [InlineData("--fill")]
    [InlineData("--rule")]
    [InlineData("--output")]
    [InlineData("--report")]
    [InlineData("--bundle-parent")]
    [InlineData("--bundle-name")]
    public async Task GeneralMergeRejectsRepeatedScalarBeforeExecution(string option)
    {
        ArgumentNullException.ThrowIfNull(option);
        using TempWorkspace workspace = TempWorkspace.Create();
        string output = workspace.PathFor("out.bin");
        string report = workspace.PathFor("report.json");

        CliRunResult result = await RunCliAsync([
            "general-merge", "build", option, "first", option, "second",
            "--output", output, "--report", report,
        ]);

        Assert.Equal(64, result.ExitCode);
        Assert.Equal($"error: duplicate option '{option}'{Environment.NewLine}", result.Error);
        Assert.Empty(result.Output);
        Assert.False(File.Exists(output));
        Assert.False(File.Exists(report));
    }

    /// <summary>An option token cannot satisfy the preceding option's required value.</summary>
    [Theory]
    [InlineData("--profile")]
    [InlineData("--mapping")]
    [InlineData("--slot")]
    [InlineData("--bundle-name")]
    public async Task GeneralMergeRejectsOptionAsValueBeforeExecution(string option)
    {
        ArgumentNullException.ThrowIfNull(option);
        using TempWorkspace workspace = TempWorkspace.Create();
        string report = workspace.PathFor("report.json");

        CliRunResult result = await RunCliAsync([
            "general-merge", "build", option, "--output", "--report", report,
        ]);

        Assert.Equal(64, result.ExitCode);
        Assert.Equal($"error: option '{option}' requires a value{Environment.NewLine}", result.Error);
        Assert.Empty(result.Output);
        Assert.False(File.Exists(report));
    }

    /// <summary>A plain bundle name may start with dashes when it is not a command option.</summary>
    [Fact]
    public async Task GeneralMergeAcceptsOptionLikeLiteralBundleName()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10, 0x11]);

        CliRunResult result = await RunCliAsync([
            "general-merge", "build", "--profile", "NT51926", "--size", "2",
            "--mapping", $"0+0+2={source}", "--bundle-parent", workspace.Root,
            "--bundle-name", "--release",
        ]);

        Assert.Equal(0, result.ExitCode);
        Assert.Empty(result.Error);
        Assert.Equal([0x10, 0x11], await File.ReadAllBytesAsync(
            workspace.PathFor("--release/nt51926-general-merge.bin"), TestContext.Current.CancellationToken));
    }
}
