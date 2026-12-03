// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcContractProjector
{
    private static V2CompilationContext RetainRuntimeResolvedMap(IcCompilationIdentity identity,
        IcPhysicalMapCompilationContext context,
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap? resolvedMap)
    {
        // Exact selection, geometry and capture agreement were checked by the projection owner.
        return context.ModeId == ExperienceIds.CtrlRamReplace
            ? new RuntimeReferenceReplaceV2CompilationContext(identity, resolvedMap!, context)
            : context;
    }
}
