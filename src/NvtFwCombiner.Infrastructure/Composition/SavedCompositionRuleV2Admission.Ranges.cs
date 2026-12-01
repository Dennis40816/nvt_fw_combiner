using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Infrastructure.Composition;

internal static partial class SavedCompositionRuleV2Admission
{
    private static void ValidateTargetRange(
        JsonElement fragment,
        ByteRange targetRegion,
        string targetRegionId,
        long length,
        string path,
        List<SavedRuleValidationIssue> issues)
    {
        if (!fragment.GetProperty("targetOffset").TryGetInt64(out long offset))
        {
            issues.Add(Issue(
                SavedRuleIssueCodes.RangeOverflow,
                "Saved Rule v2 target offset must use a supported integer address representation.",
                $"{path}.targetOffset"));
            return;
        }

        ByteRange target = new(checked(targetRegion.Start + offset), length);
        if (!targetRegion.Contains(target))
        {
            issues.Add(Issue(
                SavedRuleIssueCodes.MappingRowTargetRegionUnsupported,
                $"General Replace Saved Rule target range is outside canonical region '{targetRegionId}'.",
                $"{path}.targetOffset"));
        }
    }
}
