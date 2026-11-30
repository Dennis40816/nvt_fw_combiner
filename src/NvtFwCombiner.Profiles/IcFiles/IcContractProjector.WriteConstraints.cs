// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcContractProjector
{
    // Physical constraints and authoring access have independent product owners.
    private static FirmwareWriteConstraint DeclaredWriteConstraint(string value, IcRegion region, SourceMark mark)
    {
        return value switch
        {
            "forbidden" => FirmwareWriteConstraint.Forbidden,
            "explicit-range" => FirmwareWriteConstraint.ExplicitRange,
            "whole-region" => FirmwareWriteConstraint.WholeRegion,
            _ => throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, mark,
                "write-constraint", region.Id)),
        };
    }
}
