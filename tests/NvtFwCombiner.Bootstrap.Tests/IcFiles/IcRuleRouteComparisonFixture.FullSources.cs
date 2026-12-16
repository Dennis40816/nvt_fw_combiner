// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Globalization;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

internal static partial class IcRuleRouteComparisonFixture
{
    internal static (V2ExplicitMappingInputBinding[] Bindings, ExplicitMapping[] Mappings,
        V2RuntimeReferenceReplacePostbuildPolicy? Placement) CreateFullSourceInputs(
        string ic, byte[] reference, LegacyCombinerPostbuildCommandPlan command, int extraSourceLength,
        LegacyCombinerPostbuildBranch expectedBranch)
    {
        Assert.True(BuiltInTpFlashMapCatalog.TrySelect(ic, command.Profile.EffectiveCommonFwVersion.ToString(),
            out TpFlashMapProfile? flashMap, out string? issue), issue);
        IReadOnlyList<TpCtrlRamPostbuildSource> sources = BuiltInTpFlashMapCatalog.GetPostbuildCtrlRamSourcesOf(flashMap, command);
        Assert.NotEmpty(sources);
        BuiltInCtrlRamAuthoringAdapter.CtrlRamReplaceRunContext context = new(
            IcNumberSelection.FromToken(command.TopologyCount.ToString(CultureInfo.InvariantCulture)), null, null, reference,
            command.Profile, command, null, null, [.. sources.SelectMany(static source => source.Regions)], sources, sources,
            sources.ToDictionary(static source => source.SourceId,
                source => checked(source.RequiredLength + (source.ArtifactRole == TpCtrlRamPostbuildArtifactRole.DiffDlm ? extraSourceLength : 0)),
                StringComparer.Ordinal), [], []);
        V2ExplicitMappingInputBinding[] bindings =
        [
            new("reference-base", "reference-base", reference.LongLength),
            .. context.SelectedSources.Select(source => new V2ExplicitMappingInputBinding(
                DynamicCtrlRamReplacementIds.Create(source.SourceId), "ctrlram-source", context.SelectedSourceLengths[source.SourceId])),
        ];
        ExplicitMapping[] mappings = [.. context.SelectedSources.SelectMany(source => source.Blocks
            .OrderBy(static block => block.FirmwareRange.Start).ThenBy(static block => block.SourceOffset)
            .Select(block => (Source: source, Block: block))).Select((entry, index) => new ExplicitMapping(
                $"full-source-{index}", 100 + index, ExplicitMappingOperationKind.ReplaceRange,
                DynamicCtrlRamReplacementIds.Create(entry.Source.SourceId), new ByteRange(entry.Block.SourceOffset, entry.Block.FirmwareRange.Length),
                CompositionAddressSpaceIds.OutputImage, entry.Block.FirmwareRange, OverlapPolicy.Reject, 1, "Full product-selected source block"))];
        TpCtrlRamPostbuildSource? diff = context.SelectedSources.FirstOrDefault(static source => source.ArtifactRole == TpCtrlRamPostbuildArtifactRole.DiffDlm);
        V2RuntimeReferenceReplacePostbuildPolicy? placement = CreatePlacementPolicy(command, command.TopologyCount, diff);
        Assert.Equal(expectedBranch, command.Branch);
        Assert.True(expectedBranch != LegacyCombinerPostbuildBranch.Cascade ||
            command.Profile.DiffDlmPolicy is null || placement?.SourceAddressSpaceId is not null,
            "A cascade DiffDLM source must activate the independent source-validation admission.");
        return (bindings, mappings, placement);
    }
}
