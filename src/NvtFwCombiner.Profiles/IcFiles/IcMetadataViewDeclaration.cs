// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles.IcFiles;

internal sealed record IcMetadataViewSource(string FamilyId, string FamilyVersion, string ContentHash)
{
    internal bool Matches(FirmwareFamilyResolutionDefinition family, IcMetadataFamilyEnvelope declaration)
    {
        return FamilyId == family.FamilyId && FamilyVersion == family.FamilyVersion &&
            ContentHash == declaration.SourceContentHash;
    }
}
