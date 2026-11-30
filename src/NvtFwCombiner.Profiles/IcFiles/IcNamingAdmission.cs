// Copyright (c) 2026. All rights reserved.

using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

// Declaration admission only. Domain remains the sole renderer selector and
// validator; metadata references use the already resolved layout field index.
internal static class IcNamingAdmission
{
    internal static IcNaming Bind(YamlNode node)
    {
        IcNaming naming = new(Text(node, "id"), Text(node, "template"), Boolean(Required(node, "locked")),
            [.. Items(node, "tokens").Select(BindToken)])
        {
            RuleId = Optional(node, "rule-id") is YamlScalar { Kind: YamlScalarKind.Null }
                ? null : OptionalText(node, "rule-id"),
            ArtifactType = OptionalText(node, "artifact-type"),
            InvalidCharacters = OptionalText(node, "invalid-characters"),
            Mark = node.Mark,
        };
        if (!naming.Tokens.IsEmpty)
        {
            _ = Required(node, "rule-id");
        }
        Validate(naming);
        return naming;
    }

    private static IcNamingToken BindToken(YamlNode node)
    {
        return new IcNamingToken(Text(node, "id"), OptionalText(node, "fact"),
            OptionalText(node, "from-fields"), OptionalText(node, "formatter"),
            Required(node, "missing") is YamlMapping missing ? Text(missing, "text") : null,
            [.. Items(node, "cases").Select(item => new IcNamingCase(IcRuleBinder.When(Required(item, "when")), Text(item, "text")))])
        {
            SourceKind = OptionalText(node, "source-kind"),
            MetadataBindings = Strings(node, "metadata-bindings"),
            MetadataSpace = OptionalText(node, "metadata-space"),
            Mark = node.Mark,
        };
    }

    internal static void Validate(IcNaming naming)
    {
        HashSet<string> declared = new(StringComparer.Ordinal);
        foreach (IcNamingToken token in naming.Tokens)
        {
            if (!declared.Add(token.Id))
            {
                Refuse(token.Mark, IcFileErrorCode.DuplicateId, token.Id);
            }
            if (token.Id is not ("date" or "ic" or "dp-version" or "tp-version" or "dp-a" or "dp-b" or "tp-a" or "tp-b"))
            {
                Refuse(token.Mark, IcFileErrorCode.InvalidField, "naming.tokens.id");
            }
            _ = Source(token);
            if (!token.Cases.IsEmpty)
            {
                Refuse(token.Mark, IcFileErrorCode.UnsupportedPlan, "naming.tokens.cases");
            }
            if (token.MissingText is not null &&
                ((token.Id is "date" or "ic") || string.IsNullOrWhiteSpace(token.MissingText)))
            {
                Refuse(token.Mark, IcFileErrorCode.InvalidField, "naming.tokens.missing");
            }
            if (token.Formatter is not (null or "compiled-ic" or "lowercase" or "yyyyMMdd" or
                "dpcmi-version" or "firmware-config-tp-version"))
            {
                Refuse(token.Mark, IcFileErrorCode.InvalidField, "naming.tokens.formatter");
            }
        }

        HashSet<string> used = TemplateTokens(naming);
        foreach (string token in used)
        {
            if (!declared.Contains(token))
            {
                Refuse(naming.Mark, IcFileErrorCode.MissingFact, "naming.tokens.undeclared:" + token);
            }
        }
        foreach (IcNamingToken token in naming.Tokens)
        {
            if (!used.Contains(token.Id))
            {
                Refuse(token.Mark, IcFileErrorCode.InvalidField, "naming.tokens.unused:" + token.Id);
            }
        }
        if (!naming.Tokens.IsEmpty && (naming.ArtifactType is null || naming.InvalidCharacters is null))
        {
            Refuse(naming.Mark, IcFileErrorCode.MissingFact, "naming.contract");
        }
    }

    internal static string Source(IcNamingToken token)
    {
        if (token.Fact is not (null or "unspecified" or "compiled-ic" or "run-date-local" or "run-date-utc") ||
            (token.SourceKind is not null && (token.SourceKind != "unspecified" || token.FromFields is not null)))
        {
            Refuse(token.Mark, IcFileErrorCode.InvalidField, "naming.tokens.fact");
        }
        string? source = token.SourceKind ?? token.Fact ?? token.Formatter;
        if (source is not ("unspecified" or "compiled-ic" or "run-date-local" or "run-date-utc" or
            "dpcmi-version" or "firmware-config-tp-version"))
        {
            Refuse(token.Mark, IcFileErrorCode.InvalidField, "naming.tokens.source");
        }
        bool metadata = source is "dpcmi-version" or "firmware-config-tp-version";
        if (metadata && token.MetadataBindings.IsEmpty)
        {
            Refuse(token.Mark, IcFileErrorCode.MissingFact, "naming.tokens.metadata-bindings");
        }
        if (metadata && string.IsNullOrWhiteSpace(token.MetadataSpace))
        {
            Refuse(token.Mark, IcFileErrorCode.MissingFact, "naming.tokens.metadata-space");
        }
        if (!metadata && (!token.MetadataBindings.IsEmpty || token.MetadataSpace is not null))
        {
            Refuse(token.Mark, IcFileErrorCode.InvalidField, "naming.tokens.metadata");
        }
        return source!;
    }

    internal static void CheckMetadata(IcNaming naming, IcLayout layout)
    {
        foreach (IcNamingToken token in naming.Tokens.Where(static token => !token.MetadataBindings.IsEmpty))
        {
            _ = ResolveBinding(token, layout);
        }
    }

    internal static string? ResolveBinding(IcNamingToken token, IcLayout layout)
    {
        if (token.MetadataBindings.IsEmpty)
        {
            return null;
        }
        // Reuse IcMetadataBinding's resolved declarations, including nested
        // structures. No decoder or independently reconstructed metadata index.
        YamlNode[] matches = [.. layout.Fields.SelectMany(static field => Walk(field.Resolved.Declaration))
            .OfType<YamlMapping>().SelectMany(static node => Items(node, "bindings"))
            .Where(node => token.MetadataBindings.Contains(Text(node, "id"), StringComparer.Ordinal))];
        if (matches.Length != 1)
        {
            Refuse(token.Mark, IcFileErrorCode.DanglingReference, "naming.tokens.metadata-bindings");
        }
        YamlNode binding = matches[0];
        if (Text(binding, "input") != token.MetadataSpace ||
            !Strings(binding, "uses").Contains("output-naming", StringComparer.Ordinal))
        {
            Refuse(token.Mark, IcFileErrorCode.InvalidField, "naming.tokens.metadata-space");
        }
        return Text(binding, "id");
    }

    private static HashSet<string> TemplateTokens(IcNaming naming)
    {
        HashSet<string> used = new(StringComparer.Ordinal);
        for (int index = 0; index < naming.Template.Length; index++)
        {
            char character = naming.Template[index];
            if (character == '}')
            {
                Refuse(naming.Mark, IcFileErrorCode.InvalidField, "naming.template");
            }
            if (character != '{')
            {
                continue;
            }
            int close = naming.Template.IndexOf('}', index + 1);
            if (close <= index + 1)
            {
                Refuse(naming.Mark, IcFileErrorCode.InvalidField, "naming.template");
            }
            _ = used.Add(naming.Template[(index + 1)..close]);
            index = close;
        }
        return used;
    }

    private static void Refuse(SourceMark mark, IcFileErrorCode code, string subject)
    {
        throw new IcBindingException(new IcFileError(code, mark, subject));
    }
}
