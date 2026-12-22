// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text;
using NvtFwCombiner.Contracts.Firmware;
using NvtFwCombiner.Domain;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares complete products with only the actual IC receipt identities substituted.</summary>
public sealed class IcMetadataEnvelopeProductTests
{

    internal static string FormatFamilyHash(IcRuleCatalog catalog)
    {
        string document = Assert.Single(catalog.Ics.Values.SelectMany(static ic => ic.MetadataFamilies),
            static family => family.ConfigurationProvider).DocumentJson;
        return CanonicalSha256.Compute(Encoding.UTF8.GetBytes(document));
    }

    /// <summary>Every exact provider identity component is independently required.</summary>
    [Theory]
    [InlineData("family")]
    [InlineData("version")]
    [InlineData("structure")]
    [InlineData("tree")]
    public void ChangedOwnedProviderReferenceIsRefused(string changedMember)
    {
        ArgumentNullException.ThrowIfNull(changedMember);
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance);
        IcProjectedMetadataFamily provider = source.ReadMetadataFamilies().Require().First(static item => item.Declaration.MetadataProvider);
        FirmwareMetadataStructureDefinition definition = provider.Family.MetadataSets.SelectMany(static set => set.Structures)
            .Select(static structure => structure.Definition).First();
        FirmwareMetadataStructureDefinitionReferenceDocument reference = new(provider.Family.FamilyId,
            provider.Family.FamilyVersion, provider.Family.FamilyContentHash, definition.DefinitionId);
        _ = source.ResolveMetadataDefinition(reference).Require();
        FirmwareMetadataStructureDefinitionReferenceDocument changed = changedMember switch
        {
            "family" => reference with { FamilyId = "missing" },
            "version" => reference with { FamilyVersion = "missing" },
            "structure" => reference with { StructureId = "missing" },
            "tree" => reference with { FamilyContentHash = new string('0', 64) },
            _ => throw new ArgumentOutOfRangeException(nameof(changedMember)),
        };

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<
            BuiltInFirmwareSourceResult<FirmwareMetadataStructureDefinition>.Refused>(
                source.ResolveMetadataDefinition(changed)).Refusal;

        Assert.Equal("Metadata.ExactProviderDefinition", refusal.Fact);
        Assert.Equal("Metadata.ProviderDefinitionOwnership", Assert.Single(Assert.Single(refusal.MetadataItems).MissingFacts));
    }
}
