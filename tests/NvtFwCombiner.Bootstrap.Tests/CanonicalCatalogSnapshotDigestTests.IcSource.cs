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
    private const string IcPinnedSha256 = "dd2eab533f89f0c0bff5bcf66f593e96457df8cda642f5bcc1331e679f165a93";
    private const int IcPinnedLength = 702_645;
    private static readonly (string Name, int Length, string Sha256)[] IcPinnedSections =
    [
        ("catalog", 342, "9c7c41ca3c5f67f3543ec885aa902bb00354c0f469d384014678ef9ab48021dc"),
        ("static-routes", 266_622, "2429b11dbcd91b716f4ba8002de8470ade3924b61050ce7b12e87d63a28a3068"),
        ("dynamic-routes", 296_566, "26b81d01da81cf34279512046464000808db1897be3753e968e6d72e34864a9b"),
        ("full-image-plans", 106_364, "9f529571d4b9479228ddc60fe4f3356df14a6cb537449bd5c380782e29ea31af"),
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
