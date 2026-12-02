using System.Globalization;
using System.Text;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// Pins the complete published built-in catalog snapshot, so a nondeterministic
/// load or an unreviewed behavior change in any published section is caught.
/// </summary>
public sealed class CanonicalCatalogSnapshotDigestTests
{
    // Pinned from the published snapshot of base 186036f8e (v1.1.11 product
    // behavior plus the Startup A unit 1/2 load changes, which keep results).
    // Re-pinned by NVT-END-FLAG-1113-01 (ADR 0076): the policy source hash,
    // the NT51950/NT51951 capability fingerprints and the dp-perspective
    // family version/hash changed; every section length is unchanged.
    // Re-pinned by TP-SVN-MODEL-1113-01: the policy source hash, every route
    // capability fingerprint and the re-pinned family versions/hashes changed;
    // static routes gain their display-only TP SVN metadata entries (length
    // 98164 -> 108496); the other section lengths are unchanged.
    // Decision 192 (WS-DPREGIONS): DP declaration identities re-pin the policy
    // source and seven AB Merge/AB CtrlRAM dynamic routes. Section lengths,
    // publication/evidence decisions and all other sections remain unchanged.
    // Decision 195 moves only the two 1024k B CMI ranges; its shared bundle
    // identity re-pins the same sections and seven routes without length changes.
    // Proposed ADR 0084 isolates nine NT51925 Candidate/ContractOnly declarations
    // in their own maps, families and bundles. Re-pinned from the production
    // catalog probe; existing NT51923/NT51926 identities and Golden expectations
    // are restored to v1.2.1. PR4b now opens all nine as unverified candidates;
    // catalog and Standard/CtrlRAM available-IC counts become 11.
    // The 2026-10-14 amendment moves the five NT51925 profiles to the
    // executable-candidate stage; authoring, publication and evidence values
    // stay unchanged and the Standard route publishes execution-admitted=true.
    // Task 925-F moves only NT51925 Standard to one version-conditioned map set;
    // all other IC definition identities remain pinned to d554add5e.
    // PR4b re-pins catalog, dynamic-routes and selector: nine NT51925 authoring decisions open.
    // Owner decision 2026-11-28 (9b, 9c) opens the FW 1.x cascade S0 CtrlRAM and S0 header
    // fields: the policy source hash and the eight NT51925 CtrlRAM route fingerprints re-pin
    // catalog and dynamic-routes. Every section length is unchanged.
    // Combiner 1.14.0 (x64) changes the executable pin: catalog and dynamic-routes
    // re-pin. Every section length is unchanged.
    // Evidence restore (AB real-golden routes): the policy source hash and the evidence
    // decisions of three AB Merge routes re-pin catalog and dynamic-routes. The dynamic-routes
    // length 277595 -> 277471 only follows the shorter evidence source references. Static
    // routes, full-image plans, disclosure, selector and certification are unchanged.
    // PrebuiltProfileCatalogEquivalenceTests.AssertPinned pins the same published digest.
    // A change here is a published catalog change and needs its own review.
    private const string PinnedSha256 =
        "da92589a56c6c0885529dac352b9762de32a631eca8f98e7028ccd50518fced7";
    private const int PinnedLength = 524_341;
    private const int SequentialReloads = 5;
    private const int ConcurrentLoads = 4;

    private static readonly (string Name, int Length, string Sha256)[] PinnedSections =
    [
        ("catalog", 341, "ad08567d9a31eab374ed860e83fa5a8ecac2c84a4858587a41c5424ea8eb890b"),
        ("static-routes", 108_496, "bd79eb2c64579f10aa1c7cbccd519d66151cbcdf0e5ab6f25f72e8727e4daf01"),
        ("dynamic-routes", 277_471, "ff8b4eabf4c481d777854e9e0e0e0b2d8fdc509b465750183b66cd8fc3390a53"),
        ("full-image-plans", 106_364, "3052ae411884f7c44713a18286360b2d4f1d410bf0c4bc97ab2c3f3c9dea2df9"),
        ("disclosure", 20_003, "d950b9463bd0fe11e96a8b2ca4a650448ff9aad0bdaa16beb1a5502c978d35be"),
        ("selector", 11_642, "5bdbc27ac9ba3b60337a34e6f204ac02ae7fbda9c82e5642ba8b6353168b0e14"),
        ("certification", 24, "eb0edc192f3394a161de752c7d53cef86dd32bf94e352929b9f715db1efd5353"),
    ];

    private static readonly TimeSpan StartTimeout = TimeSpan.FromMinutes(1);

    /// <summary>The production source publishes exactly the pinned catalog snapshot.</summary>
    [Fact]
    public void ProductionSourcePublishesThePinnedSnapshot()
    {
        var catalog = new CanonicalCapabilityCatalog(
            CompositionHostServices.CreateCanonicalCapabilityCatalogSource());

        CanonicalCapabilityCatalogSnapshot snapshot =
            ReloadSucceeded(catalog, TestContext.Current.CancellationToken);

        AssertPinned(CanonicalCatalogSnapshotDigest.Create(snapshot), "production source");
    }

    /// <summary>Sequential and concurrent reloads of one catalog republish the same snapshot content.</summary>
    [Fact]
    public async Task SequentialAndConcurrentReloadsRepublishThePinnedSnapshot()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        var catalog = new CanonicalCapabilityCatalog(
            CompositionHostServices.CreateCanonicalCapabilityCatalogSource());
        List<CanonicalCapabilityCatalogSnapshot> published = [];
        for (int reload = 0; reload < SequentialReloads; reload++)
        {
            published.Add(ReloadSucceeded(catalog, cancellationToken));
        }

