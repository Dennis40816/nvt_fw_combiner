using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>General Merge command line option admission regressions.</summary>
public sealed partial class GeneralMergeCliCommandTests
{
    /// <summary>Single-valued General Merge options cannot silently replace earlier values.</summary>
    [Theory]
    [InlineData("--size", "4")]
    [InlineData("--fill", "0")]
    public async Task GeneralMergeRejectsDuplicateInitializerOptions(string option, string value)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10]);

        CliRunResult result = await RunCliAsync([
            "general-merge", "preview", "--profile", "NT51950",
            "--size", "4", "--fill", "0", option, value,
            "--mapping", $"0+0+1={source}",
        ]);

        Assert.Equal(64, result.ExitCode);
        Assert.Contains($"duplicate option '{option}'", result.Error, StringComparison.Ordinal);
    }

    /// <summary>An option token is never consumed as another option's value.</summary>
    [Theory]
    [InlineData("--size", "--fill")]
    [InlineData("--fill", "--size")]
    [InlineData("--mapping", "--size")]
    [InlineData("--slot", "--size")]
    [InlineData("--rule", "--size")]
    [InlineData("--output", "--size")]
    [InlineData("--report", "--size")]
    [InlineData("--profile", "--size")]
    public async Task GeneralMergeRejectsOptionTokenAsValue(string option, string nextOption)
    {
        CliRunResult result = await RunCliAsync([
            "general-merge", "build", option, nextOption,
        ]);

        Assert.Equal(64, result.ExitCode);
        Assert.Contains($"option '{option}'", result.Error, StringComparison.Ordinal);
        Assert.Contains("requires a value", result.Error, StringComparison.Ordinal);
    }
}
