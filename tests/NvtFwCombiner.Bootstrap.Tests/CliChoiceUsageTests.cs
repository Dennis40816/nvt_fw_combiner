namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Help exposes the approved discovery and authoring choices with their explicit confirmation semantics.</summary>
public sealed class CliChoiceUsageTests
{
    /// <summary>Global usage advertises each new option and the exact Dummy acknowledgement.</summary>
    [Fact]
    public async Task HelpDescribesApprovedCliChoicesAsync()
    {
        CliRunResult result = await CliTestHarness.RunAsync(["--help"], TestContext.Current.CancellationToken);

        Assert.Equal(0, result.ExitCode);
        Assert.Empty(result.Error);
        string[] lines = result.Output.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        string[] producing = [.. lines.Where(static line =>
            line.Contains(" preview --profile", StringComparison.Ordinal) ||
            line.Contains(" build --profile", StringComparison.Ordinal) ||
            line.Contains("nvt_fw_combiner run <rule.json>", StringComparison.Ordinal))];
        Assert.Equal(9, producing.Length);
        Assert.All(producing, static line => Assert.Contains("[--inx-footer <method|off>]", line, StringComparison.Ordinal));
        foreach (string option in new[] { "workflows list", "--workflow", "--dp-mode", "--acknowledge-non-tp-ff",
                     "--bank", "--firmware-version", "--firmware-sub-version", "--a-firmware-version",
                     "--a-firmware-sub-version", "--b-firmware-version", "--b-firmware-sub-version" })
        {
            Assert.Contains(option, result.Output, StringComparison.Ordinal);
        }

        string workflowsUsage = Assert.Single(lines, static line =>
            line.Contains("nvt_fw_combiner workflows list", StringComparison.Ordinal));
        Assert.Contains("--ic-num <token> | --ab-topology <token>", workflowsUsage, StringComparison.Ordinal);
        Assert.Contains("two hexadecimal digits (00..FF)", result.Output, StringComparison.Ordinal);
        Assert.Contains("omitted pairs preserve versions", result.Output, StringComparison.Ordinal);
        Assert.Contains("Version options are available only for ctrlram-replace build", result.Output, StringComparison.Ordinal);
        Assert.Contains("profile=<ic>, ab-topology=<token> for AB Merge, ic-num=<token> for DP/CtrlRAM Replace",
            result.Output, StringComparison.Ordinal);
        string previewUsage = Assert.Single(lines,
            static line => line.Contains("ctrlram-replace preview --profile", StringComparison.Ordinal));
        Assert.Contains("[--bank <a|b|both>]", previewUsage, StringComparison.Ordinal);
        Assert.DoesNotContain("firmware-version options", previewUsage, StringComparison.Ordinal);

        CliRunResult ab = await CliTestHarness.RunAbAsync(
            BootstrapTestHost.Services, ["--help"], TestContext.Current.CancellationToken);
        Assert.Equal(0, ab.ExitCode);
        foreach (string help in new[] { result.Output, ab.Output })
        {
            string dummyUsage = Assert.Single(help.Split(Environment.NewLine), static line =>
                line.Contains("Dummy omits DP", StringComparison.Ordinal));
            Assert.Contains("unless --fill is specified, 0xFF replaces every non-TP output", dummyUsage, StringComparison.Ordinal);
            Assert.Contains("Normal AB builds default to a bundle", help, StringComparison.Ordinal);
            Assert.Contains("--loose-files", help, StringComparison.Ordinal);
            Assert.Contains("required TPFW", help, StringComparison.Ordinal);
            Assert.Contains("--include-a-flashcode", help, StringComparison.Ordinal);
        }

        CliRunResult replace = await CliTestHarness.RunReplaceAsync(
            BootstrapTestHost.Services, ["--help"], TestContext.Current.CancellationToken);
        Assert.Equal(0, replace.ExitCode);
        Assert.Contains("ctrlram-replace preview", replace.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("synthetic-", replace.Output, StringComparison.Ordinal);
    }
}
