// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.RuleRun;

internal sealed partial class IcRuleRunAdapter
{
    public ValueTask<RuleRunSourceResult<RuleRunSavedFacts>> ReadSavedFactsAsync(RuleRunHandle handle, CancellationToken token)
    {
        return BoundaryAsync("check", () =>
        {
            token.ThrowIfCancellationRequested();
            if (handle is not IcRunHandle authority)
            {
                return ValueTask.FromResult(Block<RuleRunSavedFacts>("rule.source.invalid-handle", "rule"));
            }
            IcRuleSelection selection = authority.Selection;
            RuleRunSavedFacts facts = new(selection.Ic.Sizes,
                [.. selection.Layout.Regions.Values.Where(static region => region.Origin == "map")
                    .Select(static region => new RuleRunRegion(region.Id,
                        new FirmwareAddressedRange(region.Space, region.Range), Access(region.Access)))],
                [.. selection.Layout.Integrity.Select(static integrity => new RuleRunIntegrity(integrity.Id, integrity.Kind,
                    [.. integrity.ReadLocations.Select(static range => new FirmwareAddressedRange(range.Space, range.Range))]))],
                selection.Naming.Tokens.Any(static token => token.Formatter == "dpcmi-version"));
            return ValueTask.FromResult(Ok(facts));
        });
    }

    private static RegionAccessKind Access(string? access)
    {
        return access switch
        {
            "hidden" => RegionAccessKind.Hidden,
            "read-only" => RegionAccessKind.ReadOnly,
            "whole" => RegionAccessKind.Whole,
            "parts" => RegionAccessKind.Parts,
            "explicit" => RegionAccessKind.ExplicitRange,
            _ => throw new ArgumentException("An access declaration is required.", nameof(access)),
        };
    }
}
