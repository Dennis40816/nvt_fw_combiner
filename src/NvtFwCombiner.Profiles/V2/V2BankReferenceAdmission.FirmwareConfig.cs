// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.V2;

internal static partial class V2BankReferenceAdmission
{
    // Closed native compatibility geometry, shared by both declaration compilers and catalog admission.
    internal static bool HasPartialBankFirmwareConfig(ByteRange source, ByteRange backup)
    {
        return source == new ByteRange(PartialFirmwareConfigStart, PartialFirmwareConfigLength) &&
            backup == new ByteRange(0x36000, PartialFirmwareConfigLength);
    }
}
