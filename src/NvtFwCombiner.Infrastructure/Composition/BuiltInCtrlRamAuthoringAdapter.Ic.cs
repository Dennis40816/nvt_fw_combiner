// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class BuiltInCtrlRamAuthoringAdapter
{
    internal static MetadataPlanDefinition CreateCtrlRamReportMetadataPlan(CtrlRamV2Route route)
    {
        return route.ReportMetadataPlan;
    }

    private static V2RuntimeReferenceReplaceCompileRequest CreateCompileRequest(
        CtrlRamReplaceRunContext context, TopologySelection topology, FirmwareArtifactPayload referencePayload,
        V2RuntimeReferenceReplaceSourceEnvelope? sourceEnvelope = null)
    {
        // Postbuild write authority stays on the layout template; the envelope tail is never writable.
        long authorityCapacity = sourceEnvelope?.LayoutTemplateCapacity ?? referencePayload.LengthBytes;
        V2ExplicitMappingInputBinding[] bindings =
        [
            new(
                CompositionAddressSpaceIds.ReferenceBase,
                CompositionAddressSpaceIds.ReferenceBase,
                referencePayload.LengthBytes),
            .. context.SelectedSources.Select(source => new V2ExplicitMappingInputBinding(
                DynamicCtrlRamReplacementIds.Create(source.SourceId),
                "ctrlram-source",
                context.SelectedSourceLengths[source.SourceId])),
        ];
        ExplicitMapping[] mappings =
        [
            .. context.SelectedSources
                .SelectMany(source => source.Blocks
                    .OrderBy(static block => block.FirmwareRange.Start)
                    .ThenBy(static block => block.SourceOffset)
                    .Select(block => (Source: source, Block: block)))
                .Select((entry, index) =>
                {
                    long sourceLength = context.SelectedSourceLengths[entry.Source.SourceId];
                    long effectiveLength = Math.Min(
                        entry.Block.FirmwareRange.Length,
                        sourceLength - entry.Block.SourceOffset);
                    return new ExplicitMapping(
                    FormattableString.Invariant($"replace-{entry.Source.SourceId}-{index:D2}"),
                    100 + index,
                    ExplicitMappingOperationKind.ReplaceRange,
                    DynamicCtrlRamReplacementIds.Create(entry.Source.SourceId),
                    new ByteRange(entry.Block.SourceOffset, effectiveLength),
                    CompositionAddressSpaceIds.OutputImage,
                    new ByteRange(entry.Block.FirmwareRange.Start, effectiveLength),
                    OverlapPolicy.Reject,
                    alignment: 1,
                    reason: "Copy the selected CtrlRAM source prefix into the exact physical range selected from the reference firmware.");
                }),
        ];
        V2RuntimeReferenceReplaceFirmwareVersionEdit? firmwareVersionEdit =
            CtrlRamV2FirmwareVersionAdapter.Create(context.FirmwareVersionWritePlan);
        LegacyCombinerDiffDlmPolicy? diffDlmPolicy =
            context.CommandPlan?.Branch == LegacyCombinerPostbuildBranch.Cascade
                ? context.PostbuildProfile?.DiffDlmPolicy
                : null;
        TpCtrlRamPostbuildSource? diffDlmSource = diffDlmPolicy is null
            ? null
            : context.SelectedSources.SingleOrDefault(source =>
                source.ArtifactRole == TpCtrlRamPostbuildArtifactRole.DiffDlm);
        V2RuntimeReferenceReplacePostbuildPolicy? postbuildPolicy =
            diffDlmPolicy is null
                ? null
                : new V2RuntimeReferenceReplacePostbuildPolicy(
                    diffDlmPolicy.PolicyId,
                    diffDlmSource is null ? null : DynamicCtrlRamReplacementIds.Create(diffDlmSource.SourceId),
                    diffDlmSource?.Blocks.Select(block =>
                        new ByteRange(
                            block.SourceOffset,
                            block.FirmwareRange.Length)),
                    diffDlmSource is null
                        ? null
                        : CompositionPlanningIssueCodes.ReplaceCtrlRamDiffDlmPlaceholder,
                    diffDlmPolicy.FirmwareConfigBackupAuthority,
                    diffDlmPolicy.GetResolvedFirmwareConfigBackupAuthority(topology.ChipCount),
                    diffDlmPolicy.GetExpectedFirmwareConfigBackupStart(topology.ChipCount),
                    diffDlmPolicy.FirmwareConfigBackupLength,
                    CompositionPlanningIssueCodes.ReplaceCtrlRamFirmwareConfigBackupPlacementInvalid,
                    CompositionPlanningIssueCodes.ReplaceCtrlRamDynamicDiffDlmInactiveMutation,
                    CompositionPlanningIssueCodes.ReplaceCtrlRamFirmwareConfigBackupPlacementUnexpected);
        LegacyCombinerPostbuildCommandPlan commandPlan = context.CommandPlan ??
            throw new InvalidOperationException("CtrlRAM compilation requires one resolved postbuild command plan.");
        ByteRange[] stagedTargetRanges =
        [
            .. LegacyCombinerPostbuildPlanCompiler.GetStagedFileBlocks(commandPlan)
                .Select(static block => block.FirmwareRange),
        ];
        ExternalProcessorWriteRangeSection[] postbuildWriteRangeSections =
        [
            .. LegacyCombinerPostbuildPlanCompiler.GetAllowedWriteRangeSectionsForStagedSources(
                    commandPlan,
                    authorityCapacity,
                    stagedTargetRanges,
                    stagedTargetRanges),
        ];

        return new V2RuntimeReferenceReplaceCompileRequest(bindings, mappings, firmwareVersionEdit,
            postbuildPolicy, postbuildWriteRangeSections, commandPlan.ProtocolPlan, sourceEnvelope);
    }
}
