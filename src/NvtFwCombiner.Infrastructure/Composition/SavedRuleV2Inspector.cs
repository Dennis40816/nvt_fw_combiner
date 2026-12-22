using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Infrastructure.Composition;

/// <summary>Admits one Saved Rule document through the exact trusted Parent catalog.</summary>
internal static class SavedRuleV2Inspector
{
    internal static SavedRuleV2InspectionResult Inspect(JsonElement root, IcBuiltInFirmwareSource? icSource)
    {
        return MatchesWorkflow(root, SavedRuleSchemaTokens.CompositionKindMerge, ExperienceIds.GeneralMerge)
            ? InspectGeneralMerge(root, icSource)
            : Failed(
                SavedRuleIssueCodes.V2ContractInvalid,
                "Saved Rule v2 requires one supported compositionKind/sourceExperienceId pair.");
    }

    private static SavedRuleV2InspectionResult InspectGeneralMerge(
        JsonElement root,
        IcBuiltInFirmwareSource? icSource)
    {
        if (!TryReadParentProfileId(root, out string? profileId, out SavedRuleValidationIssue? issue))
        {
            return new SavedRuleV2InspectionResult(null, null, [issue!]);
        }

        SavedRuleV2GeneralMergeAdmissionContext[] matches = icSource?.ReadGeneralMergeSavedRuleParents() is
            BuiltInFirmwareSourceResult<ImmutableDictionary<string, SavedRuleV2GeneralMergeAdmissionContext>>.Available available
            ? [.. available.Value.Values.Where(candidate => StringComparer.Ordinal.Equals(candidate.ParentBinding.ProfileId, profileId))]
            : [];
        return matches.Length == 1
            ? SavedRuleV2GeneralMergeDraftLoader.Load(root, matches[0])
            : ParentUnavailable(profileId!);
    }

    private static bool TryReadParentProfileId(
        JsonElement root,
        out string? profileId,
        out SavedRuleValidationIssue? issue)
    {
        profileId = null;
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("parentBinding", out JsonElement parent) ||
            parent.ValueKind != JsonValueKind.Object ||
            !parent.TryGetProperty("profileId", out JsonElement profileIdElement) ||
            profileIdElement.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(profileIdElement.GetString()))
        {
            issue = new SavedRuleValidationIssue(
                SavedRuleIssueCodes.V2ContractInvalid,
                "Saved Rule v2 requires one exact parentBinding.profileId.",
                "$.parentBinding.profileId");
            return false;
        }

        profileId = GeneralMergeIds.ReadPersistedId(profileIdElement.GetString());
        issue = null;
        return true;
    }

    private static bool MatchesWorkflow(
        JsonElement root,
        string compositionKind,
        string experienceId)
    {
        return root.ValueKind == JsonValueKind.Object &&
            root.TryGetProperty("compositionKind", out JsonElement kind) &&
            kind.ValueKind == JsonValueKind.String &&
            StringComparer.Ordinal.Equals(kind.GetString(), compositionKind) &&
            root.TryGetProperty("sourceExperienceId", out JsonElement experience) &&
            experience.ValueKind == JsonValueKind.String &&
            GeneralMergeIds.ReadPersistedId(experience.GetString()) == experienceId;
    }

    private static SavedRuleV2InspectionResult ParentUnavailable(string profileId)
    {
        return new SavedRuleV2InspectionResult(
            null,
            null,
            [new SavedRuleValidationIssue(
                SavedRuleIssueCodes.V2ParentNarrowingInvalid,
                $"Exact Saved Rule v2 Parent profile '{profileId}' is not uniquely installed in the Trusted Catalog.",
                "$.parentBinding")]);
    }

    private static SavedRuleV2InspectionResult Failed(string code, string message)
    {
        return new SavedRuleV2InspectionResult(
            null,
            null,
            [new SavedRuleValidationIssue(code, message, "$")]);
    }
}
