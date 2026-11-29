// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Checks format-policy lowering and the built-in declaration's exact missing fact.</summary>
public sealed class IcMetadataFormatPolicyTests
{
    private const string Policy = """
        id: "scope"
        primaries: ["a", "b"]
        field: "format"
        complement: "complement"
        default-format:
          id: "common"
          label: "Common"
        formats:
          -
            id: "configured"
            label: "Configured"
            bytes: [151, 166]
        variants:
          -
            member: "IC"
            format: "common"
            map: "map"
        """;

    /// <summary>Explicit format, primary, scope and variant facts survive as Domain values.</summary>
    [Fact]
    public void ExplicitFormatPolicyLowersEveryDeclaredValue()
    {
        FirmwareAbFormatPolicy result = IcFileAssertions.Success(IcMetadataProjector.ProjectFormatPolicy(IcMetadataTestFactory.Parse(Policy)));

        Assert.Equal("scope", result.ScopeId);
        Assert.Equal("common", result.CommonFormatId);
        Assert.Equal("Common", result.CommonDisplayName);
        FirmwareAbFormatDefinition format = Assert.Single(result.Formats);
        Assert.Equal("configured", format.UniqueId);
        Assert.Equal("Configured", format.DisplayName);
        Assert.Equal<byte>([151, 166], format.DefaultRecognitionValues);
        Assert.Equal(("a", "b", "format", "complement"), (result.PrimaryBindings.TpAStructureId,
            result.PrimaryBindings.TpBStructureId, result.PrimaryBindings.FieldId, result.PrimaryBindings.RelationId));
        FirmwareAbFormatVariant variant = Assert.Single(result.Variants);
        Assert.Equal(("IC", "common", "map"), (variant.MemberId, variant.FormatId, variant.MapId));
    }

    /// <summary>The built-in IC policy has no variants and cannot equal the product policy.</summary>
    [Fact]
    public void BuiltInMissingVariantsIsPinnedAsABlocker()
    {
        IcFileSource source = Assert.Single(IcFileTreeLoaderTests.Snapshot(),
            static source => source.Path == "definitions/field-nt51950-partial-family-ab-event-buffer.yaml");
        YamlMapping declaration = (YamlMapping)IcDocument.WithSource(IcFileAssertions.Success(RestrictedYamlReader.Read(source.Text)), source.Path);
        YamlNode policy = Assert.Single(IcDocument.Items(declaration, "format-policy"));

        IcFileError error = IcFileAssertions.Failure(IcMetadataProjector.ProjectFormatPolicy(policy), IcFileErrorCode.MissingField);

        Assert.Equal("variants", error.Subject);
        Assert.Equal(source.Path, error.SourcePath);
    }

    /// <summary>A future policy extension cannot silently bypass the strict consumer.</summary>
    [Fact]
    public void UnreadPolicyKeyFailsClosed()
    {
        YamlMapping declaration = IcMetadataTestFactory.Parse(Policy + "\nunread: true\n");

        IcFileError error = IcFileAssertions.Failure(IcMetadataProjector.ProjectFormatPolicy(declaration), IcFileErrorCode.UnknownField);

        Assert.Equal("unread", error.Subject);
    }
}
