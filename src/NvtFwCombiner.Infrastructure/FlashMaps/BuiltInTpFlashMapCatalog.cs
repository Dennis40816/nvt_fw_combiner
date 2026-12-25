using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.FlashMaps;

/// <summary>Embedded TP flash-map facts normalized from TP Overview and owner-approved base shapes.</summary>
internal static partial class BuiltInTpFlashMapCatalog
{
    internal static Catalog ShippedCatalog { get; } =
        IcDocument.Value(Project(IcBuiltInFirmwareSource.Instance));

    /// <summary>
    /// Declares that an IC has no map from a Common FW version on, so no earlier slot may be used there.
    /// </summary>
    internal sealed record PendingTpFlashMap(string IcId, CommonFirmwareVersion FromCommonFwVersion, string Reason);

    /// <summary>Supported IC ids in stable order.</summary>
    internal static IReadOnlyList<string> IcIds { get; } = ShippedCatalog.IcIds;

    /// <summary>Returns true only when the IC has exactly one map entry and needs no version selection.</summary>
    internal static bool TryFind(string icId, out TpFlashMapProfile? profile)
    {
        return ShippedCatalog.TryFind(icId, out profile);
    }

    /// <summary>Gets visible regions of an entry the shared selector already chose; nothing when no entry was chosen.</summary>
    internal static IReadOnlyList<TpFlashMapRegion> GetRegionsOf(
        TpFlashMapProfile? profile,
        IcNumberSelection? selection,
        LegacyCombinerPostbuildProfile? postbuildProfile,
        TpFlashMapRegionKind? kind = null)
    {
        if (profile is null)
        {
            return [];
        }
        int? count = TryGetNumericCount(selection);
        return VisibleRegions(profile, kind, IsSingle(selection, count), count,
            profile.UseDeclaredRegionRanges ? null : postbuildProfile?.ResolvePlan(selection));
    }

    /// <summary>Gets visible regions for the selected entry and exact postbuild plan.</summary>
    internal static TpFlashMapRegion[] GetRegionsForPlan(
        TpFlashMapProfile profile, LegacyCombinerPostbuildCommandPlan postbuildPlan, TpFlashMapRegionKind? kind = null)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(postbuildPlan);
        int count = postbuildPlan.TopologyCount;
        return VisibleRegions(profile, kind, count == 1, count, postbuildPlan);
    }

    private static TpFlashMapRegion[] VisibleRegions(TpFlashMapProfile profile, TpFlashMapRegionKind? kind,
        bool isSingle, int? count, LegacyCombinerPostbuildCommandPlan? plan)
    {
        IEnumerable<TpFlashMapRegion> visible = profile.Regions
            .Where(region => kind is null || region.Kind == kind)
            .Where(region => IsVisible(region.Visibility, isSingle, count));
        return profile.UseDeclaredRegionRanges || plan is null ? [.. visible] : ApplyPostbuildRangeOverrides(visible, plan);
    }

    private static bool IsVisible(TpFlashMapRegionVisibility visibility, bool isSingle, int? count)
    {
        return visibility switch
        {
            TpFlashMapRegionVisibility.Always => true,
            TpFlashMapRegionVisibility.SingleChipOnly => isSingle,
            TpFlashMapRegionVisibility.MultiChipOnly => !isSingle,
            TpFlashMapRegionVisibility.TwoChipAndAbove => !isSingle && (count is null || count >= 2),
            TpFlashMapRegionVisibility.ThreeChipAndAbove => !isSingle && (count is null || count >= 3),
            _ => throw new ArgumentOutOfRangeException(nameof(visibility), visibility, "Unsupported visibility."),
        };
    }

    private static bool IsSingle(IcNumberSelection? selection, int? count)
    {
        if (selection is null || selection.Mode == IcNumberInputMode.SingleSelector || count == 1)
        {
            return true;
        }

        string? lastPart = selection.Parts.Count == 0 ? null : selection.Parts[^1];
        return IcNumberSelectionTokens.IsSingle(lastPart);
    }

    private static int? TryGetNumericCount(IcNumberSelection? selection)
    {
        return selection?.Mode != IcNumberInputMode.NumericSelector || selection.Parts.Count == 0
            ? null
            : int.TryParse(selection.Parts[^1], out int count) ? count : null;
    }
}
