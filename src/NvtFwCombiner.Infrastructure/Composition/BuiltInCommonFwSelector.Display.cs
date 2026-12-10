// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.ExternalTools;

namespace NvtFwCombiner.Infrastructure.Composition;

internal static partial class BuiltInCommonFwSelector
{
    /// <summary>Preserves sole-profile display selection while enforcing a declared higher IC floor.</summary>
    internal static bool TrySelectPostbuildProfileForDisplay(
        string icId,
        string? commonFwVersion,
        out LegacyCombinerPostbuildProfile? postbuildProfile)
    {
        postbuildProfile = null;
        string normalizedIcId = IcIdentifier.Normalize(icId);
        if (TryGetMinimumVersionIssue(normalizedIcId, commonFwVersion, out _))
        {
            return false;
        }

        IReadOnlyList<LegacyCombinerPostbuildProfile> profiles =
            BuiltInPostbuildProfileCatalog.GetProfiles(normalizedIcId);
        if (profiles.Count == 1)
        {
            postbuildProfile = profiles[0];
            return true;
        }

        return !string.IsNullOrWhiteSpace(commonFwVersion) &&
            BuiltInPostbuildProfileCatalog.TrySelectProfileForCommonFwVersion(
                normalizedIcId, commonFwVersion, out postbuildProfile, out _);
    }
}
