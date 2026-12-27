namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class SavedRuleCliCommandTests
{
    /// <summary>Both usage surfaces advertise manual Customized Merge mappings and omit retired options.</summary>
    [Fact]
    public async Task GeneralMergeHelpShowsOnlyManualMappings()
    {
        CliRunResult global = await RunCliAsync(["--help"]);
        CliRunResult merge = await RunCliAsync(["customized-merge"]);

        Assert.Equal(0, global.ExitCode);
        Assert.Equal(64, merge.ExitCode);
        const string runUsage = "nvt_fw_combiner run <rule.json> --slot <name>=<path> [--slot ...] [--output <path> | --bundle-parent <existing-directory> [--bundle-name <plain-folder-name>]] [--inx-footer <method|off>] [--report <path>] [--allow-global-scripts] [--allow-script-length-change] [--skip-global-script <name>=<sha256> ...]";
        CliRunResult run = await RunCliAsync(["run", "--help"]);
        Assert.Equal(0, run.ExitCode);
        Assert.Equal($"Usage:{Environment.NewLine}  {runUsage}{Environment.NewLine}", run.Output);
        Assert.Contains(runUsage, global.Output, StringComparison.Ordinal);
        Assert.DoesNotContain(runUsage, merge.Output, StringComparison.Ordinal);
        foreach (string usage in new[] { global.Output, merge.Output })
        {
            Assert.Contains("customized-merge preview --profile <ic> --size", usage, StringComparison.Ordinal);
            Assert.Contains("customized-merge build --profile <ic> --size", usage, StringComparison.Ordinal);
            Assert.DoesNotContain("--rule", usage, StringComparison.Ordinal);
            Assert.DoesNotContain("--slot", usage.Replace(runUsage, "", StringComparison.Ordinal), StringComparison.Ordinal);
        }
        Assert.Contains("saved-rule validate", global.Output, StringComparison.Ordinal);
        Assert.Contains("saved-rule mappings", global.Output, StringComparison.Ordinal);
    }
}
