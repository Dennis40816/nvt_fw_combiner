// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace NvtFwCombiner.Profiles.IcFiles;

// The checked-in structure C schemas own the field vocabulary. This reads their
// restricted validation subset, matching check_ic_files.py's fallback evaluator.
internal static class IcSchemaValidator
{
    internal static void Validate(YamlNode node, JsonElement schema)
    {
        if (Explain(node, schema, schema, "$") is { } error)
        {
            throw new IcBindingException(error);
        }
    }

    // Diagnostics project the same validation decision; they do not admit a
    // document independently. Union branches are ranked by their declared keys.
    private static IcFileError? Explain(YamlNode node, JsonElement rule, JsonElement root, string path)
    {
        if (Valid(node, rule, root))
        {
            return null;
        }

        if (rule.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            return new IcFileError(IcFileErrorCode.InvalidField, node.Mark, path);
        }

        if (rule.TryGetProperty("$ref", out JsonElement reference))
        {
            return Explain(node, root.GetProperty("$defs").GetProperty(reference.GetString()!.Split('/')[^1]), root, path);
        }

        if (rule.TryGetProperty("oneOf", out JsonElement alternatives))
        {
            JsonElement[] ranked = [.. alternatives.EnumerateArray().OrderByDescending(branch => BranchScore(node, branch))];
            if (!ranked.Any(branch => Valid(node, branch, root)))
            {
                return Explain(node, ranked[0], root, path);
            }
        }

        if (node is YamlMapping mapping)
        {
            if (rule.TryGetProperty("required", out JsonElement required))
            {
                foreach (JsonElement key in required.EnumerateArray())
                {
                    if (IcDocument.Optional(node, key.GetString()!) is null)
                    {
                        return new IcFileError(IcFileErrorCode.MissingField, node.Mark, path + "." + key.GetString());
                    }
                }
            }

            bool hasProperties = rule.TryGetProperty("properties", out JsonElement properties);
            foreach (YamlEntry entry in mapping.Entries)
            {
                string fieldPath = path + "." + entry.Key.Text;
                if (hasProperties && properties.TryGetProperty(entry.Key.Text, out JsonElement property))
                {
                    if (Explain(entry.Value, property, root, fieldPath) is { } nested)
                    {
                        return nested;
                    }
                }
                else if (rule.TryGetProperty("additionalProperties", out JsonElement additional) && additional.ValueKind == JsonValueKind.False)
                {
                    return new IcFileError(IcFileErrorCode.UnknownField, entry.Key.Mark, fieldPath);
                }
            }
        }

        if (node is YamlSequence sequence && rule.TryGetProperty("items", out JsonElement item))
        {
            for (int index = 0; index < sequence.Items.Length; index++)
            {
                if (Explain(sequence.Items[index], item, root, FormattableString.Invariant($"{path}[{index}]")) is { } nested)
                {
                    return nested;
                }
            }
        }

        if (rule.TryGetProperty("allOf", out JsonElement conjunction))
        {
            foreach (JsonElement branch in conjunction.EnumerateArray())
            {
                if (Explain(node, branch, root, path) is { } nested)
                {
                    return nested;
                }
            }
        }

        return rule.TryGetProperty("if", out JsonElement condition) && Valid(node, condition, root) &&
            rule.TryGetProperty("then", out JsonElement consequent)
            ? Explain(node, consequent, root, path) ?? new IcFileError(IcFileErrorCode.InvalidField, node.Mark, path)
            : new IcFileError(IcFileErrorCode.InvalidField, node.Mark, path);
    }

    private static int BranchScore(YamlNode node, JsonElement branch)
    {
        if (node is not YamlMapping mapping || !branch.TryGetProperty("properties", out JsonElement properties))
        {
            return 0;
        }

        int score = 0;
        foreach (JsonProperty property in properties.EnumerateObject())
        {
            if (IcDocument.Optional(mapping, property.Name) is { } value)
            {
                score += property.Value.TryGetProperty("const", out JsonElement constant) ? Equal(value, constant) ? 100 : -100 : 1;
            }
        }

        return score;
    }

    private static bool Valid(YamlNode node, JsonElement rule, JsonElement root)
    {
        if (rule.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            return rule.GetBoolean();
        }

        if (rule.TryGetProperty("$ref", out JsonElement reference))
        {
            string[] parts = reference.GetString()!.Split('/');
            return Valid(node, root.GetProperty("$defs").GetProperty(parts[^1]), root);
        }

        if ((rule.TryGetProperty("oneOf", out JsonElement alternatives) &&
                alternatives.EnumerateArray().Count(branch => Valid(node, branch, root)) != 1) ||
            (rule.TryGetProperty("allOf", out JsonElement conjunction) &&
                !conjunction.EnumerateArray().All(branch => Valid(node, branch, root))) ||
            (rule.TryGetProperty("not", out JsonElement excluded) && Valid(node, excluded, root)) ||
            (rule.TryGetProperty("if", out JsonElement condition) && Valid(node, condition, root) &&
                rule.TryGetProperty("then", out JsonElement consequent) && !Valid(node, consequent, root)))
        {
            return false;
        }

        if ((rule.TryGetProperty("const", out JsonElement constant) && !Equal(node, constant)) ||
            (rule.TryGetProperty("enum", out JsonElement choices) && !choices.EnumerateArray().Any(value => Equal(node, value))))
        {
            return false;
        }

        if (rule.TryGetProperty("type", out JsonElement type))
        {
            bool matches = type.ValueKind == JsonValueKind.Array
                ? type.EnumerateArray().Any(value => IsType(node, value.GetString()!))
                : IsType(node, type.GetString()!);
            if (!matches)
            {
                return false;
            }
        }

        return node switch
        {
            YamlMapping mapping => ValidMapping(mapping, rule, root),
            YamlSequence sequence => ValidSequence(sequence, rule, root),
            YamlScalar scalar => ValidScalar(scalar, rule),
            _ => false,
        };
    }

