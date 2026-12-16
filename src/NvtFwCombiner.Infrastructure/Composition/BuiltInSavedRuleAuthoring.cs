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
            using (StreamReader reader = new(new MemoryStream(bytes, writable: false)))
            {
                text = reader.ReadToEnd();
            }

            using JsonDocument document = JsonDocument.Parse(text);
            SavedRuleInspection inspection =
                SavedRuleSchemaVersionGate.Inspect(document.RootElement, firmwareSource as IcBuiltInFirmwareSource);
            if (inspection.V3 is not null)
            {
                // A 3.0 file is UTF-8 only. A 2.0 file keeps its byte order mark detection.
                _ = new UTF8Encoding(false, true).GetString(bytes);
            }

            return inspection;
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
