// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Retired AB routes remain declarations without selectable bindings.</summary>
public sealed class IcRetiredAbRouteTests
{
    /// <summary>No published selection exposes a retired format or profile binding.</summary>
    [Fact]
    public void CatalogContainsNoDesaySelection()
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        Assert.DoesNotContain(catalog.PublishedRoutes.SelectMany(static route => route.Publication.Selections),
            static selection => selection.BindingId.Contains("desay", StringComparison.Ordinal) ||
                selection.Facts.Values.Any(static value => value.Text == "desay"));
    }

    /// <summary>Direct requests cannot regain the withdrawn bindings through the compatibility selector.</summary>
    [Theory]
    [InlineData("NT51950", "nt51950-ab-merge@nt51950-ab-merge-512k@format=desay")]
    [InlineData("NT51950", "nt51950-ab-merge-cascade@nt51950-ab-merge-1024k@format=desay")]
    [InlineData("NT51951", "nt51951-ab-merge@nt51951-ab-merge-1024k@format=desay")]
    [InlineData("NT51950", "nt51950-ab-merge-desay@nt51950-ab-desay-single-1024k")]
    [InlineData("NT51950", "nt51950-ab-merge-desay@nt51950-ab-desay-cascade-1024k")]
    [InlineData("NT51951", "nt51951-ab-merge-desay@nt51951-ab-desay-1024k")]
    public void RetiredBindingReturnsTypedUnknownRoute(string ic, string binding)
    {
        IcRuleCatalog catalog = IcRuleBankTestSupport.Catalog();
        IcFileError error = IcFileAssertions.Failure(IcRuleSelector.Select(catalog, ic, binding,
            new Dictionary<string, IcFactValue>()), IcFileErrorCode.DanglingReference);
        Assert.Equal(binding, error.Subject);
    }
}
