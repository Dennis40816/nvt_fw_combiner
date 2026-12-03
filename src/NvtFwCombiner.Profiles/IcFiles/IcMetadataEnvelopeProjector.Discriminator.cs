// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcMetadataEnvelopeProjector
{
    private static bool SameDiscriminatorView(IcReadView view,
        FirmwareFamilyResolutionDefinition family, string sourceContentHash)
    {
        return (family.FullImageMetadataViews is null or { Count: 0 }) &&
            view.Source is { } source && source.FamilyId == family.FamilyId &&
            source.FamilyVersion == family.FamilyVersion && source.ContentHash == sourceContentHash &&
            view.Access == RegionAccessKind.ReadOnly && view.MetadataBindings.IsEmpty &&
            family.ImageMaps.Any(map => map.Applicability.CommonFirmwareVersionFrom is not null &&
                view.Id == map.MapId && view.MapId == map.MapId && view.CapacityBytes == map.CapacityBytes &&
                view.Members.Order(StringComparer.Ordinal).SequenceEqual(map.Applicability.MemberIds.Order(StringComparer.Ordinal)) &&
                view.EvidenceRefs.Order(StringComparer.Ordinal).SequenceEqual(map.EvidenceRefs.Order(StringComparer.Ordinal)));
    }
}
