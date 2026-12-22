using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;

namespace NvtFwCombiner.Infrastructure.Composition;

/// <summary>The postbuild profile and TP flash map that one Common FW version selects for an IC.</summary>
/// <param name="PostbuildProfile">The legacy Combiner postbuild profile for the version.</param>
/// <param name="TpFlashMap">The TP flash map for the version, or null when the IC has no TP flash-map entry.</param>
internal sealed record BuiltInCommonFwSelection(
    LegacyCombinerPostbuildProfile? PostbuildProfile,
    TpFlashMapProfile? TpFlashMap);

/// <summary>
/// Single place that turns an IC and a Common FW version into the postbuild profile and the TP flash map to use.
/// Every flow that needs either one asks here, so the interval rule, the diagnostics and the pending-map refusal
/// cannot differ between flows.
/// </summary>
internal static class BuiltInCommonFwSelector
{
    /// <summary>Selects both entries or returns the issue that explains why no entry applies.</summary>
    internal static bool TrySelect(
        string icId,
        bool hasCommonFwVersion,
        string? commonFwVersion,
        out BuiltInCommonFwSelection? selection,
        out CompositionIssue? issue)
    {
        selection = null;
        string normalizedIcId = IcIdentifier.Normalize(icId);
        if (!hasCommonFwVersion && BuiltInTpFlashMapCatalog.TryGetNotProvidedIssue(normalizedIcId, out string? notProvided))
        {
            // No slot of this IC is a map, so no version could select one. Say that before asking for a version.
            issue = new CompositionIssue(
                CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnknown,
                notProvided!,
                "postbuild");
            return false;
        }

        IReadOnlyList<LegacyCombinerPostbuildProfile> profiles = BuiltInPostbuildProfileCatalog.GetProfiles(normalizedIcId);
        if (profiles.Count == 0)
        {
            issue = new CompositionIssue(
                CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildProfileMissing,
                $"No legacy Combiner postbuild profile is registered for {icId}.",
                "postbuild");
            return false;
        }

        if (profiles.Count > 1 && !hasCommonFwVersion)
        {
            issue = new CompositionIssue(
                CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnknown,
                $"{icId} has multiple runtime postbuild profiles, but the base BIN FWConfig Common FW version could not be read.",
                CompositionSlotIds.ReplaceBase);
            return false;
        }

        if (!BuiltInPostbuildProfileCatalog.TrySelectProfileForCommonFwVersion(
                normalizedIcId,
                commonFwVersion,
                out LegacyCombinerPostbuildProfile? postbuildProfile,
                out string? profileIssue,
                out bool belowMinimum))
        {
            issue = new CompositionIssue(
                CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnsupported,
                profileIssue ?? $"No legacy Combiner postbuild profile is registered for {icId}.",
                "postbuild",
                // The code also covers other refusals, so publish which one this is for the localized text.
                arguments: belowMinimum ? [CompositionIssueCodes.CommonFwVersionBelowMinimum] : null);
            return false;
        }

        TpFlashMapProfile? tpFlashMap = null;
        if (BuiltInTpFlashMapCatalog.IcIds.Contains(normalizedIcId, StringComparer.Ordinal) &&
            !BuiltInTpFlashMapCatalog.TrySelect(
                normalizedIcId,
                hasCommonFwVersion ? commonFwVersion : null,
                out tpFlashMap,
                out string? mapIssue))
        {
            issue = new CompositionIssue(
                hasCommonFwVersion
                    ? CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnsupported
                    : CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnknown,
                mapIssue ?? $"No TP flash-map profile is registered for {icId}.",
                "postbuild");
            return false;
        }

        issue = null;
        selection = new BuiltInCommonFwSelection(postbuildProfile, tpFlashMap);
        return true;
    }

    /// <summary>
    /// Tells a flow that plans from map regions to stop: the selection was refused, the IC has TP flash-map slots,
    /// and no map remains to show where the TP regions are. Without a map such a flow cannot tell whether a
    /// mapping touches TP, so it must carry the refusal instead of continuing.
    /// </summary>
    internal static bool MustRefuseWithoutTpRegions(string icId, bool selected, TpFlashMapProfile? tpFlashMap)
    {
        return !selected &&
            tpFlashMap is null &&
            BuiltInTpFlashMapCatalog.IcIds.Contains(IcIdentifier.Normalize(icId), StringComparer.Ordinal);
    }

    internal static TpFlashMapProfile? FindTpFlashMap(
        string icId,
        string? commonFwVersion,
        out string? issue,
        BuiltInTpFlashMapCatalog.Catalog? catalog = null)
    {
        return (catalog ?? BuiltInTpFlashMapCatalog.ShippedCatalog).FindForDisplay(
            IcIdentifier.Normalize(icId), commonFwVersion, out issue);
    }
}
