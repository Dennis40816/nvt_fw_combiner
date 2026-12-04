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
}
