using System.Globalization;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Localized wording for the inspector's typed nonstandard DP length advisory.</summary>
internal static class DpSizeWarningText
{
    internal static (string Title, string Detail) Get(ShellLanguage language,
        long? actualLength, IReadOnlyList<long>? expectedOuterLengths)
    {
        string actual = actualLength?.ToString("N0", CultureInfo.CurrentCulture) ?? string.Empty;
        bool chinese = language == ShellLanguage.ChineseTraditional;
        string? expected = expectedOuterLengths?.Count is > 0
            ? string.Join(" / ", expectedOuterLengths.Select(length => length.ToString("N0", CultureInfo.CurrentCulture)))
            : null;
        string summary = (chinese, expected, actualLength) switch
        {
            (true, null, null) => "DP BIN 大小與此 IC 的預期大小不同",
            (true, null, _) => $"DP BIN 大小 {actual} bytes 與此 IC 的預期大小不同",
            (true, _, null) => $"DP BIN 預期 {expected} bytes",
            (true, _, _) => $"DP BIN 大小 {actual} bytes，預期 {expected} bytes",
            (false, null, null) => "DP BIN size differs from the expected size for this IC",
            (false, null, _) => $"DP BIN size {actual} bytes differs from the expected size for this IC",
            (false, _, null) => $"DP BIN expected {expected} bytes",
            (false, _, _) => $"DP BIN size is {actual} bytes; expected {expected} bytes",
        };
        return (summary, chinese
            ? $"{summary}；可能是客製的 OSD 應用。請確認選擇的 BIN。"
            : $"{summary}. This may be a customized OSD application. Confirm the selected BIN.");
    }
}
