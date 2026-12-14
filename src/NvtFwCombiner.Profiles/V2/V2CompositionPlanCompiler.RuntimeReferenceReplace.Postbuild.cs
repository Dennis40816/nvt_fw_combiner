using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.Profiles.V2;

internal static partial class V2CompositionPlanCompiler
{
    private static CompositionOperation[] NarrowRuntimeReferenceProcessorAuthority(
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap resolvedMap,
        bool narrowsCtrlRamProcessorAuthority,
        IReadOnlyList<CompositionOperation> mappingOperations,
        IReadOnlyList<ByteRange> postbuildFirmwareVersionWrites,
        V2RuntimeReferenceReplacePostbuildPolicy? postbuildPolicy,
        IReadOnlyList<ExternalProcessorWriteRangeSection> postbuildWriteRangeSections,
        ExternalProcessorProtocolPlan? processorProtocolPlan,
        CompositionOperation[] processorOperations)
    {
        if (!narrowsCtrlRamProcessorAuthority || processorOperations.Length == 0)
        {
            return [.. processorOperations];
        }

        ByteRange[] canonicalCtrlRamRanges =
        [
            .. resolvedMap.ImageMap.Regions
                .Where(static region =>
                    region.Owner == FirmwareRegionOwner.Tp &&
                    region.Kind == FirmwareRegionKind.CtrlRam)
                .Select(static region => region.Range)
                .Distinct()
                .OrderBy(static range => range.Start)
                .ThenBy(static range => range.Length),
        ];
        return PostbuildPlacementRules.NarrowRuleProcessorAuthority(canonicalCtrlRamRanges, mappingOperations,
            postbuildFirmwareVersionWrites, postbuildPolicy, postbuildWriteRangeSections,
            processorProtocolPlan, processorOperations);
    }

    private static void ValidatePostbuildPolicy(
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap resolvedMap,
        bool truncatesCtrlRamSources,
        V2RuntimeReferenceReplacePostbuildPolicy? postbuildPolicy,
        Dictionary<string, V2ExplicitMappingInputBinding> bindings,
        IReadOnlyList<CompositionOperation> mappingOperations,
        CompositionOperation[] processorOperations,
        List<CompositionIssue> issues)
    {
        PostbuildPlacementRules.ValidateRulePostbuildPolicy(resolvedMap.CapacityBytes, resolvedMap.TopologySelection?.ChipCount,
            truncatesCtrlRamSources, postbuildPolicy,
            bindings.ToDictionary(static pair => pair.Key, static pair => pair.Value.ExactLengthBytes, StringComparer.Ordinal),
            mappingOperations, processorOperations, issues);
    }
}
