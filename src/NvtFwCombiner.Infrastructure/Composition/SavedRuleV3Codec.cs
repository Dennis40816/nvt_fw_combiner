using System.Text.Encodings.Web;
using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain;
using NvtFwCombiner.Domain.Composition;
using static NvtFwCombiner.Application.Authoring.AuthoringByteRangeCodec;

namespace NvtFwCombiner.Infrastructure.Composition;

internal static class SavedRuleV3Codec
{
    internal static SavedRuleInspection Read(JsonElement root, IcBuiltInFirmwareSource? source)
    {
        SavedRuleValidationIssue? issue = ReadRule(root, out SavedRuleV3? rule) ?? Validate(rule!, source);
        return issue is null ? new(null, rule, []) : new(null, null, [issue]);
    }

    private static SavedRuleValidationIssue? ReadRule(JsonElement root, out SavedRuleV3? rule)
    {
        rule = null;
        if (CheckObject(root, "$", "schemaVersion", "name", "ic", "mode", "output", "copies", "scripts") is { } shape)
        {
            return shape;
        }

        if (Text(root, "mode") != ExperienceIds.GeneralMerge)
        {
            return Invalid("$.mode", $"Expected '{ExperienceIds.GeneralMerge}'.");
        }

        JsonElement output = root.GetProperty("output");
        if (CheckObject(output, "$.output", "size", "fill") is { } outputIssue)
        {
            return outputIssue;
        }

        if (CheckHex(output, "$.output", "size", "fill") is { } hexIssue)
        {
            return hexIssue;
        }

        if (!new GeneralMergeInitializerInput(Text(output, "size"), Text(output, "fill"))
            .TryResolve(out GeneralMergeOutputInitializer? initializer, out CompositionIssue? error))
        {
            return new(error!.Code, error.Message,
                error.Code == GeneralMergeInitializerIssueCodes.FillByteInvalid ? "$.output.fill" : "$.output.size");
        }

        JsonElement copies = root.GetProperty("copies");
        if (copies.ValueKind != JsonValueKind.Array)
        {
            return Invalid("$.copies", "Expected an array of copies.");
        }

        List<GeneralMappingDraftRow> rows = [];
        foreach (JsonElement copy in copies.EnumerateArray())
        {
            string path = $"$.copies[{rows.Count}]";
            if ((CheckObject(copy, path, "from", "at", "to", "length") ??
                CheckHex(copy, path, "at", "to", "length")) is { } copyIssue)
            {
                return copyIssue;
            }

            string slot = Text(copy, "from");
            if (string.IsNullOrWhiteSpace(slot))
            {
                return Invalid(path + ".from", "Expected a slot name.");
            }

            AuthoringMappingState state = GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState(
                GeneralMergeIds.MappingId(rows.Count + 1), slot, Text(copy, "at"), Text(copy, "to"), Text(copy, "length"));
            if (state.Issue is { } range)
            {
                return new(range.Code, range.Message, path);
            }

            rows.Add(state.Mapping!);
        }

        JsonElement scripts = root.GetProperty("scripts");
        if (scripts.ValueKind != JsonValueKind.Array)
        {
            return Invalid("$.scripts", "Expected an array of scripts.");
        }

        List<UserScriptIdentity> identities = [];
        foreach (JsonElement script in scripts.EnumerateArray())
        {
            string path = $"$.scripts[{identities.Count}]";
            if (CheckObject(script, path, "name", "sha256") is { } scriptIssue)
            {
                return scriptIssue;
            }

            string name = Text(script, "name");
            string hash = Text(script, "sha256");
            if (!UserScriptIdentity.IsValidName(name))
            {
                return Invalid(path + ".name", "Expected a plain script filename.");
            }

            if (!CanonicalSha256.IsValid(hash))
            {
                return Invalid(path + ".sha256", "Expected 64 lowercase hexadecimal digits.");
            }

            identities.Add(new(name, hash));
        }

        rule = new(Text(root, "name"), Text(root, "ic"), new(initializer!, new GeneralMappingDraftState(rows)), [.. identities]);
        return null;
    }