        published.AddRange(await RunTogetherAsync(
            ConcurrentLoads,
            _ => ReloadSucceeded(catalog, cancellationToken),
            cancellationToken));

        Assert.Equal(
            published.Count,
            published.Select(static snapshot => snapshot.ResolutionToken).Distinct().Count());
        for (int index = 0; index < published.Count; index++)
        {
            AssertPinned(
                CanonicalCatalogSnapshotDigest.Create(published[index]),
                FormattableString.Invariant($"reload {index + 1} of {published.Count}"));
        }
    }

    /// <summary>Independent catalogs loading at the same time in one process publish the same content.</summary>
    [Fact]
    public async Task IndependentCatalogsLoadedInParallelPublishThePinnedSnapshot()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        CanonicalCapabilityCatalog[] catalogs =
        [
            .. Enumerable.Range(0, ConcurrentLoads).Select(static _ => new CanonicalCapabilityCatalog(
                CompositionHostServices.CreateCanonicalCapabilityCatalogSource())),
        ];

        CanonicalCapabilityCatalogSnapshot[] snapshots = await RunTogetherAsync(
            ConcurrentLoads,
            participant => ReloadSucceeded(catalogs[participant], cancellationToken),
            cancellationToken);

        for (int index = 0; index < snapshots.Length; index++)
        {
            AssertPinned(
                CanonicalCatalogSnapshotDigest.Create(snapshots[index]),
                FormattableString.Invariant($"parallel catalog {index + 1} of {snapshots.Length}"));
        }
    }

    /// <summary>A fresh product host graph loads through its startup loader to the same content.</summary>
    [Fact]
    public async Task FreshHostGraphPublishesThePinnedSnapshot()
    {
        CompositionHostServices host = CompositionHostServices.Create(IsolatedLocalState.CreateDirectory());
        CapabilityCatalogReloadResult? result = null;
        await foreach (CanonicalCapabilityCatalogLoadUpdate update in
                       host.CanonicalCatalogLoader.LoadAsync(TestContext.Current.CancellationToken))
        {
            result = update.Result ?? result;
        }

        Assert.NotNull(result);
        Assert.True(result.Succeeded, DescribeIssues(result.Issues));
        CanonicalCapabilityCatalogSnapshot snapshot =
            Assert.IsType<CanonicalCapabilityCatalogSnapshot>(result.Snapshot);
        Assert.Same(snapshot, host.Catalog.GetCurrentSnapshot());
        AssertPinned(CanonicalCatalogSnapshotDigest.Create(snapshot), "fresh host graph");
    }

    private static CanonicalCapabilityCatalogSnapshot ReloadSucceeded(
        CanonicalCapabilityCatalog catalog,
        CancellationToken cancellationToken)
    {
        CapabilityCatalogReloadResult result = catalog.Reload(cancellationToken);
        Assert.True(result.Succeeded, DescribeIssues(result.Issues));
        Assert.False(result.RetainedLastKnownGood);
        return Assert.IsType<CanonicalCapabilityCatalogSnapshot>(result.Snapshot);
    }

    private static async Task<TResult[]> RunTogetherAsync<TResult>(
        int participants,
        Func<int, TResult> work,
        CancellationToken cancellationToken)
    {
        using var start = new Barrier(participants);
        Task<TResult>[] tasks =
        [
            .. Enumerable.Range(0, participants).Select(participant => Task.Factory.StartNew(
                () => start.SignalAndWait(StartTimeout, cancellationToken)
                    ? work(participant)
                    : throw new TimeoutException("Concurrent catalog loads did not start together."),
                cancellationToken,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default)),
        ];
        return await Task.WhenAll(tasks);
    }

    private static void AssertPinned(CanonicalCatalogSnapshotDigest digest, string context)
    {
        if (StringComparer.Ordinal.Equals(digest.Sha256, PinnedSha256))
        {
            return;
        }

        var message = new StringBuilder();
        _ = message
            .AppendLine(CultureInfo.InvariantCulture, $"The published catalog snapshot changed ({context}).")
            .AppendLine(CultureInfo.InvariantCulture, $"pinned sha256 {PinnedSha256}, length {PinnedLength}")
            .AppendLine(CultureInfo.InvariantCulture, $"actual sha256 {digest.Sha256}, length {digest.Text.Length}");
        int offset = 0;
        foreach (CanonicalCatalogDigestSection actual in digest.Sections)
        {
            (string Name, int Length, string Sha256)[] pinned =
            [
                .. PinnedSections.Where(section => StringComparer.Ordinal.Equals(section.Name, actual.Name)),
            ];
            bool changed = pinned.Length != 1 ||
                pinned[0].Length != actual.Length ||
                !StringComparer.Ordinal.Equals(pinned[0].Sha256, actual.Sha256);
            string expected = pinned.Length == 1
                ? FormattableString.Invariant($"length {pinned[0].Length}, sha256 {pinned[0].Sha256}")
                : "not pinned";
            string marker = changed ? " CHANGED" : string.Empty;
            _ = message.AppendLine(
                CultureInfo.InvariantCulture,
                $"section {actual.Name}: length {actual.Length}, sha256 {actual.Sha256} (pinned {expected}){marker}");
            int end = offset + actual.Length;
            if (changed)
            {
                TestContext.Current.TestOutputHelper?.WriteLine(digest.Text[offset..end]);
            }

            offset = end;
        }

        _ = message.AppendLine("The canonical text of each changed section is in the test output.");
        Assert.Fail(message.ToString());
    }

    private static string DescribeIssues(IReadOnlyList<CapabilityCatalogIssue> issues)
    {
        return string.Join(
            Environment.NewLine,
            issues.Select(static issue => $"{issue.Code}: {issue.Message}"));
    }
}
