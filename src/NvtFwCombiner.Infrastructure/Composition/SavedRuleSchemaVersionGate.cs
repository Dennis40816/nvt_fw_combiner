using System.Text.Json;
using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Infrastructure.Composition;

internal static class SavedRuleSchemaVersionGate
{
    internal static SavedRuleInspection Inspect(JsonElement root, IcBuiltInFirmwareSource? source)
    {
        string? version = root.ValueKind == JsonValueKind.Object &&
            root.TryGetProperty("schemaVersion", out JsonElement value) &&
            value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        if (version == "2.0")
        {
            SavedRuleV2InspectionResult result = SavedRuleV2Inspector.Inspect(root, source);
            return new(result, null, result.Issues);
        }

        if (version == "3.0")
        {
            return SavedRuleV3Codec.Read(root, source);
        }

        bool newer = Version.TryParse(version, out Version? parsed)
            ? parsed > new Version(3, 0)
            : int.TryParse(version, System.Globalization.CultureInfo.InvariantCulture, out int major) && major > 3;
        string message = version == "1.0"
            ? "Saved Rule v1 is retired; migrate the document to Saved Rule v2 before validation or execution."
            : newer
                ? "This Saved Rule needs a newer NFC."
                : "Saved Rule schemaVersion must be '2.0' or '3.0'.";
        return new(null, null, [new(SavedRuleIssueCodes.SchemaVersionUnsupported, message, "$.schemaVersion")]);
    }
}
