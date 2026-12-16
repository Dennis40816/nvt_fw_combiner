using System.Text.Json;
using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.Infrastructure.Composition.SavedRuleIssueCodes;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class SavedRuleCliCommandTests
{
    /// <summary>Both inspection commands retain the original document hash.</summary>
    [Theory]
    [InlineData("validate")]
    [InlineData("mappings")]
    public async Task CustomizedMergeReadsThePreRenameIcRuleAndKeepsItsContentHash(string action)
    {
        using var workspace = TempWorkspace.Create();
        JsonObject json = ValidGeneralMergeV2RuleObject();
        json["sourceExperienceId"] = "general-merge";
        const string previous = "69eb8d333849c343893e3af687e9e411fc539d283bab03e4237b6255d29ac81b";
        json["parentBinding"] = new JsonObject
        {
            ["bundleId"] = "ic-files-nt51950",
            ["bundleVersion"] = "1.0.0",
            ["bundleContentHash"] = previous,
            ["profileId"] = "nt51950-general-merge-logical-candidate",
            ["profileVersion"] = "0.1.0",
            ["profileContentHash"] = previous,
            ["familyId"] = "nt51950-nt51951-dp-perspective",
            ["familyVersion"] = "1.0.0",
            ["familyContentHash"] = previous,
            ["mapId"] = "logical-output",
        };
        string rule = await WriteRuleAsync(workspace, json);
        string hash = SavedCompositionRuleV2ContentHasher.Calculate(JsonSerializer.SerializeToElement(json));

        CliRunResult result = await RunCliAsync(["saved-rule", action, rule]);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains($"Content SHA256: {hash}", result.Output, StringComparison.Ordinal);
        Assert.Contains("nt51950-customized-merge-logical-candidate", result.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("general-merge", result.Output, StringComparison.Ordinal);
        Assert.Equal(json.ToJsonString(), await File.ReadAllTextAsync(rule, TestContext.Current.CancellationToken));
    }

    /// <summary>Headless v2 validation reports canonical identity without granting import trust.</summary>
    [Fact]
    public async Task SavedRuleValidateV2ReportsCanonicalUntrustedDraftIdentity()
    {
        using var workspace = TempWorkspace.Create();
        JsonObject json = WithCurrentGeneralMergeParent(ValidGeneralMergeV2RuleObject());
        string expectedHash = SavedCompositionRuleV2ContentHasher.Calculate(
            JsonSerializer.SerializeToElement(json));
        string rule = await WriteRuleAsync(workspace, json);

        CliRunResult result = await RunCliAsync(["saved-rule", "validate", rule]);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("Rule: copy-display-window 1.0.0", result.Output, StringComparison.Ordinal);
        Assert.Contains($"Content SHA256: {expectedHash}", result.Output, StringComparison.Ordinal);
        Assert.Contains("Lifecycle: Draft", result.Output, StringComparison.Ordinal);
        Assert.Contains("Trusted: False", result.Output, StringComparison.Ordinal);
        Assert.Contains(
            $"Parent: {json["parentBinding"]!["bundleId"]!.GetValue<string>()} / {json["parentBinding"]!["profileId"]!.GetValue<string>()}",
            result.Output,
            StringComparison.Ordinal);
    }

    /// <summary>Headless v2 mapping projection reuses the canonical General mapping draft.</summary>
    [Fact]
    public async Task SavedRuleMappingsV2PrintsCanonicalGeneralMergeFragment()
    {
        using var workspace = TempWorkspace.Create();
        string rule = await WriteRuleAsync(workspace, WithCurrentGeneralMergeParent(ValidGeneralMergeV2RuleObject()));

        CliRunResult result = await RunCliAsync(["saved-rule", "mappings", rule]);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains(
            "--mapping 0x0+0x1+0x1=<source-bin>",
            result.Output,
            StringComparison.Ordinal);
    }

    /// <summary>Validation rejects v2 documents outside the complete reviewed contract.</summary>
    [Theory]
    [InlineData("missing-governance", "saved-rule.v2.contract-invalid")]
    [InlineData("invalid-rule-id", "saved-rule.v2.contract-invalid")]
    [InlineData("invalid-rule-version", "saved-rule.v2.contract-invalid")]
    [InlineData("unsupported-promotion", "saved-rule.v2.parent-narrowing-invalid")]
    [InlineData("blocking-promotion-debt", "saved-rule.v2.parent-narrowing-invalid")]
    [InlineData("empty-reviewers", "saved-rule.v2.parent-narrowing-invalid")]
    [InlineData("empty-evidence", "saved-rule.v2.contract-invalid")]
    [InlineData("unknown-parent-binding-property", "saved-rule.v2.contract-invalid")]
    [InlineData("unknown-slot-template-property", "saved-rule.v2.contract-invalid")]
    [InlineData("unknown-mapping-fragment-property", "saved-rule.v2.contract-invalid")]
    [InlineData("unknown-source-slot-property", "saved-rule.v2.contract-invalid")]
    [InlineData("unknown-source-range-property", "saved-rule.v2.contract-invalid")]
    [InlineData("unknown-access-envelope-property", "saved-rule.v2.contract-invalid")]
    [InlineData("unknown-slot-role", "saved-rule.v2.parent-narrowing-invalid")]
    [InlineData("unsupported-slot-cardinality", "saved-rule.v2.parent-narrowing-invalid")]
    [InlineData("broadened-slot-extension", "saved-rule.v2.parent-narrowing-invalid")]
    [InlineData("unknown-validation-reference", "saved-rule.v2.parent-narrowing-invalid")]
    [InlineData("missing-initializer", "saved-rule.v2.contract-invalid")]
    [InlineData("invalid-fill", "saved-rule.v2.contract-invalid")]
    [InlineData("unknown-initializer-property", "saved-rule.v2.contract-invalid")]
    public async Task SavedRuleValidateRequiresCompleteGeneralMergeV2Admission(
        string mutation,
        string expectedIssueCode)
    {
        using var workspace = TempWorkspace.Create();
        JsonObject json = WithCurrentGeneralMergeParent(ValidGeneralMergeV2RuleObject());
        switch (mutation)
        {
            case "missing-governance":
                _ = json.Remove("owner");
                break;
            case "invalid-rule-id":
                json["ruleId"] = "Invalid Rule Id";
                break;
            case "invalid-rule-version":
                json["ruleVersion"] = "1";
                break;
            case "unsupported-promotion":
                json["promotion"]!["stage"] = "supported";
                break;
            case "blocking-promotion-debt":
                json["promotion"]!["blockers"] = new JsonArray(new JsonObject
                {
                    ["blockerId"] = "mapping-review",
                    ["kind"] = "mapping",
                    ["reason"] = "Mapping review remains open.",
                    ["evidenceRefs"] = new JsonArray("initializer-evidence"),
                });
                break;
            case "empty-reviewers":
                json["reviewers"] = new JsonArray();
                break;
            case "empty-evidence":
                json["evidenceRefs"] = new JsonArray();
                break;
            case "unknown-parent-binding-property":
                json["parentBinding"]!["unexpected"] = true;
                break;
            case "unknown-slot-template-property":
                json["slotTemplates"]![0]!["unexpected"] = true;
                break;
            case "unknown-mapping-fragment-property":
                json["mappingFragments"]![0]!["unexpected"] = true;
                break;
            case "unknown-source-slot-property":
                json["mappingFragments"]![0]!["sourceSlot"]!["unexpected"] = true;
                break;
            case "unknown-source-range-property":
                json["mappingFragments"]![0]!["sourceRange"]!["unexpected"] = true;
                break;
            case "unknown-access-envelope-property":
                json["accessEnvelope"]!["unexpected"] = true;
                break;
            case "unknown-slot-role":
                json["slotTemplates"]![0]!["role"] = "other-source";
                break;
            case "unsupported-slot-cardinality":
                json["slotTemplates"]![0]!["cardinality"] = "many";
                break;
            case "broadened-slot-extension":
                json["slotTemplates"]![0]!["acceptedExtensions"] =
                    new JsonArray(".bin", ".hex");
                break;
            case "unknown-validation-reference":
                json["validationRuleIds"] = new JsonArray("not-in-parent");
                break;
            case "missing-initializer":
                _ = json.Remove("imageInitialization");
                break;
            case "invalid-fill":
                json["imageInitialization"]!["fillByte"] = 256;
                break;
            case "unknown-initializer-property":
                json["imageInitialization"]!["unexpected"] = true;
                break;
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(mutation),
                    mutation,
                    "Unknown test mutation.");
        }

        string rule = await WriteRuleAsync(workspace, json);

        CliRunResult result = await RunCliAsync(["saved-rule", "validate", rule]);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(expectedIssueCode, result.Error, StringComparison.Ordinal);
    }

    /// <summary>Rejects processor-dependent Customized Merge saved rules until processor fragments are actually supported.</summary>
    [Fact]
    public async Task SavedRuleValidateRejectsProcessorDependentSavedRule()
    {
        using var workspace = TempWorkspace.Create();
        JsonObject json = WithCurrentGeneralMergeParent(ValidGeneralMergeV2RuleObject());
        json["processorStageIds"] = new JsonArray("crc-v1");
        string rule = await WriteRuleAsync(workspace, json);

        CliRunResult result = await RunCliAsync(["saved-rule", "validate", rule]);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(ProcessorDependencyUnsupported, result.Error, StringComparison.Ordinal);
    }

    /// <summary>Rejects a v2 access envelope that broadens the logical General output.</summary>
    [Fact]
    public async Task SavedRuleValidateRejectsBroadenedV2AccessEnvelope()
    {
        using var workspace = TempWorkspace.Create();
        JsonObject json = WithCurrentGeneralMergeParent(ValidGeneralMergeV2RuleObject());
        json["accessEnvelope"]!["allowedRegionIds"] =
            new JsonArray("general-output", "other-output");
        string rule = await WriteRuleAsync(workspace, json);

        CliRunResult result = await RunCliAsync(["saved-rule", "validate", rule]);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(
            MappingRowTargetRegionUnsupported,
            result.Error,
            StringComparison.Ordinal);
    }

    /// <summary>Rejects a schema-valid mapping ceiling that cannot be represented by runtime admission.</summary>
    [Fact]
    public async Task SavedRuleValidateRejectsMappingCeilingOutsideRuntimeIntegerRange()
    {
        using var workspace = TempWorkspace.Create();
        JsonObject json = WithCurrentGeneralMergeParent(ValidGeneralMergeV2RuleObject());
        json["accessEnvelope"]!["maximumMappingCount"] = 2147483648L;
        string rule = await WriteRuleAsync(workspace, json);

        CliRunResult result = await RunCliAsync(["saved-rule", "validate", rule]);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(RangeOverflow, result.Error, StringComparison.Ordinal);
    }

    /// <summary>Requires a saved-rule compatibility envelope to match IC, derived profile id, and mode.</summary>
    [Theory]
    [InlineData("profileId", "nt51951-customized-merge-logical-candidate", V2ParentNarrowingInvalid)]
    [InlineData("bundleContentHash", "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb", V2ParentNarrowingInvalid)]
    [InlineData("sourceExperienceId", "general-replace", V2ContractInvalid)]
    public async Task SavedRuleValidateRequiresFullGeneralMergeParentIdentity(
        string propertyName,
        string incompatibleId,
        string expectedError)
    {
        using var workspace = TempWorkspace.Create();
        JsonObject json = WithCurrentGeneralMergeParent(ValidGeneralMergeV2RuleObject());
        if (propertyName is "profileId" or "bundleContentHash")
        {
            json["parentBinding"]![propertyName] = incompatibleId;
        }
        else
        {
            json[propertyName] = incompatibleId;
        }

        string rule = await WriteRuleAsync(workspace, json);

        CliRunResult result = await RunCliAsync(["saved-rule", "validate", rule]);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(expectedError, result.Error, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Both usage surfaces advertise manual Customized Merge mappings and omit retired options.</summary>
    [Fact]
    public async Task GeneralMergeHelpShowsOnlyManualMappings()
    {
        CliRunResult global = await RunCliAsync(["--help"]);
        CliRunResult merge = await RunCliAsync(["customized-merge"]);

        Assert.Equal(0, global.ExitCode);
        Assert.Equal(64, merge.ExitCode);
        const string runUsage = "nvt_fw_combiner run <rule.json> --slot <name>=<path> [--slot ...] [--output <path> | --bundle-parent <existing-directory> [--bundle-name <plain-folder-name>]] [--report <path>]";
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
