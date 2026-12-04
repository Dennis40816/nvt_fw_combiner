// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Profiles.IcFiles;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Checks version authoring admission through the existing source-tree loader.</summary>
public sealed class IcVersionInfoTests
{
    /// <summary>An unknown format never falls back to the existing decoder.</summary>
    [Fact]
    public void UnknownVersionFormatFailsWithTypedReferenceError()
    {
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("definitions/dpcmi.yaml",
            "format: \"initial-code-version\"", "format: \"missing-format\"");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.DanglingReference);

        Assert.Equal("missing-format", error.Subject);
        Assert.Equal("definitions/dpcmi.yaml", error.SourcePath);
    }

    /// <summary>Even an unused source must declare a supported format.</summary>
    [Fact]
    public void UnreferencedSourceWithUnknownFormatFailsClosed()
    {
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("ic/nt51917.yaml",
            "  dp:\n    initial-code:",
            "  dp:\n    unused:\n      format: \"missing-format\"\n      at:\n        single:\n          region: \"dp-code\"\n          offset: \"0x1C\"\n    initial-code:");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.DanglingReference);

        Assert.Equal("missing-format", error.Subject);
        Assert.Equal("ic/nt51917.yaml", error.SourcePath);
    }

    /// <summary>Unknown bank names fail before a region can be created.</summary>
    [Fact]
    public void UnknownBankReferenceFailsClosed()
    {
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("parts/nt51929.facts.yaml",
            "range-from: \"dp.initial-code.a\"", "range-from: \"dp.initial-code.c\"");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.InvalidField);

        Assert.Equal("version-info.reference.bank", error.Subject);
    }

    /// <summary>Bank keys in a source declaration are admitted by the IC schema.</summary>
    [Fact]
    public void UnknownDeclaredBankFailsSchemaAdmission()
    {
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("ic/nt51917.yaml",
            "single:", "unknown-bank:");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.InvalidField);

        // The validator reports a refused member of a keyed map at the map itself.
        Assert.Equal("$.version-info.dp", error.Subject);
        Assert.Equal("ic/nt51917.yaml", error.SourcePath);
    }

    /// <summary>A source reference resolves only within its declaring IC.</summary>
    [Fact]
    public void UndeclaredSourceFailsWithTypedReferenceError()
    {
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("parts/nt51929.facts.yaml",
            "range-from: \"dp.initial-code.a\"", "range-from: \"dp.other.a\"");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.DanglingReference);

        Assert.Equal("dp.other.a", error.Subject);
    }

    /// <summary>A known bank name must still have a position in this source.</summary>
    [Fact]
    public void MissingDeclaredBankFailsWithTypedReferenceError()
    {
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("parts/nt51929.facts.yaml",
            "range-from: \"dp.initial-code.a\"", "range-from: \"dp.initial-code.single\"");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.DanglingReference);

        Assert.Equal("version-info.bank.single", error.Subject);
    }

    /// <summary>Only the layout supported by DecodeDpRegion can expand into legacy metadata fields.</summary>
    [Theory]
    [InlineData("length: 3", "length: 4")]
    [InlineData("byte: 1", "byte: 0")]
    [InlineData("bits: \"7:4\"", "bits: \"6:4\"")]
    [InlineData("bits: \"3:0\"", "bits: \"3:1\"")]
    public void UnsupportedDecoderLayoutFailsClosed(string before, string after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);

        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("definitions/initial-code-version.yaml", before, after);

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.InvalidField);

        Assert.Equal("version-info.format.decoder", error.Subject);
        Assert.Equal("definitions/initial-code-version.yaml", error.SourcePath);
    }

    /// <summary>The declared input length constrains both bank ranges independently of physical regions.</summary>
    [Fact]
    public void VersionRangeOutsideDeclaredInputLengthFailsClosed()
    {
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("parts/nt51929.facts.yaml",
            "id: \"dp-ab-input\"\n        kind: \"dp-ab\"\n        required: false\n        sizes: [\"0x80000\"]",
            "id: \"dp-ab-input\"\n        kind: \"dp-ab\"\n        required: false\n        sizes: [\"0x4401B\"]");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.RegionOutsideParent);

        Assert.Equal("at.input-length", error.Subject);
    }

    /// <summary>A rewritten region must retain the exact neighbouring partition boundaries.</summary>
    [Fact]
    public void VersionPositionCannotMoveAcrossAdjacentBoundaries()
    {
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("ic/nt51929.yaml",
            "a: \"0x401A\"", "a: \"0x401B\"");

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.RegionPartitionDiscontinuity);

        Assert.Equal("range-from.adjacent", error.Subject);
    }

    /// <summary>There is exactly one named byte layout; the legacy definition refers to it.</summary>
    [Fact]
    public void NamedDpFieldLayoutHasOneAuthoringOwner()
    {
        IcFileSource[] definitions = [.. IcFileTreeLoaderTests.Snapshot().Where(static source =>
            source.Path.StartsWith("definitions/", StringComparison.Ordinal))];
        YamlNode[] documents = [.. definitions.Select(static source => Value(RestrictedYamlReader.Read(source.Text)))];

        YamlNode owner = Assert.Single(documents, static node => Optional(node, "length") is not null && Optional(node, "fields") is YamlMapping);
        YamlNode legacy = Assert.Single(documents, static node => Text(node, "definition") == "dpcmi");

        Assert.Equal("initial-code-version", Text(owner, "definition"));
        Assert.Equal(Text(owner, "definition"), Text(legacy, "format"));
        Assert.Null(Optional(legacy, "fields"));
    }

    /// <summary>Part declarations cannot reintroduce copies of the IC schema's shared vocabulary.</summary>
    [Fact]
    public void PartSchemaReusesIcVocabularyWithoutCopies()
    {
        IcFileSource source = Assert.Single(IcFileTreeLoaderTests.Snapshot(), static item => item.Path == "schema/part.schema.json");
        using JsonDocument schema = JsonDocument.Parse(source.Text);

        Assert.All(schema.RootElement.GetProperty("$defs").EnumerateObject(), static definition =>
        {
            JsonProperty reference = Assert.Single(definition.Value.EnumerateObject());
            Assert.Equal("$ref", reference.Name);
            Assert.Equal($"ic.schema.json#/$defs/{definition.Name}", reference.Value.GetString());
        });
    }

    /// <summary>Version coordinates may consolidate further but cannot return to repeated per-use addresses.</summary>
    [Fact]
    public void VersionCoordinateDeclarationCountCanOnlyDecrease()
    {
        YamlNode[] documents = [.. IcFileTreeLoaderTests.Snapshot().Where(static source =>
            source.Path.StartsWith("ic/", StringComparison.Ordinal) || source.Path.StartsWith("parts/", StringComparison.Ordinal))
            .Select(static source => Value(RestrictedYamlReader.Read(source.Text)))];
        int located = documents.SelectMany(Walk).OfType<YamlMapping>().Sum(AddressedVersionCount);
        int named = documents.Where(static document => Optional(document, "version-info") is not null)
            .SelectMany(static document => Walk(Required(document, "version-info"))).OfType<YamlScalar>()
            .Count(static scalar => scalar.Text.StartsWith("0x", StringComparison.Ordinal));

        Assert.InRange(located + named, 0, 26);
    }

    private static int AddressedVersionCount(YamlMapping node)
    {
        if (OptionalText(node, "id") is "a-cmi-dp-version" or "b-cmi-dp-version" && Optional(node, "start") is not null)
        {
            return 1;
        }
        if (OptionalText(node, "definition") == "dpcmi")
        {
            YamlNode at = Required(node, "at");
            return OptionalText(at, "kind") == "selected"
                ? Items(at, "cases").Count(static branch => Optional(Required(branch, "result"), "start") is not null)
                : 1;
        }
        return OptionalText(node, "definition") == "field-version-info-dp-tp"
            ? Items(Required(node, "at"), "locations").Length : 0;
    }
}
