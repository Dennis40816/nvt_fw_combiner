// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Infrastructure.Composition;
using NvtFwCombiner.Infrastructure.IcFiles;

namespace NvtFwCombiner.Infrastructure.Tests.IcFiles;

/// <summary>Disclosure declarations fail closed through the real captured IC source.</summary>
public sealed class IcDisclosureRefusalTests
{
    /// <summary>Missing or unknown number-choice profiles cannot silently select the default policy.</summary>
    [Theory]
    [InlineData("    number-choice-profiles: [\"nfc.nt51923.ctrlram-postbuild-v1\"]\n", "")]
    [InlineData("    number-choice-profiles: [\"nfc.nt51923.ctrlram-postbuild-v1\"]", "    number-choice-profiles: [\"missing\"]")]
    public void MissingOrWrongNumberDeclarationIsRefused(string before, string after)
    {
        IcBuiltInFirmwareSource source = Changed(before, after);

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<
            BuiltInFirmwareSourceResult<IReadOnlyDictionary<string, IReadOnlyList<CapabilityNumberChoice>>>.Refused>(
                source.ReadDisclosureNumberChoices()).Refusal;

        Assert.Equal(BuiltInFirmwareSourceRefusalKind.MissingFact, refusal.Kind);
        Assert.Equal("Disclosure.NumberChoiceDeclarations[NT51923]", refusal.Fact);
    }

    /// <summary>Missing perspective is distinct from the explicitly declared false value.</summary>
    [Fact]
    public void MissingDpPerspectiveIsRefused()
    {
        IcBuiltInFirmwareSource source = Changed("    dp-perspective: false\n", "");

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<
            BuiltInFirmwareSourceResult<ImmutableArray<string>>.Refused>(
                source.ReadDisclosureDpPerspectiveIcs()).Refusal;

        Assert.Equal("Disclosure.DpPerspectiveDeclaration[NT51923]", refusal.Fact);
    }

    /// <summary>Each wrong representative identity is rejected before any summary can be published.</summary>
    [Theory]
    [InlineData("        profile-id: \"nt51923-standard-merge-gen-flash\"", "        profile-id: \"missing\"")]
    [InlineData("route-7-nt51923-14-standard-merge-13-selector-free-27-nt51923-standard-merge-256k", "missing")]
    [InlineData("        selection-id: \"nt51923-standard-merge-gen-flash@nt51923-standard-merge-256k\"", "        selection-id: \"missing\"")]
    public void WrongSummaryReferenceIsRefused(string before, string after)
    {
        IcBuiltInFirmwareSource source = Changed(before, after);

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalCapabilityDisclosure>.Refused>(
            source.CreateCapabilityDisclosure([], [])).Refusal;

        Assert.Equal("Disclosure.CompleteInventory", refusal.Fact);
        BuiltInFirmwareMetadataItemRefusal item = Assert.Single(refusal.MetadataItems, static item => item.Item == "NT51923");
        Assert.Equal(["Disclosure.ProfileSummaryDeclarations"], item.MissingFacts);
    }

    private static IcBuiltInFirmwareSource Changed(string before, string after)
    {
        IcTreeResourceFixture fixture = new();
        const string path = "ic/nt51923.yaml";
        string original = Encoding.UTF8.GetString(fixture.Resources[BuiltInIcTreeSource.ResourcePrefix + path]);
        string changed = original.Replace(before, after, StringComparison.Ordinal);
        Assert.NotEqual(original, changed);
        fixture.ReplaceAndResealTree(path, changed);
        return new IcBuiltInFirmwareSource(fixture.Source());
    }
}
