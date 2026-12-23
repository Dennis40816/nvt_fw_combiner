// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.FlashMaps;

internal static partial class BuiltInTpFlashMapCatalog
{
    // Keep staged artifact resolution on the same admitted snapshot as the overview.
    internal static IcFileResult<Catalog> Project(IcBuiltInFirmwareSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return IcDocument.Bind(() => ProjectMaps(source), static error => new IcFileResult<Catalog>.Failure(error));
    }

    private static IcFileResult<Catalog> ProjectMaps(IcBuiltInFirmwareSource source)
    {
        IcRuleCatalog catalog = source.Catalog.Require();
        IReadOnlyList<LegacyCombinerPostbuildProfile> postbuild = source.Publication.ReadPostbuildProfiles().Require();
        IcFlashMap[] maps = [.. catalog.Ics.Values.SelectMany(static ic => ic.FlashMaps)];
        foreach (IGrouping<string, IcFlashMap> group in maps.GroupBy(static map => map.IcId))
        {
            if (group.DistinctBy(static map => map.EffectiveVersion).Count() != group.Count())
            {
                return new IcFileResult<Catalog>.Failure(new IcFileError(IcFileErrorCode.DuplicateId, group.First().Mark, group.Key));
            }
            if (group.Min(static map => map.EffectiveVersion) != CommonFirmwareVersion.MinimumSupported)
            {
                return new IcFileResult<Catalog>.Failure(new IcFileError(IcFileErrorCode.MissingFact, group.First().Mark, group.Key));
            }
        }

        List<TpFlashMapProfile> profiles = [];
        foreach (IcFlashMap map in maps)
        {
            LegacyCombinerPostbuildProfile[] candidates = [.. postbuild.Where(profile => profile.IcId == map.IcId)
                .OrderBy(static profile => profile.EffectiveCommonFwVersion)];
            if (CommonFwVersionIntervalSelector.Select(candidates, static profile => profile.EffectiveCommonFwVersion.CanonicalVersion,
                map.EffectiveVersion, out int index) != CommonFwVersionIntervalSelector.SelectionResult.Selected)
            {
                return new IcFileResult<Catalog>.Failure(new IcFileError(IcFileErrorCode.DanglingReference, map.Mark, map.IcId));
            }

            LegacyCombinerPostbuildProfile selected = candidates[index];
            ILookup<string?, string> files = selected.PlanSelectors.Select(selector => selected.ResolvePlan(selector))
                .SelectMany(LegacyCombinerPostbuildPlanCompiler.GetStagedFileBlocks)
                .ToLookup(static block => block.StagedArtifactId, static block => block.SourceFileName, StringComparer.Ordinal);
            List<TpFlashMapRegion> regions = [];
            foreach (IcFlashMapRegion row in map.Regions)
            {
                string? file = null;
                if (row.ArtifactId is { } artifact)
                {
                    string[] names = [.. files[artifact].Distinct(StringComparer.Ordinal)];
                    if (names is not [string name])
                    {
                        return new IcFileResult<Catalog>.Failure(new IcFileError(IcFileErrorCode.DanglingReference, row.Mark, artifact));
                    }
                    file = name;
                }
                regions.Add(CreateRegion(row, file));
            }
            if (regions.Select(static region => region.RegionId).Distinct(StringComparer.Ordinal).Count() != regions.Count)
            {
                return new IcFileResult<Catalog>.Failure(new IcFileError(IcFileErrorCode.DuplicateId, map.Mark, map.IcId));
            }

            CommonFirmwareVersion version = map.EffectiveVersion;
            profiles.Add(new TpFlashMapProfile(map.IcId, map.OverviewSource, map.FirmwareConfigPrimaryStart,
                map.TpPrefixLength, map.FullFlashCapacities, map.BaseShapeEvidence, regions, map.Evidence,
                new LegacyCombinerCommonFwVersion(version.Major, version.Minor, version.Additional), map.UseDeclaredRegionRanges));
        }
        return new IcFileResult<Catalog>.Success(new Catalog(profiles));
    }

    private static TpFlashMapRegion CreateRegion(IcFlashMapRegion source, string? file)
    {
        return new TpFlashMapRegion(
            source.Id,
            source.DisplayName,
            source.Kind switch
            {
                "dp" => TpFlashMapRegionKind.Dp,
                "ctrlram" => TpFlashMapRegionKind.CtrlRam,
                "customer-info" => TpFlashMapRegionKind.CustomerInfo,
                "project-id" => TpFlashMapRegionKind.ProjectId,
                "other" => TpFlashMapRegionKind.Other,
                _ => IcDocument.Refuse<TpFlashMapRegionKind>(new IcFileError(IcFileErrorCode.InvalidField, source.Mark, source.Id)),
            },
            source.Range,
            source.Visibility switch
            {
                "always" => TpFlashMapRegionVisibility.Always,
                "single-chip-only" => TpFlashMapRegionVisibility.SingleChipOnly,
                "multi-chip-only" => TpFlashMapRegionVisibility.MultiChipOnly,
                "two-chip-and-above" => TpFlashMapRegionVisibility.TwoChipAndAbove,
                "three-chip-and-above" => TpFlashMapRegionVisibility.ThreeChipAndAbove,
                _ => IcDocument.Refuse<TpFlashMapRegionVisibility>(new IcFileError(IcFileErrorCode.InvalidField, source.Mark, source.Id)),
            },
            file,
            source.Tags);
    }
}
