// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal sealed partial record IcFacts
{
    internal ImmutableArray<IcFlashMap> FlashMaps { get; init; } = [];
}

internal sealed record IcFlashMap(
    string IcId, string OverviewSource, CommonFirmwareVersion EffectiveVersion,
    long FirmwareConfigPrimaryStart, long TpPrefixLength, ImmutableArray<long> FullFlashCapacities,
    string BaseShapeEvidence, string Evidence, bool UseDeclaredRegionRanges,
    ImmutableArray<IcFlashMapRegion> Regions, SourceMark Mark);

internal sealed record IcFlashMapRegion(
    string Id, string DisplayName, string Kind, ByteRange Range, string Visibility,
    string? ArtifactId, ImmutableArray<string> Tags, SourceMark Mark);

internal static partial class IcFileTreeLoader
{
    // A shared overview can reference another member's expanded layout. Bind only after all ICs exist.
    private static void BindFlashMaps(ImmutableDictionary<string, IcFacts>.Builder ics,
        ImmutableDictionary<string, YamlMapping> documents, ImmutableDictionary<string, IcRule> rules)
    {
        foreach ((string path, YamlMapping document) in documents)
        {
            if (!ics.TryGetValue(path, out IcFacts? owner) || Optional(document, "flash-maps") is not { } maps)
            {
                continue;
            }

            ImmutableArray<IcFlashMap>.Builder profiles = ImmutableArray.CreateBuilder<IcFlashMap>();
            foreach (YamlNode map in Items(maps))
            {
                foreach (YamlNode member in Items(map, "members"))
                {
                    string id = Text(member, "ic");
                    IcFacts ic = ics.Values.FirstOrDefault(item => item.IcIds.Contains(id, StringComparer.Ordinal))
                        ?? throw Error(member, IcFileErrorCode.DanglingReference, id);
                    IcLayout layout = Find(ic.Layouts, Text(member, "layout"), member);
                    long? prefix = ic.Bindings.Values.Where(binding => binding.IcRefs.Contains(id))
                        .SelectMany(binding => binding.Plans.Where(link => rules[binding.RuleId].Plans[link.PlanId].Traits.IsCtrlRam))
                        .Min(link => ic.Layouts[link.LayoutId].Size.Length);
                    string shape = OptionalText(member, "base-shape-evidence") ?? Text(map, "base-shape-evidence");
                    IcRegion config = Find(layout.Regions, "fw-config-source", member);
                    Require(config.Space == "flash", member, config.Id);
                    IEnumerable<IcLayout> capacities = Optional(map, "capacity-layouts") is { } references
                        ? Items(references).Select(item => Find(owner.Layouts, Text(item), item))
                        : [layout];
                    string overview = OptionalText(member, "overview-source") ?? Text(map, "overview-source");
                    profiles.Add(new IcFlashMap(id, overview, FlashMapVersion(map, ic, layout),
                        config.Range.Start, prefix ?? throw Error(member, IcFileErrorCode.MissingFact, "tp-prefix"),
                        [.. capacities.Select(item => item.Size.Length ?? throw Error(member, IcFileErrorCode.MissingFact, item.Id))],
                        shape, OptionalText(member, "evidence") ?? shape,
                        Optional(map, "use-declared-region-ranges") is { } policy && Boolean(policy),
                        [.. Items(map, "regions").Select(row => FlashMapRegion(row, owner, layout))], member.Mark));
                }
            }
            ics[path] = owner with { FlashMaps = profiles.ToImmutable() };
        }
    }

    private static CommonFirmwareVersion FlashMapVersion(YamlNode map, IcFacts ic, IcLayout layout)
    {
        if (OptionalText(map, "version-binding") is not { } id)
        {
            return CommonFirmwareVersion.MinimumSupported;
        }

        IcRuleBinding binding = Find(ic.Bindings, id, map);
        string[] versions = [.. binding.Variants.SelectMany(static variant => variant.Cases)
            .Where(item => item.LayoutId == layout.Id).SelectMany(static item => item.When.Conditions)
            .OfType<WhenCondition<IcFactValue>.AtLeast>()
            .Where(static term => term.FactId == "fields.common-fw-version")
            .Select(static term => term.Minimum.Text).Distinct(StringComparer.Ordinal)];
        return versions is [string lower] && CommonFirmwareVersion.TryParse(lower, out CommonFirmwareVersion version)
            ? version : throw Error(map, IcFileErrorCode.DanglingReference, id);
    }

    private static IcFlashMapRegion FlashMapRegion(YamlNode row, IcFacts owner, IcLayout memberLayout)
    {
        // An explicit layout belongs to the overview owner, so every member shows the owner's row.
        IcLayout layout = OptionalText(row, "layout") is { } id ? Find(owner.Layouts, id, row) : memberLayout;
        IcEndpoint.Region at = (IcEndpoint.Region)IcRuleBinder.Endpoint(Required(row, "at"));
        ByteRange range = IcRuleRanges.Resolve(layout, at).Range;
        IcRegion region = layout.Regions[at.RegionId];
        Require(at.Space == "flash" && region.Space == at.Space, row, region.Id);
        bool ctrlRam = region is { Owner: "tp", Kind: "ctrlram" };
        string viewId = OptionalText(row, "alias") ?? (ctrlRam
            ? region.Id.Replace("-ctrlram", string.Empty, StringComparison.Ordinal).Split("-fw", StringSplitOptions.None)[0]
            : region.Id);
        return new IcFlashMapRegion(viewId, Text(row, "display-name"), ctrlRam ? "ctrlram" : Text(row, "kind"),
            range, OptionalText(row, "visibility") ?? "always", OptionalText(row, "artifact"), Strings(row, "tags"), row.Mark);
    }
}
