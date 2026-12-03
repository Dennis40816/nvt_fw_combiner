// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcContractProjector
{
    internal static IcFileResult<IcPhysicalMapCompilationContext> ProjectStaticPhysicalContext(
        IcRuleSelection selection, IcCompilationIdentity identity,
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap facts)
    {
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(facts);
        return Capture<IcPhysicalMapCompilationContext>(selection, () =>
        {
            IcFileResult<FirmwareMapGeometry?> memory = ProjectMemory(selection);
            if (memory is IcFileResult<FirmwareMapGeometry?>.Failure failure)
            {
                return new IcFileResult<IcPhysicalMapCompilationContext>.Failure(failure.Error);
            }
            FirmwareMapGeometry? geometry = ((IcFileResult<FirmwareMapGeometry?>.Success)memory).Value;
            return geometry is null ||
                identity.SourcePath != selection.Ic.SourcePath || identity.BindingId != selection.Binding.Id ||
                identity.LayoutId != selection.Layout.Id || identity.PlanId != selection.Plan.Id ||
                identity.RuleId != selection.Binding.RuleId || identity.NamingId != selection.Naming.Id ||
                identity.MemberId != facts.MemberId || facts.ModeId != selection.Plan.Kind ||
                !SameDynamicGeometry(geometry, facts.ImageMap.Geometry) || facts.ArtifactIdentities.Count != 0
                ? Missing<IcPhysicalMapCompilationContext>(selection, "Context.StaticMap.ExactSource",
                    "static facts must match the exact IC selection and canonical geometry")
                : new IcFileResult<IcPhysicalMapCompilationContext>.Success(new IcPhysicalMapCompilationContext(
                    identity, selection.Plan.Kind, facts.ImageMap.MapId, geometry, [], facts.TopologySelection,
                    topologyRequirement: facts.ImageMap.Applicability.TopologyRequirement,
                    nvtEndFlagResolution: facts.NvtEndFlagResolution, resolvedMetadataStructures: facts.ResolvedMetadataStructures,
                    displayName: facts.DisplayName, metadataMap: facts.ImageMap));
        });
    }
}
