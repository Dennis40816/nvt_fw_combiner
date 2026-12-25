// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class CanonicalCatalogSnapshotDigestTests
{
    // IC publication pins reconcile ADR 0076, ADR 0089 and ADR 0090 source identities.
    // 2026-12-10: the TPFW naming declarations of the three AB IC rules (ADR 0050).
    // Item 45 changes Standard blank fill and rebinds the shared IC tree.
    // All other plan bytes and the disclosure, selector and certification sections retain their pins.
    // 2026-12-12: the Customization Features table adds one embedded file (v3 item 54A, ADR 0096).
    // 2026-12-13 item 44 (ADR 0099): General Replace retired. One dynamic route and its disclosure and
    // selector rows leave; the other sections re-pin only through IC-tree capability fingerprints.
    // 2026-12-14: merged with 1.3.0 #902 (INX vendor options). Values measured on the merged tree.
    // 2026-12-18: three NT51928BT Standard Merge candidate routes join the catalog.
    // 2026-12-18: the NT51951 256 KiB Standard Merge route leaves the catalog (item 92).
    // 2026-12-18: the NT51951 AB layouts name Customer Info and the DP header backup. Only IC tree hashes change.
    // 2026-12-22: NT51951 AB/Standard LDC declarations rebind the merged IC tree and its projections.
    // 2026-12-24: the NT51929 family is built from the target files. Section lengths are unchanged.
    private const string IcPinnedSha256 = "5de563689e2e6d8775ed13f7f2496d51bdbfffe4cf1e1cf64c19db7fc5af145c";
    private const int IcPinnedLength = 695_925;
    private static readonly (string Name, int Length, string Sha256)[] IcPinnedSections =
    [
        ("catalog", 342, "b1bac6cd8853c14c3cfbc43e7c35a7abbdf80b96966653a74fbbb692a65cae3e"),
        ("static-routes", 266_622, "cd9893710d749fa93a8c77c304a0c3e308581bc0886282582c2c3682dbefccc2"),
        ("dynamic-routes", 296_675, "779a99fb12fb56a264ca137eb7fc8ae9fe3ec98f0794bf80c1f8c8f3999840b7"),
        ("full-image-plans", 99_535, "4bae833d79f7bbf45823e8b619aa775bc5bfaf2c28d23ae87726bc56021cefd4"),
        ("disclosure", 21_012, "11864d05c820295ea0e9c8de287d0ad404bfac51519604c7a9e0f089017afe0c"),
        ("selector", 11_715, "f017a7f3650da57421042e662dbbd3d90a141fd8fb73767a67761c4f64bc48c5"),
        ("certification", 24, "eb0edc192f3394a161de752c7d53cef86dd32bf94e352929b9f715db1efd5353"),
    ];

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
