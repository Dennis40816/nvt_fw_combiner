using Avalonia.Data.Converters;

namespace NvtFwCombiner.Presentation.Avalonia;

/// <summary>Display-only labels for canonical IC identities.</summary>
public static class IcDisplayConverters
{
    private static readonly string[] TtIcIds =
    [
        "NT51927",
    ];

    /// <summary>Maps IC ids to labels without changing selection values.</summary>
    public static FuncValueConverter<string, string> DisplayName { get; } = new(GetDisplayName);

    /// <summary>Returns the IC label while preserving unlisted identities.</summary>
    internal static string GetDisplayName(string? icId)
    {
        return TtIcIds.Contains(icId, StringComparer.Ordinal) ? $"{icId}TT" : icId ?? string.Empty;
    }
}
