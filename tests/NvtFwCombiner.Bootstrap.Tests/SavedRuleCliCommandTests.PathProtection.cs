using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Protected path regressions for manual and Saved Rule General Merge inputs.</summary>
public sealed partial class SavedRuleCliCommandTests
{
    /// <summary>Both input routes refuse aliases before preparation, output commit, or report writes.</summary>
    [Theory]
    [InlineData(false, "output-input")]
    [InlineData(true, "output-input")]
    [InlineData(false, "report-input")]
    [InlineData(true, "report-input")]
    [InlineData(false, "report-output")]
    [InlineData(true, "report-output")]
    [InlineData(true, "output-rule")]
    [InlineData(true, "report-rule")]
    public async Task GeneralMergeRefusesProtectedPathAliasesBeforeWriting(bool useRule, string alias)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string source = workspace.Write("source.bin", [0x10]);
        string existingOutput = workspace.Write("output.bin", [0x77]);
        string rule = await WriteRuleAsync(workspace, ValidGeneralMergeV2RuleObject());
        byte[] ruleBefore = await ReadProtectedFileBytesAsync(rule);
        string output = alias switch
        {
            "output-input" => source,
            "output-rule" => rule,
            _ => existingOutput,
        };
        string report = alias switch
        {
            "report-input" => source,
            "report-output" => output,
            "report-rule" => rule,
            _ => workspace.PathFor("report.json"),
        };
        string[] inputs = useRule
            ? ["--rule", rule, "--slot", $"source-bin={source}"]
            : ["--size", "4", "--mapping", $"0+1+1={source}"];

        CliRunResult result = await RunCliAsync([
            "general-merge", "build", "--profile", "NT51950", .. inputs,
            "--output", output, "--report", report,
        ]);

        Assert.Equal(70, result.ExitCode);
        Assert.Contains("must not overwrite", result.Error, StringComparison.Ordinal);
        Assert.Equal([0x10], await ReadProtectedFileBytesAsync(source));
        Assert.Equal([0x77], await ReadProtectedFileBytesAsync(existingOutput));
        Assert.Equal(ruleBefore, await ReadProtectedFileBytesAsync(rule));
        Assert.Equal(3, Directory.GetFiles(workspace.Root).Length);
        Assert.Empty(Directory.GetDirectories(workspace.Root));
    }

    private static async Task<byte[]> ReadProtectedFileBytesAsync(string path)
    {
        await using FileStream input = File.OpenRead(path);
        using MemoryStream bytes = new();
        await input.CopyToAsync(bytes, TestContext.Current.CancellationToken);
        return bytes.ToArray();
    }
}
