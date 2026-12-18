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
    private const string IcPinnedSha256 = "4d7af6e3949cfd3c594fff5c53e9e0cf02171af85b396e27045ef75b680ea33d";
    private const int IcPinnedLength = 702_645;
    private static readonly (string Name, int Length, string Sha256)[] IcPinnedSections =
    [
        ("catalog", 342, "2f80bbeacb8cbaaa09c70eec6b513243ce180d1785f049d4e5cd7cf595a3541e"),
        ("static-routes", 266_622, "ce220599a3865407a444149383a108513a1adb34e7435325c90a4b9d1279e2a7"),
        ("dynamic-routes", 296_566, "d138c6842742dc58539bc61cc15c8bc2f43880a89db8d6534b5ad5d91569ce4a"),
        ("full-image-plans", 106_364, "cc285a7e97d389fa63fe58d62289fd7e2cd0b81a977fd0cf0919d9004c00dc92"),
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
