using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.FlashMaps;

/// <summary>Projects typed postbuild plan selectors into validated request and UI choices.</summary>
public static class IcNumberChoicePolicy
{
    /// <summary>Gets concise count choices grouped by the identical postbuild branch they select.</summary>
    public static IReadOnlyList<CapabilityNumberChoice> GetNumberSelectionChoices(
        IReadOnlyList<LegacyCombinerPostbuildProfile> profiles)
    {
        ArgumentNullException.ThrowIfNull(profiles);
        if (profiles.Count == 0)
        {
            return [new CapabilityNumberChoice(IcNumberSelectionTokens.SingleChip, "1 IC")];
        }

        LegacyCombinerPostbuildPlanSelector[] selectors =
        [
            .. profiles[0].PlanSelectors
                .Where(selector => profiles.All(profile => profile.PlanSelectors.Any(candidate =>
                    string.Equals(candidate.Token, selector.Token, StringComparison.Ordinal) &&
                    candidate.Branch == selector.Branch)))
                .OrderBy(static selector => selector.MinimumCount),
        ];
        return [.. selectors.Select(static selector => new CapabilityNumberChoice(selector.Token, selector.DisplayLabel))];
    }

}
