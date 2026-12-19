// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Missing disclosure facts retain their absence instead of becoming defaults.</summary>
public sealed class IcDisclosureAdmissionTests
{
    /// <summary>Missing arrays and boolean remain distinct from explicit empty and false.</summary>
    [Fact]
    public void MissingFactsRemainNullable()
    {
        YamlMapping document = IcMetadataTestFactory.Parse("""
            ic: ["SYNTHETIC"]
            disclosure:
              -
                ic: "SYNTHETIC"
            """);

        IcDisclosureDeclaration actual = Assert.Single(IcDisclosureAdmission.Read(document));

        Assert.Null(actual.NumberProfileIds);
        Assert.Null(actual.DpPerspective);
        Assert.Null(actual.Summaries);
    }

    /// <summary>Explicit negative facts do not disappear during admission.</summary>
    [Fact]
    public void ExplicitNegativeFactsRemainDeclared()
    {
        YamlMapping document = IcMetadataTestFactory.Parse("""
            ic: ["SYNTHETIC"]
            disclosure:
              -
                ic: "SYNTHETIC"
                number-choice-profiles: []
                dp-perspective: false
                profile-summaries: []
            """);

        IcDisclosureDeclaration actual = Assert.Single(IcDisclosureAdmission.Read(document));

        Assert.True(actual.NumberProfileIds.HasValue);
        Assert.Empty(actual.NumberProfileIds.GetValueOrDefault());
        Assert.False(actual.DpPerspective);
        Assert.True(actual.Summaries.HasValue);
        Assert.Empty(actual.Summaries.GetValueOrDefault());
    }

    /// <summary>Foreign and duplicate disclosure identities are rejected.</summary>
    [Theory]
    [InlineData("""
        ic: ["SYNTHETIC"]
        disclosure:
          -
            ic: "OTHER"
        """)]
    [InlineData("""
        ic: ["SYNTHETIC"]
        disclosure:
          -
            ic: "SYNTHETIC"
          -
            ic: "SYNTHETIC"
        """)]
    public void InvalidDisclosureIdentityIsRejected(string yaml)
    {
        YamlMapping document = IcMetadataTestFactory.Parse(yaml);

        IcBindingException error = Assert.Throws<IcBindingException>(() => IcDisclosureAdmission.Read(document));

        Assert.Equal("Disclosure.IcIdentity", error.Error.Subject);
    }
}
