using System.Text;
using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Infrastructure.Files;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed class BuiltInSavedRuleAuthoring(IBuiltInFirmwareSource firmwareSource) : ISavedRuleAuthoring
{
    public SavedRuleV2InspectionResult InspectSavedRuleV2(string path)
    {
        SavedRuleInspection result = InspectSavedRule(path);
        return result.V2 ?? new(null, null, result.V3 is null ? result.Issues :
            [new(SavedRuleIssueCodes.SchemaVersionUnsupported, "Saved Rule schemaVersion must be '2.0'.", "$.schemaVersion")]);
    }

    public SavedRuleValidationIssue? WriteSavedRuleV3(SavedRuleV3 rule, out byte[]? bytes)
    {
        return SavedRuleV3Codec.Write(rule, firmwareSource as IcBuiltInFirmwareSource, out bytes);
    }

    public SavedRuleInspection InspectSavedRule(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string text = string.Empty;
        try
        {
            string fullPath = ProtectedPathGuard.CombineFullPath(".", path);
            if (!File.Exists(fullPath))
            {
                return Failed(SavedRuleIssueCodes.FileNotFound, $"Saved Rule JSON was not found: {fullPath}");
            }

            byte[] bytes = File.ReadAllBytes(fullPath);
            text = new UTF8Encoding(false, true).GetString(bytes).TrimStart('\uFEFF');
            using JsonDocument document = JsonDocument.Parse(text);
            return SavedRuleSchemaVersionGate.Inspect(document.RootElement, firmwareSource as IcBuiltInFirmwareSource);
        }
        catch (JsonException) when (text.Contains("schema-version:", StringComparison.Ordinal))
        {
            return Failed(SavedRuleIssueCodes.SchemaVersionUnsupported,
                "IC YAML Saved Rules are retired. Supply a Saved Rule 2.0 or 3.0 JSON document.");
        }
        catch (Exception exception) when (exception is JsonException or DecoderFallbackException)
        {
            return Failed(SavedRuleIssueCodes.JsonInvalid, $"Saved Rule JSON is invalid: {exception.Message}");
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return Failed(SavedRuleIssueCodes.FileNotFound, $"Saved Rule JSON was not found: {exception.Message}");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return Failed(SavedRuleIssueCodes.FileReadFailed, $"Saved Rule JSON could not be read: {exception.Message}");
        }
    }

    private static SavedRuleInspection Failed(string code, string message)
    {
        return new(null, null, [new(code, message, "$")]);
    }
}
