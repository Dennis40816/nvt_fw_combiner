// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using NvtFwCombiner.Domain;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exact format-family identity controls over admitted embedded documents.</summary>
public sealed partial class IcMetadataEnvelopeGraphTests
{
    /// <summary>The format family binds the embedded UTF-8 document, including insignificant JSON whitespace.</summary>
    [Theory]
    [InlineData(" ")]
    [InlineData("\n")]
    public void FormatFamilyIdentityUsesExactEmbeddedDocumentBytes(string suffix)
    {
        ArgumentNullException.ThrowIfNull(suffix);
        IcFacts owner = Assert.Single(fixture.Catalog.Ics.Values, static ic => ic.MetadataFamilies.Any(static family => family.ConfigurationProvider));
        IcMetadataFamilyEnvelope envelope = Assert.Single(owner.MetadataFamilies, static family => family.ConfigurationProvider);
        IcMetadataFamilyEnvelope changed = envelope with { DocumentJson = envelope.DocumentJson + suffix };
        IcFacts changedOwner = owner with
        {
            MetadataFamilies = [.. owner.MetadataFamilies.Select(candidate => candidate == envelope ? changed : candidate)],
        };
        IcRuleCatalog catalog = fixture.Catalog with { Ics = fixture.Catalog.Ics.SetItem(owner.SourcePath, changedOwner) };
        BuiltInIcTreeCapture capture = Assert.IsType<BuiltInIcTreeCapture>(BuiltInIcTreeSource.Instance.Capture().Capture);

        ImmutableArray<IcProjectedMetadataFamily> projected = Assert.IsType<IcFileResult<ImmutableArray<IcProjectedMetadataFamily>>.Success>(
            IcMetadataEnvelopeProjector.Project(catalog, capture.Identity.TreeDigest)).Value;

        FirmwareFamilyResolutionDefinition family = Assert.Single(projected, static item => item.Declaration.ConfigurationProvider).Family;
        using JsonDocument document = JsonDocument.Parse(envelope.DocumentJson);
        Assert.Equal(document.RootElement.GetProperty("familyId").GetString(), family.FamilyId);
        Assert.Equal(document.RootElement.GetProperty("familyVersion").GetString(), family.FamilyVersion);
        Assert.Equal(CanonicalSha256.Compute(Encoding.UTF8.GetBytes(changed.DocumentJson)), family.FamilyContentHash);
        Assert.NotEqual(CanonicalSha256.Compute(Encoding.UTF8.GetBytes(envelope.DocumentJson)), family.FamilyContentHash);
        Assert.NotEqual(capture.Identity.TreeDigest, family.FamilyContentHash);
        Assert.NotEqual(envelope.SourceContentHash, family.FamilyContentHash);
    }
}
