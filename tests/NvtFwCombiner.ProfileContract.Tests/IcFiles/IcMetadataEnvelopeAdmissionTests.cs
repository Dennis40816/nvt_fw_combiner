// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Checks the one strict metadata migration-envelope admission boundary.</summary>
public sealed class IcMetadataEnvelopeAdmissionTests
{
    private const string Family = """
        {"schemaVersion":"1.3","familyId":"synthetic","familyVersion":"1.0.0","members":[],
        "capabilities":[],"regionSets":[],"metadataSets":[],"imageMaps":[],"factAliases":[],"evidenceRefs":[]}
        """;

    /// <summary>Unknown DTO members cannot hide inside the serialized declaration.</summary>
    [Fact]
    public void UnknownFamilyMemberIsRejected()
    {
        _ = Assert.Single(IcMetadataEnvelopeAdmission.Read(Envelope(Family)));
        string changed = Family.Replace("\"members\":[]", "\"members\":[],\"unknown\":true", StringComparison.Ordinal);

        IcBindingException error = Assert.Throws<IcBindingException>(() => IcMetadataEnvelopeAdmission.Read(Envelope(changed)));

        Assert.Equal(IcFileErrorCode.InvalidDocument, error.Error.Code);
    }

    /// <summary>Duplicate JSON keys are rejected before deserialization can overwrite a fact.</summary>
    [Fact]
    public void DuplicateFamilyIdentityIsRejected()
    {
        string changed = Family.Replace("\"familyId\":\"synthetic\"", "\"familyId\":\"synthetic\",\"familyId\":\"other\"", StringComparison.Ordinal);

        IcBindingException error = Assert.Throws<IcBindingException>(() => IcMetadataEnvelopeAdmission.Read(Envelope(changed)));

        Assert.Equal(IcFileErrorCode.DuplicateKey, error.Error.Code);
        Assert.Equal("familyId", error.Error.Subject);
    }

    /// <summary>Missing constructor facts and explicit null do not become default declarations.</summary>
    [Theory]
    [InlineData("\"familyId\":\"synthetic\",", "")]
    [InlineData("\"familyId\":\"synthetic\"", "\"familyId\":null")]
    public void MissingOrNullFamilyIdentityIsRejected(string before, string after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        string changed = Family.Replace(before, after, StringComparison.Ordinal);

        IcBindingException error = Assert.Throws<IcBindingException>(() => IcMetadataEnvelopeAdmission.Read(Envelope(changed)));

        Assert.Equal(IcFileErrorCode.InvalidDocument, error.Error.Code);
    }

    /// <summary>Only a structure with an exact definition reference may omit the definition members.</summary>
    [Fact]
    public void OnlyADefinitionReferenceMayOmitTheDefinitionMembers()
    {
        const string located = "\"structureId\":\"s\",\"artifactBindingId\":\"a\",\"locator\":{\"kind\":\"absolute\",\"allowedResultRegionId\":\"r\"}";
        const string reference = ",\"definitionReference\":{\"familyId\":\"f\",\"familyVersion\":\"1\",\"familyContentHash\":\"h\",\"structureId\":\"d\"}";

        _ = Assert.Single(IcMetadataEnvelopeAdmission.Read(Envelope(WithStructure(located + reference))));
        IcBindingException error = Assert.Throws<IcBindingException>(
            () => IcMetadataEnvelopeAdmission.Read(Envelope(WithStructure(located))));

        Assert.Equal(IcFileErrorCode.MissingField, error.Error.Code);
        Assert.Equal("metadata-families.structure-definition", error.Error.Subject);
    }

    private static string WithStructure(string structure)
    {
        string changed = Family.Replace("\"metadataSets\":[]",
            $"\"metadataSets\":[{{\"metadataSetId\":\"m\",\"structures\":[{{{structure}}}],\"evidenceRefs\":[]}}]",
            StringComparison.Ordinal);
        Assert.NotEqual(Family, changed);
        return changed;
    }

    private static YamlMapping Envelope(string json)
    {
        return IcMetadataTestFactory.Parse($"""
            metadata-families:
              -
                source-path: "synthetic/family.json"
                source-content-hash: "{new string('a', 64)}"
                metadata-provider: true
                disclosure-provider: false
                configuration-provider: false
                document-json: {JsonSerializer.Serialize(json)}
            """);
    }
}
