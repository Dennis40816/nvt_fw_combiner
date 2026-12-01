using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Infrastructure.Composition;

internal static partial class SavedCompositionRuleV2Admission
{
    private static GeneralMergeOutputInitializer? ReadInitializer(
        JsonElement initialization,
        List<SavedRuleValidationIssue> issues)
    {
        if (!initialization.GetProperty("capacity").TryGetInt64(out long capacity))
        {
            issues.Add(Issue(
                SavedRuleIssueCodes.V2ContractInvalid,
                "Saved Rule v2 capacity must use a supported integer representation.",
                "$.imageInitialization.capacity"));
            return null;
        }

        int fillByte = GeneralMergeOutputInitializer.DefaultFillByte;
        if (initialization.TryGetProperty("fillByte", out JsonElement fill) &&
            !fill.TryGetInt32(out fillByte))
        {
            issues.Add(Issue(
                SavedRuleIssueCodes.V2ContractInvalid,
                "Saved Rule v2 fillByte must use a supported integer representation.",
                "$.imageInitialization.fillByte"));
            return null;
        }

        return new GeneralMergeOutputInitializer(capacity, checked((byte)fillByte));
    }
}
