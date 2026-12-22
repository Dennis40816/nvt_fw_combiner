// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Checks strict metadata admission without introducing another decoder.</summary>
public sealed class IcMetadataProjectorTests
{
    /// <summary>A missing hex digit and a mask of the wrong width have distinct metadata diagnostics.</summary>
    [Theory]
    [InlineData("4E5", "FFF0", "metadata-hex")]
    [InlineData("4E50", "F0", "metadata-invariant")]
    public void MetadataAssertionDistinguishesHexFromMaskWidth(string expectedBytes, string mask, string subject)
    {
        IcLocatedField field = IcMetadataTestFactory.Field(IcMetadataTestFactory.Declaration + "\n" + $"""
            asserts:
              -
                at:
                  space: "meta"
                  start: "0x0"
                  end: "0x2"
                equals: "{expectedBytes}"
                mask: "{mask}"
            """);

        IcFileError error = IcFileAssertions.Failure(
            IcMetadataProjector.ProjectField(IcMetadataTestFactory.Layout(field), field), IcFileErrorCode.InvalidField);

        Assert.Equal(subject, error.Subject);
    }

    /// <summary>A field starting at the exclusive end has no remaining bytes in the named region.</summary>
    [Fact]
    public void RelativeFieldAtRegionEndNamesTheParent()
    {
        IcLocatedField field = IcMetadataTestFactory.Field(IcMetadataTestFactory.Declaration.Replace(
            "region: \"image\"\n  offset: \"0x0\"", "region: \"image\"\n  offset: \"0x100\"", StringComparison.Ordinal));

        IcFileError error = IcFileAssertions.Failure(
            IcMetadataProjector.ProjectField(IcMetadataTestFactory.Layout(field), field), IcFileErrorCode.RegionOutsideParent);

        Assert.Equal("image", error.Subject);
    }

    /// <summary>Projects a typed header as complete Domain values, including its physical address space.</summary>
    [Fact]
    public void HeaderProjectionEqualsDomainConstructionAsFullValues()
    {
        IcLocatedField field = IcMetadataTestFactory.Field(IcMetadataTestFactory.Declaration);
        IcMetadataProjection projected = IcFileAssertions.Success(IcMetadataProjector.ProjectField(IcMetadataTestFactory.Layout(field), field));
        FirmwareTpFlashHeaderDefinition header = new(
            [new FirmwareMetadataNamedSpan("complete", new ByteRange(0, 16))],
            [new FirmwareTpFlashHeaderFieldSemantics("value", "complete", TpFlashHeaderFieldSubject.Header, TpFlashHeaderFieldRole.Option)], [], []);
        FirmwareMetadataStructure expected = new("meta", "input", 16,
            new FirmwareRegionRelativeLocator("image", 0, "image"),
            [new FirmwareMetadataField("value", 0, 2, FirmwareMetadataEncoding.UnsignedInteger, FirmwareMetadataByteOrder.LittleEndian)],
            [], [], header);

        Assert.True(projected.IsComplete);
        Assert.Null(IcMetadataStructuralComparer.FirstDifference(expected, Assert.Single(projected.Structures)));
    }

    /// <summary>Unknown decoder spellings, including unsupported byte order, fail with a located typed reason.</summary>
    [Theory]
    [InlineData("unknown")]
    [InlineData("u16middle")]
    public void UnknownDecoderAndByteOrderFailClosed(string decoder)
    {
        IcLocatedField field = IcMetadataTestFactory.Field(IcMetadataTestFactory.Declaration.Replace("u16le", decoder, StringComparison.Ordinal));

        IcFileError error = IcFileAssertions.Failure(IcMetadataProjector.ProjectField(IcMetadataTestFactory.Layout(field), field), IcFileErrorCode.InvalidField);

        Assert.Equal("decoder", error.Subject);
        Assert.Equal("metadata-test.yaml", error.SourcePath);
        Assert.True(error.Mark.Line > 1);
    }

    /// <summary>Header semantics cannot silently lose their named span contract.</summary>
    [Fact]
    public void MissingSpanFailsClosed()
    {
        string text = IcMetadataTestFactory.Declaration[..IcMetadataTestFactory.Declaration.IndexOf("spans:", StringComparison.Ordinal)];
        IcLocatedField field = IcMetadataTestFactory.Field(text);

        IcFileError error = IcFileAssertions.Failure(IcMetadataProjector.ProjectField(IcMetadataTestFactory.Layout(field), field), IcFileErrorCode.MissingField);

        Assert.Equal("spans", error.Subject);
    }

    /// <summary>Overlapping physical field spans are rejected by the existing Domain header invariant.</summary>
    [Fact]
    public void OverlappingPhysicalSpansFailDomainValidation()
    {
        string text = IcMetadataTestFactory.Declaration.Replace("semantics:", """
              -
                id: "second"
                kind: "scalar"
                at:
                  space: "meta"
                  start: "0x1"
                  end: "0x3"
                decoder: "u16le"
            semantics:
              -
                id: "second"
                span: "complete"
                subject: "header"
                role: "option"
            """, StringComparison.Ordinal);
        IcLocatedField field = IcMetadataTestFactory.Field(text);

        _ = IcFileAssertions.Failure(IcMetadataProjector.ProjectField(IcMetadataTestFactory.Layout(field), field), IcFileErrorCode.InvalidField);
    }

