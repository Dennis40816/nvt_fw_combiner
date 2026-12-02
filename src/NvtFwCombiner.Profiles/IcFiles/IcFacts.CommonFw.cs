// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles.IcFiles;

internal sealed partial record IcFacts
{
    internal ImmutableDictionary<string, CommonFirmwareVersion> MinimumCommonFwVersions { get; init; } = [];

    internal CommonFirmwareVersion GetMinimumCommonFwVersion(string icId)
    {
        return MinimumCommonFwVersions.GetValueOrDefault(icId, CommonFirmwareVersion.MinimumSupported);
    }
}
