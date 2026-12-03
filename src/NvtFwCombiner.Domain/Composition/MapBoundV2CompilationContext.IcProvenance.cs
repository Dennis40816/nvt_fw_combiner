// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Domain.Composition;

public abstract partial class MapBoundV2CompilationContext
{
    private protected MapBoundV2CompilationContext(IcCompilationIdentity identity,
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap resolvedMap)
        : base(identity, RequireMap(resolvedMap).ModeId)
    {
        ResolvedMap = resolvedMap;
    }
}
