using System.Text.Json;
using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.Bootstrap.Tests.BootstrapTestData;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class ReplaceCliCommandTests
{
    /// <summary>Saved Rule v2 DP mappings execute through the exact Parent and shared Replace engine.</summary>
    [Fact]
    public async Task Nt51926GeneralReplaceSavedRuleBuildUsesExactParent()
    {
        using var workspace = TempWorkspace.Create();
        byte[] baseBytes = CreatePattern(0x40000, 0x26);
        string reference = workspace.Write("reference.bin", baseBytes);
        string source = workspace.Write("dp-source.bin", [0xA5, 0x5A]);
        string rule = await WriteGeneralReplaceRuleAsync(
            workspace,
            ValidGeneralReplaceV2RuleObject());
        string output = workspace.PathFor("saved-rule-replace.bin");
        (GeneralMappingDraftState draft, GeneralSavedRuleResourcePolicy policy) =
            LoadTrustedGeneralReplaceRule(rule, reference, source);
        CompositionRunResult result =
            await GeneralWorkflowTestSupport.BuildGeneralReplaceAsync(BootstrapTestHost.Canonical,
                "NT51926",
                "single",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    [CompositionSlotIds.ReplaceBase] = reference,
                },
                draft,
                output,
                policy,
                TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded, CompositionRunReportJson.Serialize(result));
        Assert.Equal(baseBytes, await File.ReadAllBytesAsync(
            reference,
            TestContext.Current.CancellationToken));
        byte[] outputBytes = await File.ReadAllBytesAsync(
            output,
            TestContext.Current.CancellationToken);
        Assert.Equal([0xA5, 0x5A], outputBytes[0x3E020..0x3E022]);
        using var document = JsonDocument.Parse(CompositionRunReportJson.Serialize(result));
        JsonElement root = document.RootElement;
        Assert.Equal(
            "nt51926-general-replace-dp-single-candidate",
            root.GetProperty("ProfileId").GetString());
        JsonElement operation = Assert.Single(
            root.GetProperty("Operations").EnumerateArray());
        Assert.Equal("saved-rule", operation.GetProperty("Provenance")
            .GetProperty("Kind").GetString());
        Assert.Equal(JsonValueKind.Null, operation.GetProperty("ProcessorId").ValueKind);
        JsonElement savedRule = root.GetProperty("GeneralAdmission")
            .GetProperty("SavedRule");
        Assert.Equal("replace-dp-window", savedRule.GetProperty("RuleId").GetString());
        Assert.Equal(
            "nt51926-general-replace-dp-single-candidate",
            savedRule.GetProperty("Parent").GetProperty("ProfileId").GetString());
    }

    /// <summary>Rule JSON cannot omit or reorder Parent-owned processor stages.</summary>
    [Fact]
    public void GeneralReplaceSavedRuleRequiresExactOrderedParentStages()
    {
        SavedRuleV2GeneralReplaceAdmissionContext exact =
            BuiltInV2RegistrationRegistry.GeneralReplaceByIc["NT51926"]
                .SavedRuleAdmissionContext with
            {
                ProcessorStageIds = ["stage-a", "stage-b"],
            };
        JsonObject omittedJson = ValidGeneralReplaceV2RuleObject();
        JsonObject reorderedJson = ValidGeneralReplaceV2RuleObject();
        reorderedJson["processorStageIds"] =
            new JsonArray("stage-b", "stage-a");

        SavedCompositionRuleV2AdmissionResult omitted =
            SavedCompositionRuleV2Admission.ValidateGeneralReplace(
                JsonSerializer.SerializeToElement(omittedJson),
                exact);
        SavedCompositionRuleV2AdmissionResult reordered =
            SavedCompositionRuleV2Admission.ValidateGeneralReplace(
                JsonSerializer.SerializeToElement(reorderedJson),
                exact);

        Assert.Contains(
            omitted.Issues,
            issue =>
                issue.Code == SavedRuleIssueCodes.V2ParentNarrowingInvalid &&
                issue.Path == "$.processorStageIds");
        Assert.Contains(
            reordered.Issues,
            issue =>
                issue.Code == SavedRuleIssueCodes.V2ParentNarrowingInvalid &&
                issue.Path == "$.processorStageIds");
    }

    /// <summary>Canonical target offsets cannot escape the Parent's DP region.</summary>
    [Fact]
    public async Task Nt51926GeneralReplaceSavedRuleRejectsRangeOutsideParentRegion()
    {
        using var workspace = TempWorkspace.Create();
        JsonObject json = ValidGeneralReplaceV2RuleObject();
        json["mappingFragments"]![0]!["targetOffset"] = 0x1FFF;
        string rule = await WriteGeneralReplaceRuleAsync(workspace, json);
        string reference = workspace.Write(
            "reference.bin",
            CreatePattern(0x40000, 0x28));
        string source = workspace.Write("dp-source.bin", [0xA5, 0x5A]);

        SavedRuleV2DraftLoadResult<GeneralMappingDraftState> load =
            LoadGeneralReplaceRule(rule, reference, source);

        Assert.False(load.IsValid);
        Assert.Contains(
            load.Issues,
            issue => issue.Code == "saved-rule.mapping-row.target-region-unsupported");
    }

    private static async Task<string> WriteGeneralReplaceRuleAsync(
        TempWorkspace workspace,
        JsonObject json)
    {
        string path = workspace.PathFor("replace-rule.json");
        await File.WriteAllTextAsync(
            path,
            json.ToJsonString(),
            TestContext.Current.CancellationToken);
        return path;
    }

    internal static JsonObject ValidGeneralReplaceV2RuleObject()
    {
        return JsonNode.Parse(
            /*lang=json,strict*/ """
            {
              "schemaVersion": "2.0",
              "ruleId": "replace-dp-window",
              "ruleVersion": "1.0.0",
              "displayName": "Replace DP window",
              "compositionKind": "replace",
              "sourceExperienceId": "general-replace",
              "parentBinding": {
                "bundleId": "nt51926-ctrlram-replace-candidate",
                "bundleVersion": "1.1.13-tp-svn.1",
                "bundleContentHash": "b23abd0b6d5e6a06c9632e76ee9c772a8c1e56426d71c88799dbca929933feb1",
                "profileId": "nt51926-general-replace-dp-single-candidate",
                "profileVersion": "0.1.0",
                "profileContentHash": "61a14ef72e7e9ea6877ae96610fce1eba1f3f8a16f6657549ce50fc44900a500",
                "familyId": "nt51926-ctrlram-replace",
                "familyVersion": "0.7.1",
                "familyContentHash": "ee315aa3f713ea0a7ea748bae6f3c8ee9aa60cda7cdf38adeef05cf9943ced0f",
                "mapId": "nt51926-general-replace-full-flash-256k"
              },
              "promotion": {
                "stage": "executable-candidate",
                "blockers": []
              },
              "slotTemplates": [
                {
                  "slotTemplateId": "source-bin",
                  "role": "source",
                  "cardinality": "one",
                  "acceptedExtensions": [".bin"]
                }
              ],
              "mappingFragments": [
                {
                  "fragmentId": "replace-dp-range",
                  "operationKind": "replace-range",
                  "sourceSlot": {
                    "kind": "rule-slot",
                    "slotTemplateId": "source-bin"
                  },
                  "sourceRange": { "start": 0, "length": 2 },
                  "targetRegionId": "general-replace-full-flash-dp-code",
                  "targetOffset": 32,
                  "overlapPolicy": "reject",
                  "reason": "Reviewed DP-only Saved Rule mapping."
                }
              ],
              "accessEnvelope": {
                "allowedRegionIds": ["general-replace-full-flash-dp-code"],
                "maximumMappingCount": 1,
                "maximumTotalWriteBytes": 2,
                "protectedRangePolicy": "parent-profile"
              },
              "validationRuleIds": [],
              "processorStageIds": [],
              "owner": "firmware-owner",
              "reviewers": ["architecture-reviewer"],
              "evidenceRefs": ["general-replace-v2-candidate-parity"]
            }
            """)!.AsObject();
    }
}
