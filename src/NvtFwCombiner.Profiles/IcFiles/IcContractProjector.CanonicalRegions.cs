// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcContractProjector
{
    internal static CompiledRegionAccessContract RetainCanonicalRegions(
        CompiledRegionAccessContract access, FirmwareMapGeometry geometry)
    {
        Dictionary<string, FirmwareRegion> regions = geometry.Regions.ToDictionary(static region => region.RegionId, StringComparer.Ordinal);
        return new CompiledRegionAccessContract(access.Requirements.Select(requirement => new CompiledRegionAccessRequirement(
            requirement.RegionId, requirement.Access, requirement.Reason, requirement.AllowedSubregionIds,
            requirement.GoverningRegionChain.Select(region => regions[region.RegionId]))),
            access.ResolvedViews.Select(view => new CompiledResolvedPhysicalView(view.ViewId, view.AddressSpaceId, view.Range,
                view.GoverningRegionChain.Select(region => regions[region.RegionId]))));
    }
}
