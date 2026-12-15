using System.Globalization;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Localized wording for the inspector's typed nonstandard DP length advisory.</summary>
internal static class DpSizeWarningText
{
    internal static (string Title, string Detail) Get(ShellLanguage language,
        long? actualLength, IReadOnlyList<long>? expectedOuterLengths)
    {
        string actual = actualLength?.ToString("N0", CultureInfo.CurrentCulture) ?? string.Empty;
        var text = ShellTextResources.For(language);
        string? expected = expectedOuterLengths?.Count is > 0
            ? string.Join(" / ", expectedOuterLengths.Select(length => length.ToString("N0", CultureInfo.CurrentCulture)))
            : null;
        string summary = (expected, actualLength) switch
        {
            (null, null) => text.Get("DpSizeMismatch"),
            (null, _) => text.Format("DpSizeActual", actual),
            (_, null) => text.Format("DpSizeExpected", expected),
            _ => text.Format("DpSizeActualAndExpected", actual, expected),
        };
        return (summary, text.Format("DpSizeWarningDetail", summary));
    }
}
