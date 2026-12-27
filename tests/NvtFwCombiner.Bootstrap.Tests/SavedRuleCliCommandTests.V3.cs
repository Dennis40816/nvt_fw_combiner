using System.Text;
using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class SavedRuleCliCommandTests
{
    private const string ExampleV3 = """
        {
          "schemaVersion": "3.0",
          "name": "NT51929 TP + DP",
          "ic": "NT51929",
          "mode": "customized-merge",
          "output": { "size": "0x40000", "fill": "0xFF" },
          "copies": [
            { "from": "tp", "at": "0x00000", "to": "0x00000", "length": "0x20000" },
            { "from": "dp", "at": "0x00000", "to": "0x20000", "length": "0x20000" }
          ],
          "scripts": []
        }
        """;

    /// <summary>The example preserves all fields and produces canonical bytes without a BOM.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task V3RoundTripsCanonicalBytesAndManualDraft(bool withScript)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        JsonObject json = JsonNode.Parse(ExampleV3)!.AsObject();
        if (withScript)
        {
            json["name"] = "測試 + DP";
            json["scripts"]!.AsArray().Add(new JsonObject { ["name"] = "check.py", ["sha256"] = new string('a', 64) });
        }

        string path = await WriteRuleAsync(workspace, json);
        BuiltInSavedRuleAuthoring authoring = new(CompositionHostServices.CreateBuiltInFirmwareSource());
        SavedRuleV3 rule = Assert.IsType<SavedRuleV3>(authoring.InspectSavedRule(path).V3);
        Assert.Null(authoring.WriteSavedRuleV3(rule, out byte[]? bytes));
        Assert.NotNull(bytes);
        string text = Encoding.UTF8.GetString(bytes);
        Assert.StartsWith("{\n  \"schemaVersion\": \"3.0\",\n  \"name\": \"", text, StringComparison.Ordinal);
        Assert.Contains(rule.Name, text, StringComparison.Ordinal);
        Assert.DoesNotContain("\r", text, StringComparison.Ordinal);
        Assert.EndsWith("]\n}\n", text, StringComparison.Ordinal);
        Assert.True(JsonNode.DeepEquals(json, JsonNode.Parse(text)));
        await File.WriteAllBytesAsync(path, bytes, TestContext.Current.CancellationToken);
        SavedRuleV3 again = Assert.IsType<SavedRuleV3>(authoring.InspectSavedRule(path).V3);
        Assert.Null(authoring.WriteSavedRuleV3(again, out byte[]? repeated));
        Assert.Equal(bytes, repeated);
        Assert.NotNull(authoring.WriteSavedRuleV3(rule with { Ic = "unknown" }, out byte[]? rejected));
        Assert.Null(rejected);

        string tp = workspace.PathFor("first.bin");
        string dp = workspace.PathFor("second.bin");
        ParsedCliOptions options = new(
            new Dictionary<string, string> { ["--size"] = "0x40000", ["--fill"] = "0xff" },
            new Dictionary<string, List<string>> { ["--mapping"] = [$"0+0+0x20000={tp}", $"0+0x20000+0x20000={dp}"] },
            new HashSet<string>());
        Assert.True(MergeCliCommandHandler.TryCreateGeneralMergeDraft(
            BootstrapTestHost.Services.GeneralAuthoring, options, TextWriter.Null, out GeneralMergeDraftState? manual));
        Assert.Null(rule.ToDraft(new Dictionary<string, string> { ["tp"] = tp, ["dp"] = dp }, out GeneralMergeDraftState? bound));
        Assert.NotNull(bound);
        Assert.Equal(manual!.OutputInitializer, bound.OutputInitializer);
        Assert.True(manual.Mappings.HasSameValue(bound.Mappings));
    }

    /// <summary>Numbers are normalized independently of the user's spelling.</summary>
    [Fact]
    public async Task V3NormalizesHexAndRejectsInvalidLayoutsBeforeWriting()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        JsonObject json = JsonNode.Parse(ExampleV3)!.AsObject();
        json["output"]!["size"] = "0x00040000";
        json["output"]!["fill"] = "0xa";
        json["copies"]![0]!["at"] = "0x1f";
        json["copies"]![0]!["length"] = "0x1";
        string path = await WriteRuleAsync(workspace, json);
        BuiltInSavedRuleAuthoring authoring = new(CompositionHostServices.CreateBuiltInFirmwareSource());
        SavedRuleV3 rule = Assert.IsType<SavedRuleV3>(authoring.InspectSavedRule(path).V3);
        Assert.Null(authoring.WriteSavedRuleV3(rule, out byte[]? bytes));
        Assert.NotNull(bytes);
        json["output"]!["size"] = "0x40000";
        json["output"]!["fill"] = "0x0A";
        json["copies"]![0]!["at"] = "0x0001F";
        json["copies"]![0]!["length"] = "0x00001";
        Assert.True(JsonNode.DeepEquals(json, JsonNode.Parse(bytes)));

        var empty = new GeneralMergeDraftState(rule.Layout.OutputInitializer, new GeneralMappingDraftState([]));
        SavedRuleValidationIssue? issue = authoring.WriteSavedRuleV3(rule with { Layout = empty }, out byte[]? refused);
        Assert.Equal("$.copies", issue!.Path);
        Assert.Null(refused);
    }

    /// <summary>Both commands inspect without requiring a BIN or a script installation.</summary>
    [Theory]
    [InlineData("validate")]
    [InlineData("mappings")]
    public async Task V3PrintsSummaryAndSlotFragments(string action)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        JsonObject json = JsonNode.Parse(ExampleV3)!.AsObject();
        json["scripts"]!.AsArray().Add(new JsonObject { ["name"] = "check.py", ["sha256"] = new string('b', 64) });
        string path = await WriteRuleAsync(workspace, json);
        CliRunResult result = await RunCliAsync(["saved-rule", action, path]);

        Assert.Equal(0, result.ExitCode);
        Assert.Empty(result.Error);
        foreach (string line in new[] { "Name: NT51929 TP + DP", "IC: NT51929", "Mode: customized-merge",
            "Output size: 0x40000", "Fill: 0xFF", "Slots: tp, dp", "Copies: 2", "Scripts: 1", "does not run them yet" })
        {
            Assert.Contains(line, result.Output, StringComparison.Ordinal);
        }

        if (action == "mappings")
        {
            Assert.Contains("customized-merge-map-1: tp", result.Output, StringComparison.Ordinal);
            Assert.Contains("--mapping 0x0+0x0+0x20000=<tp>", result.Output, StringComparison.Ordinal);
            Assert.Contains("--mapping 0x0+0x20000+0x20000=<dp>", result.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>Refusals retain stable categories and point to the offending field or row.</summary>
    [Theory]
    [InlineData("\"3.0\"", "\"3.1\"", "$.schemaVersion", "saved-rule.schema-version.unsupported")]
    [InlineData("\"3.0\"", "\"4\"", "$.schemaVersion", "needs a newer NFC")]
    [InlineData("\"3.0\"", "\"2.5\"", "$.schemaVersion", "saved-rule.schema-version.unsupported")]
    [InlineData("\"3.0\"", "3", "$.schemaVersion", "saved-rule.schema-version.unsupported")]
    [InlineData("\"name\":", "\"name\":\"a\",\"name\":", "$.name", "Duplicate property")]
    [InlineData("\"name\":", "\"parentBinding\":{},\"name\":", "$.parentBinding", "newer NFC")]
    [InlineData("\"NT51929\"", "\"unknown\"", "$.ic", "saved-rule.ic.unavailable")]
    [InlineData("\"customized-merge\"", "\"general-merge\"", "$.mode")]
    [InlineData("\"NT51929 TP + DP\"", "null", "$.name", "saved-rule.string.required")]
    [InlineData(", \"fill\": \"0xFF\"", "", "$.output.fill")]
    [InlineData("\"0xFF\"", "\"\"", "$.output.fill")]
    [InlineData("\"0xFF\"", "\"0xFG\"", "$.output.fill")]
    [InlineData("\"0xFF\"", "\"0XFF\"", "$.output.fill")]
    [InlineData("\"0xFF\"", "255", "$.output.fill")]
    [InlineData("\"0xFF\"", "\"0xFF\", \"path\": \"out.bin\"", "$.output.path", "newer NFC")]
    [InlineData("\"0xFF\"", "\"0x100\"", "$.output.fill", "fill-byte-invalid")]
    [InlineData("\"0x40000\"", "262144", "$.output.size")]
    [InlineData("\"0x40000\"", "\"262144\"", "$.output.size")]
    [InlineData("\"0x40000\"", "\"0x0\"", "$.output.size", "capacity-invalid")]
    [InlineData("\"0x40000\"", "\"0x80000000\"", "$.output.size", "capacity-unsupported")]
    [InlineData("\"0x40000\"", "\"0x30000\"", "$.copies[1]", "target-out-of-bounds")]
    [InlineData("\"to\": \"0x20000\"", "\"to\": \"0x1\"", "$.copies[1]", "target-intersection")]
    [InlineData("\"at\": \"0x00000\"", "\"at\": \"0x7FFFFFFFFFFFFFFF\"", "$.copies[0]", "range-invalid")]
    [InlineData("\"length\": \"0x20000\"", "\"length\": \"0x0\"", "$.copies[0]", "range-invalid")]
    [InlineData("\"tp\"", "\"-tp\"", "$.copies[0].from", "slot.invalid")]
    [InlineData("\"tp\"", "\"t=p\"", "$.copies[0].from", "slot.invalid")]
    [InlineData("\"tp\"", "\"檔案\"", "$.copies[0].from", "slot.invalid")]
    [InlineData("\"length\": \"0x20000\"", "\"length\": \"0x20000\", \"length\": \"0x1\"", "$.copies[0].length", "Duplicate property")]
    [InlineData("[]", "null", "$.scripts")]
    [InlineData("[]", "[{\"name\":\"check.py\",\"sha256\":\"abc\"}]", "$.scripts[0].sha256")]
    [InlineData("[]", "[{\"name\":\"../x.py\",\"sha256\":\"abc\"}]", "$.scripts[0].name")]
    [InlineData("[]", "[{\"name\":\"x.py\",\"sha256\":\"abc\",\"body\":\"x\"}]", "$.scripts[0].body", "newer NFC")]
    [InlineData("[]", "[],", "$", "saved-rule.json.invalid")]
    [InlineData("[]", "[] /* comment */", "$", "saved-rule.json.invalid")]
    public async Task V3RefusesInvalidDocuments(string original, string replacement, string location,
        string detail = "saved-rule.v3.contract-invalid")
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string path = workspace.PathFor("rule.json");
        await File.WriteAllTextAsync(path, ExampleV3.Replace(original, replacement, StringComparison.Ordinal),
            TestContext.Current.CancellationToken);

        CliRunResult result = await RunCliAsync(["saved-rule", "validate", path]);

        Assert.Equal(1, result.ExitCode);
        Assert.Empty(result.Output);
        Assert.Contains(" at " + location + ":", result.Error, StringComparison.Ordinal);
        Assert.Contains(detail, result.Error, StringComparison.Ordinal);
    }

    /// <summary>A UTF-16 file with a byte order mark is still read as 2.0 and is refused as 3.0.</summary>
    [Fact]
    public async Task OnlyV3RequiresUtf8()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string v2 = workspace.PathFor("v2.json");
        string v3 = workspace.PathFor("v3.json");
        await File.WriteAllTextAsync(v2, ValidGeneralMergeV2RuleObject().ToJsonString(),
            Encoding.Unicode, TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(v3, ExampleV3, Encoding.Unicode, TestContext.Current.CancellationToken);

        CliRunResult retired = await RunCliAsync(["saved-rule", "validate", v2]);
        CliRunResult refused = await RunCliAsync(["saved-rule", "validate", v3]);

        Assert.Equal(1, retired.ExitCode);
        Assert.Contains(V2RetiredMessage, retired.Error, StringComparison.Ordinal);
        Assert.Equal(1, refused.ExitCode);
        Assert.Contains("saved-rule.json.invalid", refused.Error, StringComparison.Ordinal);
        Assert.Empty(refused.Output);
    }

    /// <summary>Required arrays, minimum file length and exact script hashes are checked before binding.</summary>
    [Theory]
    [InlineData("empty", "$.copies", "saved-rule.copies.empty")]
    [InlineData("missing", "$.scripts", "saved-rule.v3.contract-invalid")]
    [InlineData("uppercase", "$.scripts[0].sha256", "saved-rule.v3.contract-invalid")]
    [InlineData("file", "$.copies[0]", "general.admission.file-size-exceeded")]
    public async Task V3ChecksUnboundInputs(string scenario, string location, string code)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        JsonObject json = JsonNode.Parse(ExampleV3)!.AsObject();
        switch (scenario)
        {
            case "empty":
                json["copies"]!.AsArray().Clear();
                break;
            case "missing":
                _ = json.Remove("scripts");
                break;
            case "uppercase":
                json["scripts"]!.AsArray().Add(new JsonObject { ["name"] = "x.py", ["sha256"] = new string('A', 64) });
                break;
            case "file":
                json["copies"]![0]!["at"] = "0x7fffffff";
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(scenario));
        }

        string path = await WriteRuleAsync(workspace, json);
        CliRunResult result = await RunCliAsync(["saved-rule", "mappings", path]);
        Assert.Equal(1, result.ExitCode);
        Assert.Contains($"{code} at {location}:", result.Error, StringComparison.Ordinal);
        Assert.Empty(result.Output);
    }
}
