// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;

namespace NvtFwCombiner.Infrastructure.Composition;

internal partial interface IBuiltInFirmwareSource
{
    BuiltInFirmwareSourceResult<LegacyCombinerPostbuildProfile> ReadPostbuildProfile(string processorId);

    BuiltInFirmwareSourceResult<TpFlashMapProfile> ReadTpFlashMap(string icId, string? commonFwVersion);

    BuiltInFirmwareSourceResult<ExternalCombinerInvocationProfile> ReadExternalInvocation(string processorId);
}
