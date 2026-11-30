// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Profiles.IcFiles;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcOverrides;

// Override admission extends the existing schema owner. It never admits an
// edited IC independently of the original IC/rule binders and link checks.
internal static class IcOverrideValidator
{
    internal static void Validate(YamlMapping document, string schemaText)
    {
        // No implicit version or skip-a-version migration. Future versions need
        // explicit vN -> vN+1 steps before they can reach current validation.
        if (Optional(document, "schema-version") is not YamlScalar { Kind: YamlScalarKind.Integer, Text: "1" })
        {
            throw new IcChangeException(new IcChangeIssue(IcChangeIssueCode.UnsupportedSchemaVersion,
                document.Mark, "schema-version"));
        }

        foreach (YamlNode entry in Items(document, "entries"))
        {
            if (Optional(entry, "reason") is null ||
                (Optional(entry, "reason") is YamlScalar { Kind: YamlScalarKind.String } reason && string.IsNullOrWhiteSpace(reason.Text)))
            {
                throw new IcChangeException(new IcChangeIssue(IcChangeIssueCode.MissingReason, entry.Mark, "reason"));
            }
        }

        using JsonDocument schema = JsonDocument.Parse(schemaText);
        IcSchemaValidator.Validate(document, schema.RootElement);
    }
}
