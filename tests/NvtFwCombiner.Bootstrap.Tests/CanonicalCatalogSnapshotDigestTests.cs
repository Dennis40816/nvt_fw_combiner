using NvtFwCombiner.Application.Capabilities;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// Pins the complete published built-in catalog snapshot, so a nondeterministic
/// load or an unreviewed behavior change in any published section is caught.
/// </summary>
public sealed partial class CanonicalCatalogSnapshotDigestTests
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

    private const int SequentialReloads = 5;
    private const int ConcurrentLoads = 4;

    private static readonly TimeSpan StartTimeout = TimeSpan.FromMinutes(1);

    private static async Task<List<CanonicalCapabilityCatalogSnapshot>> LoadRepeatedSnapshotsAsync(
        Func<ICanonicalCapabilityCatalogSource> createSource, CancellationToken cancellationToken)
    {
        CanonicalCapabilityCatalog catalog = new(
            createSource());
        List<CanonicalCapabilityCatalogSnapshot> published = [];
        for (int reload = 0; reload < SequentialReloads; reload++)
        {
            published.Add(ReloadSucceeded(catalog, cancellationToken));
        }

        published.AddRange(await RunTogetherAsync(
            ConcurrentLoads,
            _ => ReloadSucceeded(catalog, cancellationToken),
            cancellationToken));

        return published;
    }

    private static async Task<CanonicalCapabilityCatalogSnapshot[]> LoadIndependentSnapshotsAsync(
        Func<ICanonicalCapabilityCatalogSource> createSource, CancellationToken cancellationToken)
    {
        CanonicalCapabilityCatalog[] catalogs =
        [
            .. Enumerable.Range(0, ConcurrentLoads).Select(_ => new CanonicalCapabilityCatalog(
                createSource())),
        ];

        return await RunTogetherAsync(
            ConcurrentLoads,
            participant => ReloadSucceeded(catalogs[participant], cancellationToken),
            cancellationToken);
    }

    private static async Task<CanonicalCapabilityCatalogSnapshot> LoadFreshHostSnapshotAsync(CompositionHostServices host)
    {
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
        return snapshot;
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
        using Barrier start = new(participants);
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

    private static string DescribeIssues(IReadOnlyList<CapabilityCatalogIssue> issues)
    {
        return string.Join(
            Environment.NewLine,
            issues.Select(static issue => $"{issue.Code}: {issue.Message}"));
    }
}
