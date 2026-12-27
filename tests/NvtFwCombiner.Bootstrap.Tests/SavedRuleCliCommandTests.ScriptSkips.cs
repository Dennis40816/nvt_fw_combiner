using System.Text;
using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class SavedRuleCliCommandTests
{
    /// <summary>The report records the rule's skipped script without running it or requiring consent.</summary>
    [Fact]
    public async Task RunSkipsTheScriptTheRuleNames()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        (string state, UserScriptIdentity script) = await GeneralMergeCliCommandTests.ConfigureScriptAsync(workspace, resize: false);
        string report = workspace.PathFor("report.json");
        CancellationToken token = TestContext.Current.CancellationToken;

        CliRunResult run = await RunScriptRuleAsync(workspace, state, ["--report", report], WithSkips((script.Name, script.Sha256)));

        Assert.True(run.ExitCode == 0, run.Error);
        Assert.False(File.Exists(workspace.PathFor("ran")));
        byte[] bytes = await File.ReadAllBytesAsync(workspace.PathFor("out.bin"), token);
        Assert.Equal<byte>([2, 3, 0x5A, 0x5A, 4, 5, 0x5A, 1], bytes);
        JsonNode root = JsonNode.Parse(await File.ReadAllTextAsync(report, token))!;
        JsonObject scripts = Assert.IsType<JsonObject>(root["UserScripts"]);
        JsonNode skipped = Assert.Single(scripts["Audit"]!.AsArray())!;
        Assert.Equal("SkippedByRule", skipped["Disposition"]!.GetValue<string>());
        Assert.Equal(script.Name, skipped["Script"]!["Name"]!.GetValue<string>());
        Assert.Equal(script.Sha256, skipped["Script"]!["Sha256"]!.GetValue<string>());
    }

    /// <summary>Only an unskipped script requires an installed interpreter.</summary>
    [Fact]
    public async Task RunNeedsAnInterpreterOnlyWhenTheGlobalRuns()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        (string state, UserScriptIdentity script) = await GeneralMergeCliCommandTests.ConfigureScriptAsync(workspace, resize: false);
        await SetMissingInterpreterAsync(workspace, state);

        CliRunResult selected = await RunScriptRuleAsync(workspace, state, ["--allow-global-scripts"]);
        Assert.Equal(1, selected.ExitCode);
        Assert.Contains("InterpreterNotFound", selected.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(workspace.PathFor("out.bin")));

        CliRunResult skipped = await RunScriptRuleAsync(workspace, state, [], WithSkips((script.Name, script.Sha256)));
        Assert.True(skipped.ExitCode == 0, skipped.Error);
        Assert.False(File.Exists(workspace.PathFor("ran")));
        byte[] published = await File.ReadAllBytesAsync(workspace.PathFor("out.bin"), TestContext.Current.CancellationToken);
        Assert.Equal<byte>([2, 3, 0x5A, 0x5A, 4, 5, 0x5A, 1], published);
    }

    /// <summary>A changed skip takes precedence over a missing interpreter, even with consent.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RunRefusesWhenASkippedScriptHasChanged(bool missingInterpreter)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        (string state, UserScriptIdentity script) = await GeneralMergeCliCommandTests.ConfigureScriptAsync(workspace, resize: false);

        if (missingInterpreter)
        {
            await SetMissingInterpreterAsync(workspace, state);
        }

        CliRunResult run = await RunScriptRuleAsync(workspace, state, ["--allow-global-scripts"],
            WithSkips((script.Name, new string('0', 64))));

        Assert.Equal(1, run.ExitCode);
        Assert.Contains($"'{script.Name}', but its content here has changed", run.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("InterpreterNotFound", run.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(workspace.PathFor("ran")));
        Assert.False(File.Exists(workspace.PathFor("out.bin")));
    }

    private static async Task SetMissingInterpreterAsync(TempWorkspace workspace, string state)
    {
        IUserScriptInterpreterSettingsRepository settings = CompositionHostServices.Create(state).UserScriptInterpreterSettings;
        UserScriptInterpreterSettingsResult.Ready before = Assert.IsType<UserScriptInterpreterSettingsResult.Ready>(
            await settings.ReadInterpreterSettingsAsync(TestContext.Current.CancellationToken));
        _ = Assert.IsType<UserScriptInterpreterSettingsResult.Ready>(await settings.SaveInterpreterSettingsAsync(
            new(new(null, workspace.PathFor("missing.exe")), before.Revision), TestContext.Current.CancellationToken));
    }

    /// <summary>A skip of a script this computer does not have leaves the configured scripts alone.</summary>
    [Fact]
    public async Task RunIgnoresASkippedScriptThatIsNotConfigured()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        (string state, _) = await GeneralMergeCliCommandTests.ConfigureScriptAsync(workspace, resize: false);

        CliRunResult run = await RunScriptRuleAsync(workspace, state, ["--allow-global-scripts"],
            WithSkips(("elsewhere.ps1", new string('0', 64))));

        Assert.True(run.ExitCode == 0, run.Error);
        Assert.Equal("ran", await File.ReadAllTextAsync(workspace.PathFor("ran"), TestContext.Current.CancellationToken));
    }

    /// <summary>Skips survive a rewrite, and an empty list is not written.</summary>
    [Fact]
    public async Task RewritingARuleKeepsSkipsAndOmitsAnEmptyList()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        BuiltInSavedRuleAuthoring authoring = new(CompositionHostServices.CreateBuiltInFirmwareSource());
        string path = await WriteRuleAsync(workspace, WithSkips(("tail.py", new string('a', 64))));
        SavedRuleV3 rule = Assert.IsType<SavedRuleV3>(authoring.InspectSavedRule(path).V3);
        Assert.Equal(new UserScriptIdentity("tail.py", new string('a', 64)), Assert.Single(rule.SkippedGlobalScripts));
        Assert.Null(authoring.WriteSavedRuleV3(rule, out byte[]? bytes));
        string text = Encoding.UTF8.GetString(bytes!);
        Assert.True(JsonNode.DeepEquals(WithSkips(("tail.py", new string('a', 64)))["skippedGlobalScripts"],
            JsonNode.Parse(text)!["skippedGlobalScripts"]));
        Assert.EndsWith("]\n}\n", text, StringComparison.Ordinal);

        Assert.Null(authoring.WriteSavedRuleV3(rule with { SkippedGlobalScripts = [] }, out byte[]? without));
        Assert.DoesNotContain("skippedGlobalScripts", Encoding.UTF8.GetString(without!), StringComparison.Ordinal);
        path = await WriteRuleAsync(workspace, WithSkips());
        Assert.Empty(Assert.IsType<SavedRuleV3>(authoring.InspectSavedRule(path).V3).SkippedGlobalScripts);
    }

    /// <summary>A malformed or repeated skip refuses the whole file.</summary>
    [Theory]
    [InlineData("{}", "$.skippedGlobalScripts")]
    [InlineData("""[{"name":"a.py"}]""", "$.skippedGlobalScripts[0].sha256")]
    [InlineData("""[{"sha256":"0000000000000000000000000000000000000000000000000000000000000000"}]""",
        "$.skippedGlobalScripts[0].name")]
    [InlineData("""[{"name":"a.py","sha256":"0000000000000000000000000000000000000000000000000000000000000000"},{"name":"a.py","sha256":"0000000000000000000000000000000000000000000000000000000000000000"}]""",
        "$.skippedGlobalScripts")]
    public async Task InvalidSkipsRefuseTheFile(string skips, string refusedAt)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        JsonObject json = SmallRule();
        json["skippedGlobalScripts"] = JsonNode.Parse(skips);
        BuiltInSavedRuleAuthoring authoring = new(CompositionHostServices.CreateBuiltInFirmwareSource());

        SavedRuleInspection inspection = authoring.InspectSavedRule(await WriteRuleAsync(workspace, json));

        Assert.Null(inspection.V3);
        Assert.Equal(refusedAt, Assert.Single(inspection.Issues).Path);
    }

    private static JsonObject WithSkips(params (string Name, string Sha256)[] scripts)
    {
        JsonObject json = SmallRule();
        json["skippedGlobalScripts"] = new JsonArray([.. scripts.Select(script =>
            (JsonNode)new JsonObject { ["name"] = script.Name, ["sha256"] = script.Sha256 })]);
        return json;
    }
}
