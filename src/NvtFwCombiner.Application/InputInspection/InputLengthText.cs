namespace NvtFwCombiner.Application.InputInspection;

/// <summary>Shared wording for a list of accepted input lengths.</summary>
public static class InputLengthText
{
    /// <summary>Formats lengths in their supplied order without changing the accepted set.</summary>
    public static string FormatCapacities(IEnumerable<long> capacities)
    {
        return string.Join(" / ", (capacities ?? throw new ArgumentNullException(nameof(capacities)))
            .Select(static capacity => $"0x{capacity:X}"));
    }
}
