using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Infrastructure.FlashMaps;

internal static partial class BuiltInTpFlashMapCatalog
{
    /// <summary>Gets mapped CtrlRAM regions of an entry the shared selector already chose.</summary>
    internal static IReadOnlyList<TpFlashMapRegion> GetPostbuildMappedCtrlRamRegionsOf(
        TpFlashMapProfile profile,
        LegacyCombinerPostbuildCommandPlan plan)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(plan);
        return MappedRegions(profile, plan, GetSelectableStagedFileBlocks(plan));
    }

    private static TpFlashMapRegion[] MappedRegions(TpFlashMapProfile profile,
        LegacyCombinerPostbuildCommandPlan plan, IReadOnlyList<LegacyCombinerBlockArgument> blocks)
    {
        return [.. GetRegionsForPlan(profile, plan, TpFlashMapRegionKind.CtrlRam)
            .Where(region => blocks.Any(block => IsMappedBlock(region, block, profile.UseDeclaredRegionRanges)))];
    }

    /// <summary>Gets selectable CtrlRAM sources of a chosen entry for the topology of a profile and selection.</summary>
    internal static IReadOnlyList<TpCtrlRamPostbuildSource> GetPostbuildCtrlRamSourcesOf(
        TpFlashMapProfile? flashMapProfile,
        IcNumberSelection? selection,
        LegacyCombinerPostbuildProfile? postbuildProfile)
    {
        return flashMapProfile is null || postbuildProfile is null
            ? []
            : GetPostbuildCtrlRamSourcesOf(flashMapProfile, postbuildProfile.ResolvePlan(selection));
    }

    /// <summary>Gets selectable CtrlRAM sources from the chosen map and command plan.</summary>
    internal static IReadOnlyList<TpCtrlRamPostbuildSource> GetPostbuildCtrlRamSourcesOf(
        TpFlashMapProfile? flashMapProfile, LegacyCombinerPostbuildCommandPlan plan)
    {
        if (flashMapProfile is null)
        {
            return [];
        }
        ArgumentNullException.ThrowIfNull(plan);
        IReadOnlyList<LegacyCombinerBlockArgument> staged = GetSelectableStagedFileBlocks(plan);
        TpFlashMapRegion[] regions = MappedRegions(flashMapProfile, plan, staged);
        return
        [
            .. staged
            .Where(block => block.SourceKind == LegacyCombinerBlockSourceKind.StagedFile)
            .GroupBy(block => block.SourceFileName, StringComparer.Ordinal)
            .Where(group => !flashMapProfile.UseDeclaredRegionRanges ||
                group.All(block => regions.Any(region => IsMappedBlock(region, block, requireExactRange: true))))
            .OrderBy(group => group.Min(block => block.FirmwareRange.Start))
            .Select(group =>
            {
                LegacyCombinerBlockArgument[] blocks = [.. group];
                TpFlashMapRegion[] sourceRegions = [.. regions.Where(region =>
                    string.Equals(region.PostbuildFileName, group.Key, StringComparison.Ordinal) &&
                    blocks.Any(block => IsMappedBlock(region, block, flashMapProfile.UseDeclaredRegionRanges)))];
                string[] physicalRegionIds = [.. flashMapProfile.Regions
                    .Where(region =>
                    region.Kind == TpFlashMapRegionKind.CtrlRam &&
                    string.Equals(region.PostbuildFileName, group.Key, StringComparison.Ordinal))
                    .Select(region => region.RegionId)];
                string sourceId = physicalRegionIds.Length > 1
                    ? physicalRegionIds.Select(id => id.Split('-', 2)[0]).Distinct(StringComparer.Ordinal).Single()
                    : sourceRegions[0].RegionId;
                long mappedRequiredLength = blocks.Max(block =>
                    checked(block.SourceOffset + block.FirmwareRange.Length));
                LegacyCombinerDiffDlmPolicy? diffDlmPolicy =
                    plan.Branch == LegacyCombinerPostbuildBranch.Cascade &&
                    plan.Profile.DiffDlmPolicy is { } candidate &&
                    StringComparer.Ordinal.Equals(candidate.SourceFileName, group.Key)
                        ? candidate
                        : null;
                long requiredLength = diffDlmPolicy is null
                    ? mappedRequiredLength
                    : Math.Max(
                        mappedRequiredLength,
                        diffDlmPolicy.GetRequiredSourceLength(plan.TopologyCount));
                return new TpCtrlRamPostbuildSource(
                    sourceId,
                    group.Key,
                    blocks.Select(block => block.StagedArtifactId).Distinct(StringComparer.Ordinal).Single()!,
                    requiredLength,
                    blocks,
                    sourceRegions,
                    sourceRegions.Any(static region =>
                        region.Tags.Contains("diff", StringComparer.Ordinal))
                            ? TpCtrlRamPostbuildArtifactRole.DiffDlm
                            : TpCtrlRamPostbuildArtifactRole.CtrlRam);
            }),
        ];
    }

    private static IReadOnlyList<LegacyCombinerBlockArgument> GetSelectableStagedFileBlocks(
        LegacyCombinerPostbuildCommandPlan plan)
    {
        IReadOnlyList<LegacyCombinerBlockArgument> blocks =
            LegacyCombinerPostbuildPlanCompiler.GetStagedFileBlocks(plan);
        LegacyCombinerDiffDlmPolicy? policy =
            plan.Branch == LegacyCombinerPostbuildBranch.Cascade
                ? plan.Profile.DiffDlmPolicy
                : null;
        return policy is null
            ? blocks
            :
            [
                .. blocks.Where(block => !policy.IsIndependentNfBlock(block)),
            ];
    }

    private static TpFlashMapRegion[] ApplyPostbuildRangeOverrides(
        IEnumerable<TpFlashMapRegion> regions,
        LegacyCombinerPostbuildCommandPlan plan)
    {
        IReadOnlyList<LegacyCombinerBlockArgument> blocks = [.. plan.Commands.SelectMany(command => command.Blocks)];
        return [
            .. regions.Select(region => TryResolvePostbuildRange(region, blocks, out ByteRange range)
                ? new TpFlashMapRegion(
                    region.RegionId,
                    region.DisplayName,
                    region.Kind,
                    range,
                    region.Visibility,
                    region.PostbuildFileName,
                    region.Tags)
                : region),
        ];
    }

    private static bool TryResolvePostbuildRange(
        TpFlashMapRegion region,
        IReadOnlyList<LegacyCombinerBlockArgument> blocks,
        out ByteRange range)
    {
        LegacyCombinerBlockArgument[] candidates = [.. blocks.Where(block => IsPostbuildRangeOverrideCandidate(region, block))];
        if (candidates.Length == 0)
        {
            range = default;
            return false;
        }

        long start = candidates.Min(block => block.FirmwareRange.Start);
        long endExclusive = candidates.Max(block => block.FirmwareRange.EndExclusive);
        range = ByteRange.FromStartEndExclusive(start, endExclusive);
        return true;
    }

    private static bool IsPostbuildRangeOverrideCandidate(
        TpFlashMapRegion region,
        LegacyCombinerBlockArgument block)
    {
        return region.Range.Overlaps(block.FirmwareRange) &&
            (block.SourceKind == LegacyCombinerBlockSourceKind.StagedFile
            ? string.Equals(region.PostbuildFileName, block.SourceFileName, StringComparison.Ordinal)
            : region.RegionId.Contains("fw-config", StringComparison.OrdinalIgnoreCase) &&
            block.BlockId.Contains("fw-config", StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsMappedBlock(TpFlashMapRegion region, LegacyCombinerBlockArgument block, bool requireExactRange = false)
    {
        return string.Equals(region.PostbuildFileName, block.SourceFileName, StringComparison.Ordinal) &&
            (requireExactRange ? region.Range.Equals(block.FirmwareRange) : region.Range.Overlaps(block.FirmwareRange));
    }
}
