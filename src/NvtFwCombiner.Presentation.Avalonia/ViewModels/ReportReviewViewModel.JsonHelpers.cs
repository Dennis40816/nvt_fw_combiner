using System.Text.Json;
using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ReportReviewViewModel
{
    private static ReportRange? GetRangeOrNull(JsonElement element, string propertyName)
    {
        return TryGetRange(element, propertyName) is { } range ? ReadRange(range) : null;
    }

    private static JsonElement? TryGetRange(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out JsonElement range) && range.ValueKind == JsonValueKind.Object
            ? range
            : null;
    }

    private static ReportRange ReadRange(JsonElement range)
    {
        return (GetLong(range, "Start"), GetLong(range, "EndExclusive"), GetLong(range, "Length"));
    }

    private static string FormatRange(ReportRange? range)
    {
        return range is { } value
            ? AuthoringByteRangeCodec.FormatRange(value.Start, value.EndExclusive, value.Length) : string.Empty;
    }

    private static JsonElement? GetValueOrNull(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out JsonElement value) && value.ValueKind != JsonValueKind.Null
            ? value
            : null;
    }

    private static string? GetStringOrNull(JsonElement element, string propertyName)
    {
        return GetValueOrNull(element, propertyName)?.ToString();
    }

    private static string GetString(JsonElement element, string propertyName)
    {
        return GetStringOrNull(element, propertyName) ?? string.Empty;
    }

    private static long GetLong(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out JsonElement value) && value.TryGetInt64(out long number)
            ? number
            : 0;
    }

    private static bool GetBool(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out JsonElement value) &&
            value.ValueKind is JsonValueKind.True or JsonValueKind.False &&
            value.GetBoolean();
    }
}