    private static SavedRuleValidationIssue? Validate(SavedRuleV3 rule, IcBuiltInFirmwareSource? source)
    {
        return source?.ReadGeneralMergeParent(rule.Ic) is
            BuiltInFirmwareSourceResult<SavedRuleV2GeneralMergeAdmissionContext>.Available
            ? rule.ValidateLayout()
            : new(SavedRuleIssueCodes.IcUnavailable, $"IC '{rule.Ic}' does not offer Customized Merge.", "$.ic");
    }

    private static SavedRuleValidationIssue? CheckObject(JsonElement item, string path, params string[] fields)
    {
        if (item.ValueKind != JsonValueKind.Object)
        {
            return Invalid(path, "Expected an object.");
        }

        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (JsonProperty property in item.EnumerateObject())
        {
            if (!fields.Contains(property.Name, StringComparer.Ordinal))
            {
                return Invalid($"{path}.{property.Name}",
                    $"Unknown property '{property.Name}'. This file may come from a newer NFC.");
            }

            if (!seen.Add(property.Name))
            {
                return Invalid($"{path}.{property.Name}", $"Duplicate property '{property.Name}'.");
            }
        }

        return fields.FirstOrDefault(field => !seen.Contains(field)) is { } missing
            ? Invalid($"{path}.{missing}", $"Required property '{missing}' is missing.") : null;
    }

    private static SavedRuleValidationIssue? CheckHex(JsonElement item, string path, params string[] fields)
    {
        foreach (string field in fields)
        {
            string value = Text(item, field);
            if (!value.StartsWith("0x", StringComparison.Ordinal) || value.Length == 2 ||
                !value.Skip(2).All(char.IsAsciiHexDigit))
            {
                return Invalid($"{path}.{field}", "Expected a string with 0x followed by hexadecimal digits.");
            }
        }

        return null;
    }

    private static string Text(JsonElement item, string field)
    {
        JsonElement value = item.GetProperty(field);
        return value.ValueKind == JsonValueKind.String ? value.GetString()! : string.Empty;
    }

    private static SavedRuleValidationIssue Invalid(string path, string message)
    {
        return new(SavedRuleIssueCodes.V3ContractInvalid, message, path);
    }

    internal static SavedRuleValidationIssue? Write(SavedRuleV3 rule, IcBuiltInFirmwareSource? source, out byte[]? bytes)
    {
        bytes = null;
        if (Validate(rule, source) is { } issue)
        {
            return issue;
        }

        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream, new JsonWriterOptions
        {
            Indented = true,
            NewLine = "\n",
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }))
        {
            writer.WriteStartObject();
            writer.WriteString("schemaVersion", "3.0");
            writer.WriteString("name", rule.Name);
            writer.WriteString("ic", rule.Ic);
            writer.WriteString("mode", ExperienceIds.GeneralMerge);
            writer.WriteStartObject("output");
            writer.WriteString("size", FormatHex(rule.Layout.OutputInitializer.Capacity, 5));
            writer.WriteString("fill", FormatHex(rule.Layout.OutputInitializer.FillByte, 2));
            writer.WriteEndObject();
            writer.WriteStartArray("copies");
            foreach (GeneralMappingDraftRow row in rule.Layout.Mappings.Rows)
            {
                writer.WriteStartObject();
                writer.WriteString("from", row.Source.Reference);
                writer.WriteString("at", FormatHex(row.SourceRange.Start, 5));
                writer.WriteString("to", FormatHex(row.TargetRange.Start, 5));
                writer.WriteString("length", FormatHex(row.TargetRange.Length, 5));
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteStartArray("scripts");
            foreach (UserScriptIdentity script in rule.Scripts)
            {
                writer.WriteStartObject();
                writer.WriteString("name", script.Name);
                writer.WriteString("sha256", script.Sha256);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        stream.WriteByte((byte)'\n');
        bytes = stream.ToArray();
        return null;
    }
}
