// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

internal static class IcMetadataTestFactory
{
    internal const string Declaration = """
        id: "meta"
        kind: "structure"
        required: false
        at:
          space: "input"
          region: "image"
          offset: "0x0"
          length: "0x10"
        fields:
          -
            id: "value"
            kind: "scalar"
            required: false
            at:
              space: "meta"
              start: "0x0"
              end: "0x2"
            decoder: "u16le"
        semantics:
          -
            id: "value"
            span: "complete"
            subject: "header"
            role: "option"
        spans:
          -
            id: "complete"
            at:
              space: "meta"
              start: "0x0"
              end: "0x10"
        """;

    internal static YamlMapping Parse(string text)
    {
        return (YamlMapping)IcDocument.WithSource(IcFileAssertions.Success(RestrictedYamlReader.Read(text)), "metadata-test.yaml");
    }

    internal static IcLocatedField Field(string text)
    {
        YamlMapping declaration = Parse(text);
        string id = IcDocument.Text(declaration, "id");
        bool required = IcDocument.Optional(declaration, "required") is { } flag && IcDocument.Boolean(flag);
        return new IcLocatedField(id, id, required, new IcMetadataField(id,
            IcDocument.Text(declaration, "kind"), required, null, [], declaration));
    }

    internal static IcLayout Layout(params IcLocatedField[] fields)
    {
        SourceMark mark = new(1, 1, "metadata-test.yaml");
        return new IcLayout("layout", new IcExtent(0x100, null, null),
            new Dictionary<string, IcRegion>(StringComparer.Ordinal)
            {
                ["image"] = new IcRegion("image", "flash", new ByteRange(0, 0x100), "image", "system", null,
                    "explicit", null, "map", mark),
            }.ToImmutableDictionary(StringComparer.Ordinal),
            [], [],
            [], [.. fields], [], [], [], null, [], mark);
    }
}
