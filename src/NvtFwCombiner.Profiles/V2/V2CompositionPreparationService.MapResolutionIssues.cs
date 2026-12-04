// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles.V2;

internal static partial class V2CompositionPreparationService
{
    internal static CompositionIssue[] MapResolutionIssues(FirmwareMapResolutionRejectionKind? rejectionKind)
    {
        return rejectionKind switch
        {
            FirmwareMapResolutionRejectionKind.CommonFirmwareVersionRequired =>
                [new CompositionIssue("profile.v2.compile.common-fw-version-required",
                    "A readable TP FWConfig Common FW version is required for map selection.")],
            FirmwareMapResolutionRejectionKind.CommonFirmwareVersionBelowMinimum =>
                [new CompositionIssue("profile.v2.compile.common-fw-version-below-minimum",
                    "TP FWConfig Common FW version must be at least 1.0.0.")],
            null or FirmwareMapResolutionRejectionKind.NoMatchingMap or
                FirmwareMapResolutionRejectionKind.AmbiguousMaps => [],
            _ => [],
        };
    }
}
