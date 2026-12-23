// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles;

// Shared pure lowering of declared output-image delivery geometry.
internal static class AbAdditionalDeliveryCompiler
{
    // Feature: NfcAbAdditionalFlashCode
    internal static CompiledAdditionalDelivery[] Create(
        IReadOnlyList<FirmwareRegion> declaredRegions, long capacityBytes, string? namedRegionId,
        bool enabled = true, ByteRange? fillRange = null)
    {
        ArgumentNullException.ThrowIfNull(declaredRegions);
        if (!enabled)
        {
            return [];
        }
        Dictionary<string, FirmwareRegion> regions = declaredRegions.ToDictionary(static region => region.RegionId, StringComparer.Ordinal);
        ByteRange sourceRange;
        if (namedRegionId is not null)
        {
            if (!regions.TryGetValue(namedRegionId, out FirmwareRegion? region))
            {
                return [];
            }
            sourceRange = region.Range;
        }
        else
        {
            string[] aBankRegionIds = ["dp-a-before-cmi", "a-cmi-dp-version", "dp-a-after-cmi", "tpa-code"];
            if (aBankRegionIds.Any(regionId => !regions.ContainsKey(regionId)))
            {
                return [];
            }
            FirmwareRegion[] ordered = [.. aBankRegionIds.Select(regionId => regions[regionId])];
            if (ordered[0].Range.Start != 0 || ordered.Zip(ordered.Skip(1))
                .Any(static pair => pair.First.Range.EndExclusive != pair.Second.Range.Start))
            {
                return [];
            }
            sourceRange = new ByteRange(0, ordered[^1].Range.EndExclusive);
        }
        return sourceRange.EndExclusive > capacityBytes || (fillRange is { } fill && !sourceRange.Contains(fill)) ? [] :
        [
            new CompiledAdditionalDelivery(CompiledAdditionalDelivery.AbAFlashCodeKind,
                sourceRange, CompiledAdditionalDelivery.AbAFlashCodeFileNameTemplate, ["date", "dp-a", "ic", "tp-a"], fillRange),
        ];
    }
}
