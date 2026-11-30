// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Infrastructure.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares every currently available disclosure part with the unchanged V2 owner.</summary>
public sealed class IcDisclosurePartsTests(IcBuiltInFirmwareMetadataFixture fixture)
    : IClassFixture<IcBuiltInFirmwareMetadataFixture>
{
    /// <summary>Number choices retain the complete policy result for all eleven ICs.</summary>
    [Fact]
    public void AllNumberChoicesEqualV2()
    {
        CanonicalCapabilityDisclosure expected = fixture.V2.CreateCapabilityDisclosure([], []).Require();
        IReadOnlyDictionary<string, IReadOnlyList<CapabilityNumberChoice>> actual =
            fixture.Ic.ReadDisclosureNumberChoices().Require();

        Assert.Equal(11, actual.Count);
        Assert.All(actual, pair => Assert.Equal(expected.GetNumberChoices(pair.Key), pair.Value));
    }

    /// <summary>Every positive and negative DP declaration equals the current V2 registration result.</summary>
    [Fact]
    public void AllDpPerspectiveDeclarationsEqualV2()
    {
        CanonicalCapabilityDisclosure expected = fixture.V2.CreateCapabilityDisclosure([], []).Require();
        string[] icIds = [.. expected.GetProfileSummaries("standard-merge").Select(static summary => summary.IcId)];

        string[] actual = [.. fixture.Ic.ReadDisclosureDpPerspectiveIcs().Require()];

        Assert.Equal(icIds.Where(expected.IsDpPerspectiveIc).Order(StringComparer.Ordinal), actual);
    }

    /// <summary>All family relationships use the same selection and conflict owner.</summary>
    [Fact]
    public void AllFamilySummariesEqualV2()
    {
        CanonicalCapabilityDisclosure expected = fixture.V2.CreateCapabilityDisclosure([], []).Require();

        IReadOnlyDictionary<string, CapabilityFamilySummary> actual = fixture.Ic.ReadDisclosureFamilies().Require();

        Assert.Equal(11, actual.Count);
        Assert.All(actual, pair => Assert.Equal(expected.GetFamilySummary(pair.Key), pair.Value));
    }
}
