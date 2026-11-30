// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.FlashMaps;

namespace NvtFwCombiner.Infrastructure.Composition;

// Translate an admitted map through its existing query owner. Never replace a
// refused (including pending) map with an empty or earlier map.
internal static class BuiltInFirmwareSourceTpRegions
{
    internal static BuiltInFirmwareSourceResult<IReadOnlyList<TpFlashMapRegion>> ReadTpFlashRegions(
        this IBuiltInFirmwareSource source, string icId, string? commonFwVersion,
        IcNumberSelection? selection, LegacyCombinerPostbuildProfile? postbuildProfile,
        TpFlashMapRegionKind? kind = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        return source.ReadTpFlashMap(icId, commonFwVersion) switch
        {
            BuiltInFirmwareSourceResult<TpFlashMapProfile>.Available available =>
                new BuiltInFirmwareSourceResult<IReadOnlyList<TpFlashMapRegion>>.Available(
                    BuiltInTpFlashMapCatalog.GetRegionsOf(available.Value, selection, postbuildProfile, kind)),
            BuiltInFirmwareSourceResult<TpFlashMapProfile>.Refused refused =>
                new BuiltInFirmwareSourceResult<IReadOnlyList<TpFlashMapRegion>>.Refused(refused.Refusal),
            _ => throw new InvalidOperationException("Unknown built-in firmware source result."),
        };
    }

    internal static BuiltInFirmwareSourceResult<IReadOnlyList<TpFlashMapRegion>> ReadTpFlashRegionsForPlan(
        this IBuiltInFirmwareSource source, string icId, string? commonFwVersion,
        LegacyCombinerPostbuildCommandPlan plan, TpFlashMapRegionKind? kind = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(plan);
        return source.ReadTpFlashMap(icId, commonFwVersion) switch
        {
            BuiltInFirmwareSourceResult<TpFlashMapProfile>.Available available =>
                new BuiltInFirmwareSourceResult<IReadOnlyList<TpFlashMapRegion>>.Available(
                    BuiltInTpFlashMapCatalog.GetRegionsForPlan(available.Value, plan, kind)),
            BuiltInFirmwareSourceResult<TpFlashMapProfile>.Refused refused =>
                new BuiltInFirmwareSourceResult<IReadOnlyList<TpFlashMapRegion>>.Refused(refused.Refusal),
            _ => throw new InvalidOperationException("Unknown built-in firmware source result."),
        };
    }
}
