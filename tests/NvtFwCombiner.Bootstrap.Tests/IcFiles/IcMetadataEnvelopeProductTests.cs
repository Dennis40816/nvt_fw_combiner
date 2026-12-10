// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Contracts.Firmware;
using NvtFwCombiner.Domain;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares complete products with only the actual IC receipt identities substituted.</summary>
public sealed class IcMetadataEnvelopeProductTests(IcBuiltInFirmwareMetadataFixture fixture)
    : IClassFixture<IcBuiltInFirmwareMetadataFixture>
{
    /// <summary>All exact providers resolve under the admitted IC identity, never a manufactured source hash.</summary>
    [Fact]
    public void EveryProviderDefinitionEqualsV2UnderTheActualReceiptIdentity()
    {
        (FirmwareMetadataStructureDefinitionReferenceDocument Reference,
            FirmwareMetadataStructureDefinition Definition)[] providers = IcBuiltInFirmwareMetadataFixture.ProviderDefinitions();

        Assert.Equal(30, providers.Length);
        Assert.All(providers, CompareProvider);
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
        FirmwareMetadataStructureDefinitionReferenceDocument reference =
            IcBuiltInFirmwareMetadataFixture.ProviderDefinitions()[0].Reference with { FamilyContentHash = TreeHash() };
        _ = fixture.Ic.ResolveMetadataDefinition(reference).Require();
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
                fixture.Ic.ResolveMetadataDefinition(changed)).Refusal;

        Assert.Equal("Metadata.ExactProviderDefinition", refusal.Fact);
        Assert.Equal("Metadata.ProviderDefinitionOwnership", Assert.Single(Assert.Single(refusal.MetadataItems).MissingFacts));
    }

    private void CompareProvider((FirmwareMetadataStructureDefinitionReferenceDocument Reference,
        FirmwareMetadataStructureDefinition Definition) provider)
    {
        FirmwareMetadataStructureDefinitionReferenceDocument reference = provider.Reference with
        {
            FamilyContentHash = TreeHash(),
        };
        FirmwareMetadataStructureDefinition expected = fixture.V2.ResolveMetadataDefinition(provider.Reference).Require();
        FirmwareMetadataStructureDefinition actual = fixture.Ic.ResolveMetadataDefinition(reference).Require();
        Assert.Null(IcContractStructuralComparer.FirstDifference(expected, actual, "ProviderDefinition"));
    }

    private static string TreeHash()
    {
        return Assert.IsType<BuiltInIcTreeCapture>(BuiltInIcTreeSource.Instance.Capture().Capture).Identity.TreeDigest;
    }

    private static string ReceiptHash()
    {
        return Assert.IsType<BuiltInIcTreeCapture>(BuiltInIcTreeSource.Instance.Capture().Capture).ReceiptSha256;
    }

    internal static FirmwareFamilyResolutionDefinition ReceiptFamily(FirmwareFamilyResolutionDefinition family)
    {
        family = family.FamilyId == "nt51950-nt51951-dp-perspective"
            ? IcMetadataProjectionComparisonTests.LoadFamily("nt51950-nt51951-standard-merge/families/nt51950-nt51951-dp-perspective.json")
            : family;
        string hash = family.AbFormatPolicy is null ? TreeHash() : FormatFamilyHash(IcRuleRouteComparisonFixture.LoadCatalog());
        return new FirmwareFamilyResolutionDefinition(family.FamilyId, family.FamilyVersion, hash,
            family.ImageMaps, family.MetadataSets, family.CapabilityBindings, family.FamilyRelationships,
            family.AbFormatPolicy, family.FullImageMetadataViews);
    }

    internal static object FamilySnapshot(FirmwareFamilyResolutionDefinition family)
    {
        return new { Family = family, family.CapabilityBindings, family.FamilyRelationships };
    }

    internal static string FormatFamilyHash(IcRuleCatalog catalog)
    {
        string document = Assert.Single(catalog.Ics.Values.SelectMany(static ic => ic.MetadataFamilies),
            static family => family.ConfigurationProvider).DocumentJson;
        return CanonicalSha256.Compute(Encoding.UTF8.GetBytes(document));
    }

    internal static MetadataPlanDefinition ReceiptPlan(MetadataPlanDefinition plan)
    {
        CanonicalFullImageMetadataContext original = plan.FullImageContext
            ?? throw new InvalidDataException("Expected a full-image context.");
        FirmwareFamilyResolutionDefinition family = ReceiptFamily(original.Family);
        FirmwareFullImageMetadataView view = (family.FullImageMetadataViews ?? [])
            .First(candidate => candidate.ViewId == original.View.ViewId);
        CanonicalFullImageMetadataContext context = new(family, view, original.MemberId, ReceiptHash());
        return new MetadataPlanDefinition(context, view.MetadataBindings.Select(binding =>
            new MetadataPlanEntry(context, binding, view.ImageMap.MetadataSetBindings.First(candidate =>
                candidate.EffectiveKey.MemberId == original.MemberId &&
                candidate.Value.Structures.Any(structure => ReferenceEquals(structure, binding.Structure))))));
    }
}
