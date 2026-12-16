using System.Text.Json.Nodes;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.Infrastructure.Composition.SavedRuleIssueCodes;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class SavedRuleCliCommandTests
{
    /// <summary>The former NT51926 document is refused before Parent or mapping projection.</summary>
    [Theory]
    [InlineData("validate")]
    [InlineData("mappings")]
    public async Task SavedRuleV2GeneralReplaceDocumentIsRefused(string action)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string rule = await WriteRuleAsync(workspace, FormerGeneralReplaceV2RuleObject());

        CliRunResult result = await RunCliAsync(["saved-rule", action, rule]);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(V2ContractInvalid, result.Error, StringComparison.Ordinal);
        Assert.Contains("supported compositionKind/sourceExperienceId pair", result.Error, StringComparison.Ordinal);
        Assert.Contains("1.3.0 does not convert Saved Rule 2.0 files, save the rule again as schema 3.0.",
            result.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("Parent:", result.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("Mappings:", result.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("--mapping", result.Output, StringComparison.Ordinal);
        Assert.Equal(rule, Assert.Single(Directory.EnumerateFiles(workspace.Root)));
    }

    private static JsonObject FormerGeneralReplaceV2RuleObject()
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
