// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class CanonicalCatalogSnapshotDigestTests
{
    // IC publication pins reconcile ADR 0076, ADR 0089 and ADR 0090 source identities.
    // 2026-12-10: the TPFW naming declarations of the three AB IC rules (ADR 0050).
    // Parent reconstruction preserves every non-identity field and section length.
    // 2026-12-12: the Customization Features table adds one embedded file (v3 item 54A, ADR 0096).
    // 2026-12-13 item 44 (ADR 0099): General Replace retired. One dynamic route and its disclosure and
    // selector rows leave; the other sections re-pin only through IC-tree capability fingerprints.
    // 2026-12-14: merged with 1.3.0 #902 (INX vendor options). Values measured on the merged tree.
    private const string IcPinnedSha256 = "b69fee731f2de0e1a0add4edc86d0c38358fff1dc04d4cec57e8f6df3ceca6f7";
    private const int IcPinnedLength = 655_400;
    private static readonly (string Name, int Length, string Sha256)[] IcPinnedSections =
    [
        ("catalog", 341, "5b34e42ed4a56f8f66eb35ee67277ac4c884fda0b17c52cee6cc05dc037e28b0"),
        ("static-routes", 220_733, "c58e4725af7a0a34b1d8656a624ed1dc45dc6f2bca0df130ad9e4a2d065e8b0f"),
        ("dynamic-routes", 296_566, "9854726d158d426c0cc1201b001641779de66e70524e2367868ff11ba039c8d7"),
        ("full-image-plans", 106_364, "2520637f9fb1080eaef98ad5caabed0d7f9ac92bc0da22ef0ce6bfe76229e210"),
        ("disclosure", 19_963, "861d149844d65715e1a415faa822a652e46b9ebbbdbd8dbf41b9aafd407bca66"),
        ("selector", 11_409, "e6955b2b076fe68e3fc53ed65f069f5194ca074c0466f37a70044cfbd17ff031"),
        ("certification", 24, "eb0edc192f3394a161de752c7d53cef86dd32bf94e352929b9f715db1efd5353"),
    ];

    /// <summary>Prints every provisional IC pin and complete V2/IC publication for review.</summary>
    [Fact]
    public void IcProductionSourcePublishesTheProvisionalSnapshot()
    {
        CanonicalCapabilityCatalog v2 = new(CanonicalCapabilityCatalogMigrationTests.CreateV2CatalogSource());
        var baseline = CanonicalCatalogSnapshotDigest.Create(
            ReloadSucceeded(v2, TestContext.Current.CancellationToken));
        AssertPinned(baseline, "isolated V2 baseline before IC comparison");
        CanonicalCapabilityCatalog catalog = new(CompositionHostServices.CreateCanonicalCapabilityCatalogSource());
        var digest = CanonicalCatalogSnapshotDigest.Create(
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
        var host = CompositionHostServices.Create(IsolatedLocalState.CreateDirectory());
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
