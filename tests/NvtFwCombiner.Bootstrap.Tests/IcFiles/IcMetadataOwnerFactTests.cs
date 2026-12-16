// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks newly declared facts against the independently loaded current product owners.</summary>
public sealed partial class IcMetadataOwnerFactTests(IcMetadataComparisonFixture fixture) : IClassFixture<IcMetadataComparisonFixture>
{

    /// <summary>Thirteen inspection views and two geometry discriminators retain their separate roles.</summary>
    [Fact]
    public void DeliberatelyEmptyMetadataViewsRemainDeclared()
    {
        IcReadView[] views = [.. fixture.Catalog.Ics.Values.SelectMany(static ic => ic.ReadViews.Values)];

        Assert.Equal(15, views.Length);
        Assert.Equal(4, views.Count(static view => view.MetadataBindings.IsEmpty));
        Assert.All(fixture.Catalog.Ics["ic/nt51928.yaml"].ReadViews.Values, static view => Assert.Empty(view.MetadataBindings));
        Assert.Equal(["nt51925-standard-merge-256k", "nt51925-standard-merge-fw2-256k"],
            fixture.Catalog.Ics["ic/nt51925.yaml"].ReadViews.Keys.Order(StringComparer.Ordinal));
    }

}
