using Avalonia.Data.Converters;

namespace NvtFwCombiner.Presentation.Avalonia;

/// <summary>Display-only labels for canonical IC identities.</summary>
public static class IcDisplayConverters
{
    private const string IcIdWithoutSuffix = "NT51928";

    /// <summary>Maps IC ids to labels without changing selection values.</summary>
    public static FuncValueConverter<string, string> DisplayName { get; } = new(GetDisplayName);

    /// <summary>Returns the IC label while preserving unlisted identities.</summary>
    internal static string GetDisplayName(string? icId)
    {
        return icId is { Length: 7 } && icId.StartsWith("NT519", StringComparison.Ordinal)
            && char.IsAsciiDigit(icId[5]) && char.IsAsciiDigit(icId[6])
            && !StringComparer.Ordinal.Equals(icId, IcIdWithoutSuffix)
            ? $"{icId}TT"
            : icId ?? string.Empty;
    }
}
