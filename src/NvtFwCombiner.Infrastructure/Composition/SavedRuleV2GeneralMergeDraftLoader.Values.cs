using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Infrastructure.Composition;

internal static partial class SavedRuleV2GeneralMergeDraftLoader
{
    private static bool TryReadRange(
        JsonElement parent,
        string propertyName,
        string path,
        List<SavedRuleValidationIssue> issues,
        out ByteRange range)
    {
        range = default;
        if (!parent.TryGetProperty(propertyName, out JsonElement value) ||
            value.ValueKind != JsonValueKind.Object ||
            !TryReadNonNegativeLong(value, "start", $"{path}.start", issues, out long start) ||
            !TryReadLong(value, "length", $"{path}.length", issues, 1,
                SavedRuleIssueCodes.IntegerPositive,
                "Property 'length' must be a positive integer.", out long length))
        {
            return false;
        }

        try
        {
            range = new ByteRange(start, length);
            return true;
        }
        catch (Exception exception) when (
            exception is ArgumentOutOfRangeException or OverflowException)
        {
            issues.Add(Issue(
                SavedRuleIssueCodes.RangeOverflow,
                "Saved Rule v2 byte range overflows.",
                path));
            return false;
        }
    }

    private static bool TryReadNonNegativeLong(
        JsonElement parent,
        string propertyName,
        string path,
        List<SavedRuleValidationIssue> issues,
        out long value)
    {
        return TryReadLong(parent, propertyName, path, issues, 0, SavedRuleIssueCodes.IntegerNegative,
            $"Property '{propertyName}' must be a non-negative integer.", out value);
    }

    private static bool TryReadLong(
        JsonElement parent,
        string propertyName,
        string path,
        List<SavedRuleValidationIssue> issues,
        long minimum,
        string issueCode,
        string message,
        out long value)
    {
        value = default;
        if (!parent.TryGetProperty(propertyName, out JsonElement element) ||
            !element.TryGetInt64(out value) ||
            value < minimum)
        {
            issues.Add(Issue(
                issueCode,
                message,
                path));
            return false;
        }

        return true;
    }

    private static string ReadRequiredString(
        JsonElement parent,
        string propertyName,
        string path,
        List<SavedRuleValidationIssue> issues)
    {
        if (!parent.TryGetProperty(propertyName, out JsonElement element) ||
            element.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(element.GetString()))
        {
            issues.Add(Issue(
                SavedRuleIssueCodes.StringRequired,
                $"Property '{propertyName}' must be a non-empty string.",
                path));
            return string.Empty;
        }

        return element.GetString()!;
    }

    private static SavedRuleV2InspectionResult Failed(
        IReadOnlyList<SavedRuleValidationIssue> issues)
    {
        return new SavedRuleV2InspectionResult(null, null, issues);
    }

    private static SavedRuleValidationIssue Issue(
        string code,
        string message,
        string path)
    {
        return new SavedRuleValidationIssue(code, message, path);
    }
}
