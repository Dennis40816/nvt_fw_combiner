using System.Text.Json.Nodes;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class SavedRuleCliCommandTests
{
    /// <summary>Without consent or a skip, Saved Rule run names the configured global and runs nothing.</summary>
    [Fact]
    public async Task RunWithAGlobalScriptStopsWithoutConsentOrSkip()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        (string state, UserScriptIdentity script) = await GeneralMergeCliCommandTests.ConfigureScriptAsync(workspace, resize: false);

        CliRunResult run = await RunScriptRuleAsync(workspace, state, []);

        Assert.Equal(1, run.ExitCode);
        Assert.Contains(script.Name, run.Error, StringComparison.Ordinal);
        Assert.Contains("--allow-global-scripts", run.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(workspace.PathFor("ran")));
        Assert.False(File.Exists(workspace.PathFor("out.bin")));
    }

    /// <summary>A skipped global needs no consent on Saved Rule run, so the script does not run.</summary>
    [Fact]
    public async Task RunSkippingTheGlobalScriptNeedsNoConsentAndRunsNothing()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        (string state, UserScriptIdentity script) = await GeneralMergeCliCommandTests.ConfigureScriptAsync(workspace, resize: false);

        CliRunResult run = await RunScriptRuleAsync(workspace, state, ["--skip-global-script", $"{script.Name}={script.Sha256}"]);

        Assert.True(run.ExitCode == 0, run.Error);
        Assert.False(File.Exists(workspace.PathFor("ran")));
        byte[] bytes = await File.ReadAllBytesAsync(workspace.PathFor("out.bin"), TestContext.Current.CancellationToken);
        Assert.Equal<byte>([2, 3, 0x5A, 0x5A, 4, 5, 0x5A, 1], bytes);
    }

    /// <summary>A stale skip must not let the consent flag run the script it was meant to hold back.</summary>
    [Fact]
    public async Task RunWithAStaleSkipIsAUsageErrorEvenWithConsent()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        (string state, UserScriptIdentity script) = await GeneralMergeCliCommandTests.ConfigureScriptAsync(workspace, resize: false);

        CliRunResult run = await RunScriptRuleAsync(workspace, state,
            ["--allow-global-scripts", "--skip-global-script", $"{script.Name}={new string('0', 64)}"]);

        Assert.Equal(64, run.ExitCode);
        Assert.Contains("matches no configured global script", run.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(workspace.PathFor("ran")));
        Assert.False(File.Exists(workspace.PathFor("out.bin")));
    }

    private static async Task<CliRunResult> RunScriptRuleAsync(
        TempWorkspace workspace, string state, string[] flags, JsonObject? json = null)
    {
        string rule = await WriteRuleAsync(workspace, json ?? SmallRule());
        string tp = workspace.Write("tp.bin", [1, 2, 3]);
        string dp = workspace.Write("dp.bin", [4, 5]);
        using StringWriter output = new();
        using StringWriter error = new();
        int exit = await CliApplication.RunAsync(
            ["run", rule, "--slot", $"tp={tp}", "--slot", $"dp={dp}", "--output", workspace.PathFor("out.bin"), .. flags],
            output, error, () => state, TestContext.Current.CancellationToken);
        return new(exit, output.ToString(), error.ToString());
    }
}