    private static bool ValidMapping(YamlMapping node, JsonElement rule, JsonElement root)
    {
        if (rule.TryGetProperty("dependentRequired", out JsonElement dependencies) &&
            dependencies.EnumerateObject().Any(dependency => IcDocument.Optional(node, dependency.Name) is not null &&
                dependency.Value.EnumerateArray().Any(key => IcDocument.Optional(node, key.GetString()!) is null)))
        {
            return false;
        }
        if (rule.TryGetProperty("required", out JsonElement required) &&
            required.EnumerateArray().Any(key => IcDocument.Optional(node, key.GetString()!) is null))
        {
            return false;
        }

        if (rule.TryGetProperty("minProperties", out JsonElement minimum) && node.Entries.Length < minimum.GetInt32())
        {
            return false;
        }

        bool hasProperties = rule.TryGetProperty("properties", out JsonElement properties);
        foreach (YamlEntry entry in node.Entries)
        {
            if (hasProperties && properties.TryGetProperty(entry.Key.Text, out JsonElement property))
            {
                if (!Valid(entry.Value, property, root))
                {
                    return false;
                }
            }
            else if (rule.TryGetProperty("additionalProperties", out JsonElement additional) &&
                !Valid(entry.Value, additional, root))
            {
                return false;
            }
        }

        return true;
    }

    private static bool ValidSequence(YamlSequence node, JsonElement rule, JsonElement root)
    {
        if ((rule.TryGetProperty("minItems", out JsonElement minimum) && node.Items.Length < minimum.GetInt32()) ||
            (rule.TryGetProperty("maxItems", out JsonElement maximum) && node.Items.Length > maximum.GetInt32()) ||
            (rule.TryGetProperty("items", out JsonElement item) && node.Items.Any(value => !Valid(value, item, root))) ||
            (rule.TryGetProperty("contains", out JsonElement contains) && !node.Items.Any(value => Valid(value, contains, root))))
        {
            return false;
        }

        if (rule.TryGetProperty("uniqueItems", out JsonElement unique) && unique.GetBoolean())
        {
            for (int index = 0; index < node.Items.Length; index++)
            {
                if (node.Items.Take(index).Any(previous => Same(previous, node.Items[index])))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool ValidScalar(YamlScalar node, JsonElement rule)
    {
        return node.Kind == YamlScalarKind.String
            ? (!rule.TryGetProperty("minLength", out JsonElement length) || node.Text.Length >= length.GetInt32()) &&
                (!rule.TryGetProperty("maxLength", out JsonElement maximumLength) || node.Text.Length <= maximumLength.GetInt32()) &&
                (!rule.TryGetProperty("pattern", out JsonElement pattern) ||
                    Regex.IsMatch(node.Text, pattern.GetString()!, RegexOptions.CultureInvariant | RegexOptions.NonBacktracking))
            : node.Kind != YamlScalarKind.Integer ||
                (long.TryParse(node.Text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long value) &&
                    (!rule.TryGetProperty("minimum", out JsonElement minimum) || value >= minimum.GetInt64()) &&
                    (!rule.TryGetProperty("maximum", out JsonElement maximum) || value <= maximum.GetInt64()));
    }

    private static bool IsType(YamlNode node, string type)
    {
        return type switch
        {
            "object" => node is YamlMapping,
            "array" => node is YamlSequence,
            "string" => node is YamlScalar { Kind: YamlScalarKind.String },
            "integer" => node is YamlScalar { Kind: YamlScalarKind.Integer },
            "boolean" => node is YamlScalar { Kind: YamlScalarKind.Boolean },
            "null" => node is YamlScalar { Kind: YamlScalarKind.Null },
            _ => false,
        };
    }

    private static bool Equal(YamlNode node, JsonElement value)
    {
        return node is YamlScalar scalar && (value.ValueKind switch
        {
            JsonValueKind.String => scalar.Kind == YamlScalarKind.String && StringComparer.Ordinal.Equals(scalar.Text, value.GetString()),
            JsonValueKind.Number => scalar.Kind == YamlScalarKind.Integer && scalar.Text == value.GetRawText(),
            JsonValueKind.True or JsonValueKind.False => scalar.Kind == YamlScalarKind.Boolean && bool.Parse(scalar.Text) == value.GetBoolean(),
            JsonValueKind.Null => scalar.Kind == YamlScalarKind.Null,
            JsonValueKind.Undefined or JsonValueKind.Array or JsonValueKind.Object => false,
            _ => false,
        });
    }

    private static bool Same(YamlNode left, YamlNode right)
    {
        return (left, right) switch
        {
            (YamlScalar a, YamlScalar b) => a.Kind == b.Kind && StringComparer.Ordinal.Equals(a.Text, b.Text),
            (YamlSequence a, YamlSequence b) => a.Items.Length == b.Items.Length && a.Items.Zip(b.Items).All(pair => Same(pair.First, pair.Second)),
            (YamlMapping a, YamlMapping b) => a.Entries.Length == b.Entries.Length && a.Entries.All(entry =>
                IcDocument.Optional(b, entry.Key.Text) is { } other && Same(entry.Value, other)),
            _ => false,
        };
    }
}
