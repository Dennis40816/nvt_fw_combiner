using System.Text.Json.Nodes;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class SavedRuleCliCommandTests
{
    private static JsonObject SmallRule()
    {
        JsonObject rule = JsonNode.Parse(ExampleV3)!.AsObject();
        rule["output"] = new JsonObject { ["size"] = "0x8", ["fill"] = "0x5A" };
        rule["copies"] = JsonNode.Parse("""
            [
              { "from": "tp", "at": "0x1", "to": "0x0", "length": "0x2" },
              { "from": "dp", "at": "0x0", "to": "0x4", "length": "0x2" },
              { "from": "tp", "at": "0x0", "to": "0x7", "length": "0x1" }
            ]
            """);
        return rule;
    }

    /// <summary>Saved Rule execution forwards the footer option through Customized Merge.</summary>
    [Fact]
    public async Task RunWithFooterPreservesPayloadAndUsesMarkedName()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string rule = await WriteRuleAsync(workspace, SmallRule());
        string tp = workspace.Write("tp.bin", [1, 2, 3]);
        string dp = workspace.Write("dp.bin", [4, 5]);
        CliRunResult run = await RunCliAsync(["run", rule, "--slot", $"tp={tp}", "--slot", $"dp={dp}",
            "--inx-footer", "checksum32", "--output", workspace.PathFor("out.bin")]);

        Assert.True(run.ExitCode == 0, run.Error);
        byte[] bytes = await File.ReadAllBytesAsync(workspace.PathFor("out_INX.bin"), TestContext.Current.CancellationToken);
        Assert.Equal(24, bytes.Length);
        Assert.Equal<byte>([2, 3, 0x5A, 0x5A, 4, 5, 0x5A, 1], bytes[..8]);
        Assert.Equal<byte>([0xE3, 0xFE, 0xFF, 0xFF, 0, 0, 0, 0], bytes[^8..]);
        Assert.False(File.Exists(workspace.PathFor("out.bin")));
    }

    /// <summary>One binding feeds both TP copies and leaves the same gaps as manual mappings.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RunMatchesManualBuildAndWritesReport(bool bundle)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string rule = await WriteRuleAsync(workspace, SmallRule());
        string tp = workspace.Write("tp=first.bin", [1, 2, 3]);
        string dp = workspace.Write("dp.bin", [4, 5]);
        string manual = workspace.PathFor("manual.bin");
        string output = workspace.PathFor("out.bin");
        string report = workspace.PathFor("report.json");
        string[] destination = bundle
            ? ["--bundle-parent", workspace.Root, "--bundle-name", "delivery"]
            : ["--output", output];
        CancellationToken token = TestContext.Current.CancellationToken;

        CliRunResult build = await RunCliAsync(["customized-merge", "build", "--profile", "NT51929",
            "--size", "0x8", "--fill", "0x5A", "--mapping", $"1+0+2={tp}", "--mapping", $"0+4+2={dp}",
            "--mapping", $"0+7+1={tp}", "--output", manual]);
        CliRunResult run = await RunCliAsync(["run", rule, "--slot", $"dp={dp}",
            "--slot", $"tp={Path.GetRelativePath(Environment.CurrentDirectory, tp)}",
            .. destination, "--report", report]);

        Assert.Equal(0, build.ExitCode);
        Assert.Equal(0, run.ExitCode);
        JsonNode root = JsonNode.Parse(await File.ReadAllTextAsync(report, token))!;
        if (bundle)
        {
            string name = root["BundleDelivery"]!["Artifacts"]![0]!["DeliveredFileName"]!.GetValue<string>();
            output = Path.Combine(workspace.Root, "delivery", name);
        }

        byte[] bytes = await File.ReadAllBytesAsync(output, token);
        Assert.Equal(await File.ReadAllBytesAsync(manual, token), bytes);
        Assert.Equal([2, 3, 0x5A, 0x5A, 4, 5, 0x5A, 1], bytes);
        Assert.Equal("customized-merge", root["ExperienceId"]!.GetValue<string>());
        Assert.Equal(3, root["Operations"]!.AsArray().Count);
        Assert.Equal(0x5A, root["ImageInitialization"]!["FillByte"]!.GetValue<int>());
    }

    /// <summary>Real source lengths are checked after binding the rule.</summary>
    [Fact]
    public async Task RunRefusesShortInputBeforeDelivery()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string rule = await WriteRuleAsync(workspace, SmallRule());
        string tp = workspace.Write("tp.bin", [1, 2]);
        string dp = workspace.Write("dp.bin", [4, 5]);
        string output = workspace.PathFor("out.bin");
        CliRunResult run = await RunCliAsync(["run", rule, "--slot", $"tp={tp}", "--slot", $"dp={dp}", "--output", output]);
        Assert.Equal(1, run.ExitCode);
        Assert.Contains("general.admission.source-out-of-bounds", run.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(output));
    }

    /// <summary>Unusable documents retain the inspection diagnostics.</summary>
    [Theory]
    [InlineData(false, "saved-rule.file-not-found")]
    [InlineData(true, "saved-rule.copies.empty")]
    public async Task RunReportsValidationIssues(bool exists, string code)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        JsonObject json = SmallRule();
        json["copies"]!.AsArray().Clear();
        string rule = exists ? await WriteRuleAsync(workspace, json) : workspace.PathFor("missing.json");
        string output = workspace.PathFor("out.bin");
        CliRunResult validate = await RunCliAsync(["saved-rule", "validate", rule]);
        CliRunResult run = await RunCliAsync(["run", rule, "--output", output]);
        Assert.Equal(1, run.ExitCode);
        Assert.Equal(validate.Error, run.Error);
        Assert.Contains(code, run.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(output));
    }

    /// <summary>Neither valid nor invalid v2 documents can be built.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RunRefusesV2WithoutConversion(bool valid)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        JsonObject json = WithCurrentGeneralMergeParent(ValidGeneralMergeV2RuleObject());
        if (!valid)
        {
            _ = json.Remove("parentBinding");
        }

        string rule = await WriteRuleAsync(workspace, json);
        string output = workspace.PathFor("out.bin");
        CliRunResult run = await RunCliAsync(["run", rule, "--output", output]);
        Assert.Equal(1, run.ExitCode);
        Assert.Contains("1.3.0 does not convert Saved Rule 2.0 files, save the rule again as schema 3.0.", run.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(output));
    }

    /// <summary>Invalid arguments never reach BIN inspection.</summary>
    [Theory]
    [InlineData("Missing slots: tp, dp")]
    [InlineData("Missing slots: dp", "--slot", "tp=a.bin")]
    [InlineData("Unknown slot 'TP'. Rule slots: tp, dp", "--slot", "TP=a.bin")]
    [InlineData("duplicate slot 'tp'", "--slot", "tp=a.bin", "--slot", "tp=b.bin")]
    [InlineData("name=path", "--slot", "tp")]
    [InlineData("name=path", "--slot", "=a.bin")]
    [InlineData("name=path", "--slot", "tp=")]
    [InlineData("unknown option", "preview")]
    [InlineData("unknown option", "--profile", "NT51929")]
    [InlineData("unknown option", "--size", "8")]
    [InlineData("unknown option", "--fill", "0")]
    [InlineData("unknown option", "--mapping", "0+0+1=a.bin")]
    [InlineData("--bundle-parent cannot be combined", "--bundle-parent", ".")]
    [InlineData("--bundle-name requires", "--bundle-name", "folder")]
    public async Task RunRejectsInvalidArguments(string diagnostic, params string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        using TempWorkspace workspace = TempWorkspace.Create();
        string rule = await WriteRuleAsync(workspace, SmallRule());
        string output = workspace.PathFor("out.bin");
        CliRunResult run = await RunCliAsync(["run", rule, .. args, "--output", output]);
        Assert.Equal(64, run.ExitCode);
        Assert.StartsWith("error: ", run.Error, StringComparison.Ordinal);
        Assert.Contains(diagnostic, run.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(output));
    }

    /// <summary>Scripts block the build even when the BINs cannot be opened.</summary>
    [Fact]
    public async Task RunNamesScriptsBeforeReadingInputs()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        JsonObject json = SmallRule();
        foreach (string name in new[] { "first.py", "second.py" })
        {
            json["scripts"]!.AsArray().Add(new JsonObject { ["name"] = name, ["sha256"] = new string('a', 64) });
        }
        string rule = await WriteRuleAsync(workspace, json);
        string output = workspace.PathFor("out.bin");
        CliRunResult run = await RunCliAsync(["run", rule, "--slot", $"tp={workspace.PathFor("a.bin")}",
            "--slot", $"dp={workspace.PathFor("b.bin")}", "--output", output]);
        Assert.Equal(1, run.ExitCode);
        Assert.Contains("first.py, second.py", run.Error, StringComparison.Ordinal);
        Assert.Contains("cannot run Saved Rule scripts", run.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(output));
    }

    /// <summary>Both destinations protect the original JSON as an immutable input.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RunProtectsRuleFromOutputAndReport(bool report)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string rule = await WriteRuleAsync(workspace, SmallRule());
        byte[] before = await File.ReadAllBytesAsync(rule, TestContext.Current.CancellationToken);
        string tp = workspace.Write("tp.bin", [1, 2, 3]);
        string dp = workspace.Write("dp.bin", [4, 5]);
        string output = workspace.PathFor("out.bin");
        string[] destination = report ? ["--output", output, "--report", rule] : ["--output", rule];
        CliRunResult run = await RunCliAsync(["run", rule, "--slot", $"tp={tp}", "--slot", $"dp={dp}", .. destination]);
        Assert.Equal(70, run.ExitCode);
        Assert.Contains("must not overwrite", run.Error, StringComparison.Ordinal);
        Assert.Equal(before, await File.ReadAllBytesAsync(rule, TestContext.Current.CancellationToken));
        Assert.False(File.Exists(output));
    }
}
