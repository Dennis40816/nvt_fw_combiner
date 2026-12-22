// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Infrastructure.Composition;

/// <summary>Pure formatting of declared topology facts into exact route axes.</summary>
internal static class HeadlessRouteSelection
{
    internal static string? TryFormatIcCountVariant(
        TopologyRequirement requirement,
        IcNumberInputMode? inputMode)
    {
        return requirement.Kind != TopologyRequirementKind.None
            ? FormatIcCountVariant(requirement)
            : inputMode switch
            {
                null => "selector-free",
                IcNumberInputMode.SingleSelector => "1-ic",
                IcNumberInputMode.CascadeSelector => "2-plus-ic",
                IcNumberInputMode.NumericSelector => null,
                _ => throw new InvalidOperationException(
                    "Unknown IC Count input mode."),
            };
    }

    internal static string FormatIcCountVariant(TopologyRequirement requirement)
    {
        return requirement.Kind switch
        {
            TopologyRequirementKind.None => "selector-free",
            TopologyRequirementKind.SingleChip => "1-ic",
            TopologyRequirementKind.ExactCount =>
                FormattableString.Invariant(
                    $"{requirement.ExactChipCount}-ic"),
            TopologyRequirementKind.Cascade
                when requirement.MaximumChipCount is { } maximum =>
                FormattableString.Invariant(
                    $"{requirement.MinimumChipCount}-{maximum}-ic"),
            TopologyRequirementKind.Cascade =>
                FormattableString.Invariant(
                    $"{requirement.MinimumChipCount}-plus-ic"),
            _ => throw new InvalidOperationException(
                "Unknown topology requirement kind."),
        };
    }

    internal static TopologySelection? CreateTopologySelection(
        TopologyRequirement requirement,
        string mapId)
    {
        int? count = requirement.Kind switch
        {
            TopologyRequirementKind.None => null,
            TopologyRequirementKind.SingleChip => 1,
            TopologyRequirementKind.ExactCount => requirement.ExactChipCount,
            TopologyRequirementKind.Cascade => requirement.MinimumChipCount,
            _ => throw new InvalidOperationException(
                "Unknown topology requirement kind."),
        };
        return count is null
            ? null
            : new TopologySelection(
                count.Value,
                $"{count.Value} IC",
                TopologySelectionSource.Requested,
                $"canonical-route:{mapId}");
    }
}
