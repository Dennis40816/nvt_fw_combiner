// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class CanonicalCatalogSnapshotDigestTests
{
    // IC publication pins measured from the production source after formal policy rebinding.
    private const string IcPinnedSha256 = "9b313357a8da461e7de300dd6471ef75c18a0f18b3ed4ddd854a75403c27b5e9";
    private const int IcPinnedLength = 662_644;
    private static readonly (string Name, int Length, string Sha256)[] IcPinnedSections =
    [
        ("catalog", 341, "3258c42baf81d0d7e6867225eb3dcbe6fed43a3d590175ee196e15fd056f13c9"),
        ("static-routes", 220_733, "1d912d295f77d8196cf42dc451936ffe2fe6714234dba0d0d67b6c1e20fa89ed"),
        ("dynamic-routes", 303_537, "13748cec30c9cbd5d28fe2b81ff36be5ad8eeea117b0e702c37efa944ae4d84a"),
        ("full-image-plans", 106_364, "029285b644e212fa113091b0849cce39ad896062efc418df3a92bd51991cee3c"),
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
