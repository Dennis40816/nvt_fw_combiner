using NvtFwCombiner.Application.Capabilities;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Sharing immutable IC work preserves the complete published catalog.</summary>
public sealed class IcPublicationReloadTests
{
    /// <summary>Cached reloads and independent sources produce identical complete catalog text.</summary>
    [Fact]
    public async Task SharedAndFreshCatalogsPublishIdenticalCompleteProducts()
    {
        CanonicalCapabilityCatalog shared = new(CompositionHostServices.CreateCanonicalCapabilityCatalogSource());
        CapabilityCatalogReloadResult initial = shared.Reload(TestContext.Current.CancellationToken);
        Assert.True(initial.Succeeded);
        string expected = CanonicalCatalogSnapshotDigest.Create(initial.Snapshot!).Text;
        CapabilityCatalogReloadResult reloaded = shared.Reload(TestContext.Current.CancellationToken);
        Assert.True(reloaded.Succeeded);
        Assert.NotEqual(initial.Snapshot!.ResolutionToken, reloaded.Snapshot!.ResolutionToken);
        Assert.Equal(expected, CanonicalCatalogSnapshotDigest.Create(reloaded.Snapshot).Text);

        CanonicalCapabilityCatalog independent = new(CompositionHostServices.CreateCanonicalCapabilityCatalogSource());
        CapabilityCatalogReloadResult[] results = await Task.WhenAll(
            Task.Run(() => shared.Reload(TestContext.Current.CancellationToken), TestContext.Current.CancellationToken),
            Task.Run(() => independent.Reload(TestContext.Current.CancellationToken), TestContext.Current.CancellationToken));

        Assert.All(results, result =>
        {
            Assert.True(result.Succeeded);
            Assert.Equal(expected, CanonicalCatalogSnapshotDigest.Create(result.Snapshot!).Text);
        });
    }
}
