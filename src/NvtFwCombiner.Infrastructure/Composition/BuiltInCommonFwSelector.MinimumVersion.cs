// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal static partial class BuiltInCommonFwSelector
{
    /// <summary>Applies the declared IC floor only when admitting CtrlRAM Replace.</summary>
    internal static bool TrySelectCtrlRam(
        string icId,
        bool hasCommonFwVersion,
        string? commonFwVersion,
        out BuiltInCommonFwSelection? selection,
        out CompositionIssue? issue)
    {
        selection = null;
        return !TryGetMinimumVersionIssue(IcIdentifier.Normalize(icId),
                hasCommonFwVersion ? commonFwVersion : null, out issue) &&
            TrySelect(icId, hasCommonFwVersion, commonFwVersion, out selection, out issue);
    }

    internal static bool TryGetMinimumVersionIssue(string icId, string? commonFwVersion, out CompositionIssue? issue)
    {
        issue = null;
        if (!CommonFirmwareVersion.TryParse(commonFwVersion, out CommonFirmwareVersion version))
        {
            return false;
        }

        BuiltInFirmwareSourceResult<IcRuleCatalog> loaded = IcBuiltInFirmwareSource.EmbeddedCatalog;
        if (loaded is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            issue = new CompositionIssue(CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnsupported,
                $"Built-in IC source refused {refused.Refusal.Fact}: {refused.Refusal.Kind}.", "postbuild");
            return true;
        }

        IcRuleCatalog catalog = loaded.Require();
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