    /// <summary>Duplicate located identities cannot enter an otherwise successful projection.</summary>
    [Fact]
    public void DuplicateIdIsAnExplicitLayoutBlocker()
    {
        IcLocatedField field = IcMetadataTestFactory.Field(IcMetadataTestFactory.Declaration);

        IcMetadataProjection projection = IcMetadataProjector.Project(IcMetadataTestFactory.Layout(field, field));

        Assert.False(projection.IsComplete);
        Assert.Equal(IcFileErrorCode.DuplicateId, Assert.Single(projection.Errors).Code);
    }

    /// <summary>An unread nested key fails even when all known values are valid.</summary>
    [Fact]
    public void UnreadKeyRetainsItsExactSourceMark()
    {
        IcLocatedField field = IcMetadataTestFactory.Field(IcMetadataTestFactory.Declaration.Replace(
            "decoder: \"u16le\"", "decoder: \"u16le\"\n    unread: true", StringComparison.Ordinal));

        IcFileError error = IcFileAssertions.Failure(IcMetadataProjector.ProjectField(IcMetadataTestFactory.Layout(field), field), IcFileErrorCode.UnknownField);

        Assert.Equal("unread", error.Subject);
        Assert.Equal("metadata-test.yaml", error.SourcePath);
        Assert.True(error.Mark.Line > 1);
    }

    /// <summary>A reference to a structure absent from the layout is never inferred from an artifact.</summary>
    [Fact]
    public void DanglingSelectedStructureReferenceBlocksLayout()
    {
        string text = IcMetadataTestFactory.Declaration.Replace("""
              space: "input"
              region: "image"
              offset: "0x0"
              length: "0x10"
            """, """
              kind: "selected"
              space: "input"
              from-fields: "fields.missing.count"
              within: "image"
              length: "0x10"
              cases:
                -
                  when:
                    fact: "fields.missing.count"
                    kind: "interval"
                    at-least: 1
                    at-most: 2
                  anchor:
                    space: "input"
                    start: "0x0"
                    end: "0x10"
                  result:
                    space: "input"
                    start: "0x0"
                    end: "0x10"
            """, StringComparison.Ordinal);
        IcLocatedField field = IcMetadataTestFactory.Field(text);

        IcMetadataProjection projection = IcMetadataProjector.Project(IcMetadataTestFactory.Layout(field));

        IcFileError error = Assert.Single(projection.Errors);
        Assert.Equal(IcFileErrorCode.DanglingReference, error.Code);
        Assert.Equal("missing", error.Subject);
        Assert.False(projection.IsComplete);
    }

    /// <summary>Unknown integrity remains a blocker and does not erase successfully projected metadata.</summary>
    [Fact]
    public void UnknownIntegrityIsNotNone()
    {
        IcLocatedField field = IcMetadataTestFactory.Field(IcMetadataTestFactory.Declaration);
        IcLayout layout = IcMetadataTestFactory.Layout(field) with
        {
            Integrity = [new IcIntegrity("crc", null, "unknown", "Not declared.", [], [])],
        };

        IcMetadataProjection projection = IcMetadataProjector.Project(layout);

        _ = Assert.Single(projection.Structures);
        Assert.False(projection.IsComplete);
        Assert.Equal("integrity.crc", Assert.Single(projection.Errors).Subject);
    }

    /// <summary>Required structure facts survive translation without turning into an inspector admission decision.</summary>
    [Fact]
    public void RequiredStructureRemainsAnExplicitPrerequisite()
    {
        IcLocatedField optional = IcMetadataTestFactory.Field(IcMetadataTestFactory.Declaration);
        YamlMapping declaration = IcMetadataTestFactory.Parse(IcMetadataTestFactory.Declaration.Replace(
            "required: false\nat:", "required: true\nat:", StringComparison.Ordinal));
        IcLocatedField required = optional with
        {
            Required = true,
            Resolved = optional.Resolved with { Required = true, Declaration = declaration },
        };

        IcMetadataProjection projection = IcMetadataProjector.Project(IcMetadataTestFactory.Layout(required));

        Assert.Equal("meta", Assert.Single(projection.RequiredStructureIds));
        Assert.True(projection.IsComplete);
    }

    /// <summary>Multiple located bindings of one admitted definition retain the same Domain definition object.</summary>
    [Fact]
    public void LocatedBindingsReuseOneCanonicalDefinition()
    {
        IcLocatedField first = IcMetadataTestFactory.Field(IcMetadataTestFactory.Declaration);
        IcLocatedField second = IcMetadataTestFactory.Field(IcMetadataTestFactory.Declaration.Replace("meta", "other", StringComparison.Ordinal)) with
        {
            DefinitionId = "meta",
        };

        IcMetadataProjection projection = IcMetadataProjector.Project(IcMetadataTestFactory.Layout(first, second));

        Assert.True(projection.IsComplete);
        Assert.Equal(2, projection.Structures.Length);
        Assert.Same(projection.Structures[0].Definition, projection.Structures[1].Definition);
    }

    /// <summary>One canonical definition cannot silently acquire a different length at another location.</summary>
    [Fact]
    public void SharedDefinitionRejectsInconsistentLocatedLengths()
    {
        IcLocatedField first = IcMetadataTestFactory.Field(IcMetadataTestFactory.Declaration);
        string text = IcMetadataTestFactory.Declaration.Replace("meta", "other", StringComparison.Ordinal)
            .Replace("length: \"0x10\"", "length: \"0x18\"", StringComparison.Ordinal);
        IcLocatedField second = IcMetadataTestFactory.Field(text) with { DefinitionId = "meta" };

        IcMetadataProjection projection = IcMetadataProjector.Project(IcMetadataTestFactory.Layout(first, second));

        Assert.False(projection.IsComplete);
        Assert.Equal("definition.length", Assert.Single(projection.Errors).Subject);
    }
}
