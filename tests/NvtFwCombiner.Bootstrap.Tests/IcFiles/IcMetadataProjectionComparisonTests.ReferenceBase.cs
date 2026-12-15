// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares bank-local requirements and outer declarations consumed by bank admission.</summary>
public sealed partial class IcMetadataProjectionComparisonTests
{

    /// <summary>A bank route that lost its A and B rows cannot pass the A layout off as its remaining row.</summary>
    [Fact]
    public void ReferenceBaseSelectionRefusesARemainingRowOfAnotherLayout()
    {
        (string file, string layoutId, _, _, _) = IcMetadataComparisonFixture.ReferenceBaseLayouts()
            .First(static row => row.Layout == "nt51950-ab-merge-512k-ab-replace-banks-a");
        (IcPublishedRoute route, IcCatalogSelectionDeclaration declaration, IcRuleSelection selection) =
            IcMetadataComparisonFixture.ReferenceBaseSelections(fixture.Catalog, file, layoutId)[0];
        IcCatalogSelectionDeclaration remaining = Assert.Single(route.Publication.Selections,
            candidate => candidate.BindingId == declaration.BindingId && candidate.Facts["setting.banks"].Text == "both");

        _ = Assert.ThrowsAny<Xunit.Sdk.XunitException>(
            () => IcMetadataComparisonFixture.PublishedDeclaration([remaining], selection));
    }

}
