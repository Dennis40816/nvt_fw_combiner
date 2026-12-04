// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles;

// Shared pure lowering of the declared output-image A-bank geometry.
internal static class AbAdditionalDeliveryCompiler
{
    internal static CompiledAdditionalDelivery[] Create(IReadOnlyList<FirmwareRegion> declaredRegions, long capacityBytes)
    {
        ArgumentNullException.ThrowIfNull(declaredRegions);
        string[] aBankRegionIds = ["dp-a-before-cmi", "a-cmi-dp-version", "dp-a-after-cmi", "tpa-code"];
        Dictionary<string, FirmwareRegion> regions = declaredRegions.ToDictionary(static region => region.RegionId, StringComparer.Ordinal);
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
        ByteRange sourceRange = new(0, ordered[^1].Range.EndExclusive);
        return sourceRange.EndExclusive > capacityBytes ? [] :
        [
            new CompiledAdditionalDelivery(CompiledAdditionalDelivery.AbAFlashCodeKind,
                sourceRange, CompiledAdditionalDelivery.AbAFlashCodeFileNameTemplate, ["date", "dp-a", "ic", "tp-a"]),
        ];
    }
}
