// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal static partial class BuiltInCommonFwSelector
{
    // Lazy owns one admitted view of the same immutable embedded capture used by the production source.
    private static readonly Lazy<BuiltInFirmwareSourceResult<IcRuleCatalog>> IcCatalog = new(
        static () => IcBuiltInFirmwareSource.LoadCatalog(BuiltInIcTreeSource.Instance.Capture()));

    private static bool TryGetMinimumVersionIssue(string icId, string? commonFwVersion, out CompositionIssue? issue)
    {
        issue = null;
        if (!CommonFirmwareVersion.TryParse(commonFwVersion, out CommonFirmwareVersion version))
        {
            return false;
        }

        if (IcCatalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            issue = new CompositionIssue(CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnsupported,
                $"Built-in IC source refused {refused.Refusal.Fact}: {refused.Refusal.Kind}.", "postbuild");
            return true;
        }

        IcRuleCatalog catalog = ((BuiltInFirmwareSourceResult<IcRuleCatalog>.Available)IcCatalog.Value).Value;
        IcFacts? facts = catalog.Ics.Values.FirstOrDefault(ic => ic.IcIds.Contains(icId, StringComparer.Ordinal));
        CommonFirmwareVersion minimum = facts?.GetMinimumCommonFwVersion(icId) ?? CommonFirmwareVersion.MinimumSupported;
        // The interval owner already checks the global floor; this extension only enforces a declared higher floor.
        if (minimum <= CommonFirmwareVersion.MinimumSupported || version >= minimum)
        {
            return false;
        }

        issue = new CompositionIssue(
            CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnsupported,
            $"{icId} Common FW {version} is below the minimum supported version {minimum}.",
            "postbuild");
        return true;
    }
}
