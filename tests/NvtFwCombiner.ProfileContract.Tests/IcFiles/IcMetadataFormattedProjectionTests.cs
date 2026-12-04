// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Checks typed formatter targets without interpreting or decoding firmware bytes.</summary>
public sealed class IcMetadataFormattedProjectionTests
{
    private const string Declaration = """
        id: "version"
        kind: "projection"
        required: false
        decoder: "common-fw-version"
        target: "common-firmware-version"
        from-fields: ["meta.value", "minor.value", "additional.value"]
        """;

    /// <summary>The three target roles retain exact typed field references.</summary>
    [Fact]
    public void CommonVersionProjectionHasTypedMajorMinorAndAdditionalTargets()
    {
        IcLocatedField field = IcMetadataTestFactory.Field(Declaration);

        IcMetadataProjection projection = IcFileAssertions.Success(IcMetadataProjector.ProjectField(IcMetadataTestFactory.Layout(field), field));

        IcCommonFirmwareVersionProjection formatted = Assert.Single(projection.FormattedProjections);
        Assert.Equal("version", formatted.Id);
        Assert.Equal(new IcMetadataFieldTarget("meta", new FirmwareMetadataReferenceTarget(FirmwareMetadataReferenceTargetKind.Field, "value")), formatted.Major);
        Assert.Equal("minor", formatted.Minor.StructureId);
        Assert.Equal("additional", formatted.Additional.StructureId);
        Assert.Empty(projection.Structures);
    }

    /// <summary>Required formatting resolves its declared structures while optional formatting defers them.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CommonVersionProjectionRetainsRequiredStructureDependencies(bool required)
    {
        string declaration = required ? Declaration.Replace("required: false", "required: true", StringComparison.Ordinal) : Declaration;
        IcLocatedField field = IcMetadataTestFactory.Field(declaration);

        IcMetadataProjection projection = IcFileAssertions.Success(IcMetadataProjector.ProjectField(IcMetadataTestFactory.Layout(field), field));

        string[] expected = required ? ["meta", "minor", "additional"] : [];
        Assert.Equal(expected, projection.RequiredStructureIds);
    }

    /// <summary>Three required components in one envelope request that envelope only once.</summary>
    [Fact]
    public void CommonVersionProjectionDoesNotDuplicateItsRequiredEnvelope()
    {
        string declaration = Declaration.Replace("required: false", "required: true", StringComparison.Ordinal)
            .Replace("minor.value", "meta.minor", StringComparison.Ordinal)
            .Replace("additional.value", "meta.additional", StringComparison.Ordinal);
        IcLocatedField field = IcMetadataTestFactory.Field(declaration);

        IcMetadataProjection projection = IcFileAssertions.Success(IcMetadataProjector.ProjectField(IcMetadataTestFactory.Layout(field), field));

        Assert.Equal("meta", Assert.Single(projection.RequiredStructureIds));
    }

    /// <summary>Structure membership retains required formatting prerequisites without adding excluded structures.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StructureMembershipRetainsRequiredFormattingDependencies(bool required)
    {
        string structure = IcMetadataTestFactory.Declaration.Replace("u16le", "u8le", StringComparison.Ordinal)
            .Replace("end: \"0x2\"", "end: \"0x1\"", StringComparison.Ordinal);
        string declaration = required ? Declaration.Replace("required: false", "required: true", StringComparison.Ordinal) : Declaration;
        IcLayout layout = IcMetadataTestFactory.Layout(
            IcMetadataTestFactory.Field(structure),
            IcMetadataTestFactory.Field(structure.Replace("meta", "minor", StringComparison.Ordinal)),
            IcMetadataTestFactory.Field(structure.Replace("meta", "additional", StringComparison.Ordinal)),
            IcMetadataTestFactory.Field(declaration)) with
        {
            MetadataMembership = ["meta", "minor", "additional"],
        };

        IcMetadataProjection projection = IcMetadataProjector.Project(layout);

        Assert.True(projection.IsComplete);
        Assert.Equal<string>(["additional", "meta", "minor"], projection.Structures.Select(static item => item.StructureId));
        string[] expected = required ? ["meta", "minor", "additional"] : [];
        Assert.Equal(expected, projection.RequiredStructureIds);
        Assert.Equal(required ? 1 : 0, projection.FormattedProjections.Length);
    }

    /// <summary>Unsupported targets, incomplete component lists and unread keys cannot admit.</summary>
    [Theory]
    [InlineData("common-firmware-version", "unowned", IcFileErrorCode.InvalidField)]
    [InlineData("from-fields: [\"meta.value\", \"minor.value\", \"additional.value\"]", "from-fields: []", IcFileErrorCode.InvalidField)]
    [InlineData("target:", "unused: true\ntarget:", IcFileErrorCode.UnknownField)]
    public void InvalidFormatterContractFailsClosed(string before, string after, object expectedCode)
    {
        IcLocatedField field = IcMetadataTestFactory.Field(Declaration.Replace(before, after, StringComparison.Ordinal));

        _ = IcFileAssertions.Failure(IcMetadataProjector.ProjectField(IcMetadataTestFactory.Layout(field), field), (IcFileErrorCode)expectedCode);
    }

    /// <summary>Typed references are checked against actual projected structures and fields.</summary>
    [Fact]
    public void MissingFormatterDependencyRemainsATypedBlocker()
    {
        IcLocatedField field = IcMetadataTestFactory.Field(Declaration);

        IcMetadataProjection projection = IcMetadataProjector.Project(IcMetadataTestFactory.Layout(field));

        Assert.False(projection.IsComplete);
        Assert.All(projection.Errors, static error => Assert.Equal(IcFileErrorCode.DanglingReference, error.Code));
        Assert.Equal(3, projection.Errors.Length);
    }
}
