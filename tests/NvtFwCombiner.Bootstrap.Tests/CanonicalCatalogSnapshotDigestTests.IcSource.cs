// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class CanonicalCatalogSnapshotDigestTests
{
    // IC publication pins reconcile ADR 0076, ADR 0089 and ADR 0090 source identities.
    // Parent reconstruction preserves every non-identity field and section length.
    private const string IcPinnedSha256 = "1e7993e146463e9c8c038bd38190409084f49326bc83f42272502049126b2175";
    private const int IcPinnedLength = 662_698;
    private static readonly (string Name, int Length, string Sha256)[] IcPinnedSections =
    [
        ("catalog", 341, "e8f9c08a5a255559029e291f21ab94bd70e0959672932252c2456c554087556a"),
        ("static-routes", 220_733, "be08e50c3f09c732476922f4aff9b4762bd930b4aa2a2d295d66eacd250c2480"),
        ("dynamic-routes", 303_591, "af3de82d42b7e662be9f6c5174e884f086d29b2ae027a536c5217a302294d95a"),
        ("full-image-plans", 106_364, "714580199cedb6f86d2e896bd270ab4bdf5ba43b8c5587546cbf8f01f4539467"),
        ("disclosure", 20_003, "d950b9463bd0fe11e96a8b2ca4a650448ff9aad0bdaa16beb1a5502c978d35be"),
        ("selector", 11_642, "5bdbc27ac9ba3b60337a34e6f204ac02ae7fbda9c82e5642ba8b6353168b0e14"),
        ("certification", 24, "eb0edc192f3394a161de752c7d53cef86dd32bf94e352929b9f715db1efd5353"),
    ];

    /// <summary>Prints every provisional IC pin and complete V2/IC publication for review.</summary>
    [Fact]
    public void IcProductionSourcePublishesTheProvisionalSnapshot()
    {
        CanonicalCapabilityCatalog v2 = new(CanonicalCapabilityCatalogMigrationTests.CreateV2CatalogSource());
        CanonicalCatalogSnapshotDigest baseline = CanonicalCatalogSnapshotDigest.Create(
            ReloadSucceeded(v2, TestContext.Current.CancellationToken));
        AssertPinned(baseline, "isolated V2 baseline before IC comparison");
        CanonicalCapabilityCatalog catalog = new(CompositionHostServices.CreateCanonicalCapabilityCatalogSource());
        CanonicalCatalogSnapshotDigest digest = CanonicalCatalogSnapshotDigest.Create(
            ReloadSucceeded(catalog, TestContext.Current.CancellationToken));
        TestContext.Current.TestOutputHelper?.WriteLine("BEGIN V2 PUBLICATION\n" + baseline.Text + "END V2 PUBLICATION");
        TestContext.Current.TestOutputHelper?.WriteLine("BEGIN IC PUBLICATION\n" + digest.Text + "END IC PUBLICATION");
        AssertIcPinned(digest, "production source");
    }

    /// <summary>IC reloads publish distinct tokens with identical complete snapshot content.</summary>
    [Fact]
    public async Task IcSequentialAndConcurrentReloadsRepublishTheProvisionalSnapshot()
    {
        List<CanonicalCapabilityCatalogSnapshot> published = await LoadRepeatedSnapshotsAsync(
            () => CompositionHostServices.CreateCanonicalCapabilityCatalogSource(), TestContext.Current.CancellationToken);
        Assert.Equal(published.Count, published.Select(static snapshot => snapshot.ResolutionToken).Distinct().Count());
        Assert.All(published, snapshot => AssertIcPinned(CanonicalCatalogSnapshotDigest.Create(snapshot), "IC reload"));
    }

    /// <summary>Independent IC catalogs publish identical complete snapshots under concurrent loads.</summary>
    [Fact]
    public async Task IcIndependentCatalogsLoadedInParallelPublishTheProvisionalSnapshot()
    {
        CanonicalCapabilityCatalogSnapshot[] snapshots = await LoadIndependentSnapshotsAsync(
            () => CompositionHostServices.CreateCanonicalCapabilityCatalogSource(), TestContext.Current.CancellationToken);
        Assert.All(snapshots, snapshot => AssertIcPinned(CanonicalCatalogSnapshotDigest.Create(snapshot), "parallel IC catalog"));
    }

    /// <summary>A fresh IC product host loads the same complete production publication.</summary>
    [Fact]
    public async Task IcFreshHostGraphPublishesTheProvisionalSnapshot()
    {
        CompositionHostServices host = CompositionHostServices.Create(IsolatedLocalState.CreateDirectory());
        CanonicalCapabilityCatalogSnapshot snapshot = await LoadFreshHostSnapshotAsync(host);
        AssertIcPinned(CanonicalCatalogSnapshotDigest.Create(snapshot), "fresh IC host graph");
    }

    private static void AssertIcPinned(CanonicalCatalogSnapshotDigest digest, string context)
    {
        string pins = string.Join("\n", digest.Sections.Select(static section =>
            string.Create(CultureInfo.InvariantCulture, $"{section.Name}|{section.Length}|{section.Sha256}")));
        string message = string.Create(CultureInfo.InvariantCulture,
            $"PROVISIONAL IC PINS ({context})\n{digest.Sha256}|{digest.Text.Length}\n{pins}");
        Assert.True(string.Equals(digest.Sha256, IcPinnedSha256, StringComparison.Ordinal) &&
            digest.Text.Length == IcPinnedLength &&
            digest.Sections.Select(static section => (section.Name, section.Length, section.Sha256))
                .SequenceEqual(IcPinnedSections), message);
    }
}
