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

    /// <summary>The declared six product variants survive source-schema and typed-policy projection.</summary>
    [Fact]
    public void BuiltInPolicyRetainsAllSixDeclaredVariants()
    {
        IcFileSource source = Assert.Single(IcFileTreeLoaderTests.Snapshot(),
            static source => source.Path == "definitions/field-nt51950-partial-family-ab-event-buffer.yaml");
        YamlMapping declaration = (YamlMapping)IcDocument.WithSource(IcFileAssertions.Success(RestrictedYamlReader.Read(source.Text)), source.Path);
        YamlNode policy = Assert.Single(IcDocument.Items(declaration, "format-policy"));

        FirmwareAbFormatPolicy projected = IcFileAssertions.Success(IcMetadataProjector.ProjectFormatPolicy(policy));

        Assert.Equal(6, projected.Variants.Count);
    }

    /// <summary>Missing explicit variants remain a located typed failure.</summary>
    [Fact]
    public void MissingVariantsRemainATypedBlocker()
    {
        string text = Policy[..Policy.IndexOf("variants:", StringComparison.Ordinal)];

        IcFileError error = IcFileAssertions.Failure(IcMetadataProjector.ProjectFormatPolicy(IcMetadataTestFactory.Parse(text)), IcFileErrorCode.MissingField);

        Assert.Equal("variants", error.Subject);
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
