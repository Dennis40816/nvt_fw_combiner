using System.Text.Json;
using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class SavedRuleCliCommandTests
{
    internal static JsonObject WithCurrentGeneralMergeParent(
        JsonObject rule,
        IBuiltInFirmwareSource? source = null,
        string icId = "NT51950")
    {
        SavedRuleParentIdentity parent = Assert.IsType<IcBuiltInFirmwareSource>(
            source ?? CompositionHostServices.CreateBuiltInFirmwareSource())
            .ReadGeneralMergeSavedRuleParents().Require()[icId].ParentBinding;
        rule["parentBinding"] = JsonSerializer.SerializeToNode(parent, JsonSerializerOptions.Web);
        return rule;
    }

    private static string ValidGeneralMergeRuleV1Json()
    {
        return /*lang=json,strict*/ """
            {
              "schemaVersion": "1.0",
              "ruleId": "copy-display-window",
              "ruleVersion": "1.0.0",
              "displayName": "Copy display window",
              "compositionKind": "merge",
              "sourceExperience": "customized-merge",
              "supportStatus": "draft",
              "compatibility": {
                "profileIds": ["nt51950-customized-merge-workbench"],
                "icIds": ["NT51950"],
                "modeIds": ["customized-merge"]
              },
              "inputSlotTemplates": [],
              "mappingRows": [],
              "operationFragments": [],
              "validationRuleIds": [],
              "owner": "firmware-owner",
              "evidenceRefs": []
            }
            """;
    }

    internal static JsonObject ValidGeneralMergeV2RuleObject(
        long capacity = 4,
        int fillByte = 0xA5)
    {
        return JsonNode.Parse(
            $$"""
            {
              "schemaVersion": "2.0",
              "ruleId": "copy-display-window",
              "ruleVersion": "1.0.0",
              "displayName": "Copy display window",
              "compositionKind": "merge",
              "sourceExperienceId": "customized-merge",
              "imageInitialization": {
                "kind": "blank",
                "capacity": {{capacity}},
                "fillByte": {{fillByte}}
              },
              "parentBinding": {
                "bundleId": "nt51950-nt51951-customized-merge-logical-candidate",
                "bundleVersion": "1.1.13-tp-svn.1",
                "bundleContentHash": "3b9e2081c8378fe26488686bedbade3a6120d70b7c796f9c2a6da786ddeb127a",
                "profileId": "nt51950-customized-merge-logical-candidate",
                "profileVersion": "0.1.0",
                "profileContentHash": "d6b17876d3a8f87907708e07e7a14557bc1a7ab7c6f4c5fba32f6a268eb05190",
                "familyId": "nt51950-nt51951-dp-perspective",
                "familyVersion": "1.4.3",
                "familyContentHash": "ae88f7e08efcf52d4eba0ee043ab9d609279691741c77e8d1eca660c60e2d74d",
                "mapId": "logical-output"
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
                  "fragmentId": "reviewed-copy-operation",
                  "operationKind": "copy-range",
                  "sourceSlot": {
                    "kind": "rule-slot",
                    "slotTemplateId": "source-bin"
                  },
                  "sourceRange": {
                    "start": 0,
                    "length": 1
                  },
                  "targetRegionId": "general-output",
                  "targetOffset": 1,
                  "overlapPolicy": "reject",
                  "reason": "Reviewed Customized Merge v2 mapping."
                }
              ],
              "accessEnvelope": {
                "allowedRegionIds": ["general-output"],
                "maximumMappingCount": 1,
                "maximumTotalWriteBytes": 1,
                "protectedRangePolicy": "parent-profile"
              },
              "validationRuleIds": [],
              "processorStageIds": [],
              "owner": "firmware-owner",
              "reviewers": ["architecture-reviewer"],
              "evidenceRefs": ["initializer-evidence"]
            }
            """)!.AsObject();
    }

    internal static async Task<string> WriteRuleAsync(
        TempWorkspace workspace,
        JsonObject json,
        string fileName = "rule.json")
    {
        string rule = workspace.PathFor(fileName);
        await File.WriteAllTextAsync(
            rule,
            json.ToJsonString(),
            TestContext.Current.CancellationToken);
        return rule;
    }

    private static Task<CliRunResult> RunCliAsync(string[] args)
    {
        return CliTestHarness.RunAsync(args, TestContext.Current.CancellationToken);
    }
}
