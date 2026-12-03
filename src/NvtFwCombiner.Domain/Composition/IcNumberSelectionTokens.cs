using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Domain.Composition;

/// <summary>Stable IC number selection tokens shared by catalogs, CLI, and UI adapters.</summary>
public static class IcNumberSelectionTokens
{
    /// <summary>Single-chip selector token.</summary>
    public const string SingleChip = "single";

    /// <summary>Cascade selector token for multi-chip workflows without an explicit numeric count.</summary>
    public const string Cascade = "cascade";

    /// <summary>Reviewed two-to-eight-chip cascade selector token.</summary>
    public const string CascadeTwoToEight = "cascade_2to8";

    /// <summary>Topology of a chip count chosen through the IC number selector: one chip, or the two-to-eight cascade.</summary>
    public static TopologySelection NumberSelectorTopology(int chipCount)
    {
        return new TopologySelection(chipCount, chipCount == 1 ? SingleChip : CascadeTwoToEight,
            TopologySelectionSource.Requested, "number-selector");
    }

    /// <summary>Returns true when the value is the stable single-chip selector token.</summary>
    public static bool IsSingle(string? value)
    {
        return string.Equals(value, SingleChip, StringComparison.OrdinalIgnoreCase);
    }
}
