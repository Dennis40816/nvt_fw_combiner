using System.Text.Json;
using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Infrastructure.Composition;

internal static partial class SavedRuleV2GeneralMergeDraftLoader
{
    private static SavedRuleValidationIssue? FindUnknownSlotBinding(
        JsonElement root,
        IReadOnlyDictionary<string, string> slotsById,
        IReadOnlyList<SavedRuleV2ParentInputPolicy> parentInputs)
    {
        HashSet<string> knownIds = ReadSlotTemplateIds(root, []);
        knownIds.UnionWith(parentInputs.Select(static input => input.SlotId));
        foreach (string id in slotsById.Keys.Order(StringComparer.Ordinal))
        {
            if (!knownIds.Contains(id))
            {
                return Issue(
                    SavedRuleIssueCodes.MappingRowSourceReference,
                    $"Saved Rule v2 received unknown --slot binding '{id}'.",
                    "$.slotTemplates");
            }
        }

        return null;
    }

    private static HashSet<string> ReadSlotTemplateIds(
        JsonElement root,
        List<SavedRuleValidationIssue> issues)
    {
        HashSet<string> result = new(StringComparer.Ordinal);
        if (!root.TryGetProperty("slotTemplates", out JsonElement templates) ||
            templates.ValueKind != JsonValueKind.Array)
        {
            issues.Add(Issue(
                SavedRuleIssueCodes.InputSlotTemplatesInvalid,
                "Saved Rule v2 slotTemplates must be an array.",
                "$.slotTemplates"));
            return result;
        }

        int index = 0;
        foreach (JsonElement template in templates.EnumerateArray())
        {
            string path = $"$.slotTemplates[{index++}]";
            if (template.ValueKind != JsonValueKind.Object)
            {
                issues.Add(Issue(
                    SavedRuleIssueCodes.InputSlotTemplateInvalid,
                    "Saved Rule v2 slot template must be an object.",
                    path));
                continue;
            }

            string id = ReadRequiredString(
                template,
                "slotTemplateId",
                $"{path}.slotTemplateId",
                issues);
            if (id.Length > 0 && !result.Add(id))
            {
                issues.Add(Issue(
                    SavedRuleIssueCodes.InputSlotTemplateDuplicate,
                    $"Saved Rule v2 slot template '{id}' is duplicated.",
                    $"{path}.slotTemplateId"));
            }
        }

        return result;
    }
}
