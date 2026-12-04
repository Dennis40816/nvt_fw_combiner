// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareRouteCompilation
{
    private BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>.Refused RejectPhysicalMapResolution(
        CapabilityRouteIdentity identity, FirmwareMapResolutionResult result)
    {
        BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>.Refused refused =
            _source.Missing<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>(
                "Dynamic.Physical.CapturedMetadata." + result.Status + "." + result.RejectionKind);
        return identity.WorkflowId is ExperienceIds.StandardMerge or ExperienceIds.CtrlRamReplace or ExperienceIds.GeneralReplace
            ? new(refused.Refusal with
            {
                CompilationIssues = [.. V2CompositionPreparationService.MapResolutionIssues(result.RejectionKind)],
            })
            : refused;
    }
}
