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
    private const string IcPinnedSha256 = "b6c922899bc6960e5ef798f528769581eac917e6fc62db9fd6e487f40fc7a0d9";
    private const int IcPinnedLength = 695_925;
    private static readonly (string Name, int Length, string Sha256)[] IcPinnedSections =
    [
        ("catalog", 342, "797c4112638331822c9aa68749d1a196721cfec584788d0be82c0db9c8477c3c"),
        ("static-routes", 266_622, "8437ec4ad0a3252735e59def5d825227712c20b44e3b644ead5f20cda35b4067"),
        ("dynamic-routes", 296_675, "c0daa3716ede3032d33b156dd0f4b14d5f8defc55a036bed88deb44aa50b1f53"),
        ("full-image-plans", 99_535, "92bc4eac520d5681e7c394bfa598d8bea1d8dfaeac35badbf6a6b3b108143fce"),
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
