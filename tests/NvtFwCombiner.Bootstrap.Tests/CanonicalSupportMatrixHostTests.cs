using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Protects focused Support Matrix wiring over the Application-owned catalog.</summary>
public sealed class CanonicalSupportMatrixHostTests(CanonicalSupportMatrixSeedFixture fixture)
    : IClassFixture<CanonicalSupportMatrixSeedFixture>
{
    /// <summary>Explicit hosts publish independently without process-wide serialization.</summary>
    [Fact]
    public void ExplicitHostsOwnIndependentCatalogPublications()
    {
        var first = new IsolatedBootstrapTestHost();
        var second = new IsolatedBootstrapTestHost();

        Assert.Equal(
            CanonicalSupportMatrixCatalogState.Loading,
            first.Services.CanonicalSupportMatrixQuery.Query().State);
        Assert.Equal(
            CanonicalSupportMatrixCatalogState.Loading,
            second.Services.CanonicalSupportMatrixQuery.Query().State);

        CapabilityCatalogReloadResult reload = first.Catalog.Reload(
            TestContext.Current.CancellationToken);

        Assert.True(reload.Succeeded);
        Assert.Equal(
            CanonicalSupportMatrixCatalogState.Current,
            first.Services.CanonicalSupportMatrixQuery.Query().State);
        Assert.Equal(
            CanonicalSupportMatrixCatalogState.Loading,
            second.Services.CanonicalSupportMatrixQuery.Query().State);
    }

    /// <summary>An in-flight worker load cannot block the UI reporting query.</summary>
    [Fact(Timeout = 30_000)]
    public async Task QueryReturnsLoadingWhileBackgroundWarmIsInFlight()
    {
        CapabilityCatalogLoadResult seed = fixture.Seed;
        using var source = new BlockingProbeSource(seed.Candidate!);
        var catalog = new CanonicalCapabilityCatalog(source);
        Task<CanonicalCapabilityCatalogSnapshot?> load = Task.Run(
            catalog.TryGetCurrentSnapshot,
            TestContext.Current.CancellationToken);

        try
        {
            await source.LoadStarted.Task.WaitAsync(TestContext.Current.CancellationToken);
            // Dedicated thread: a busy pool cannot delay it, and the blocked load makes any bound sufficient.
            Task<CanonicalSupportMatrixQueryResult> queryTask = Task.Factory.StartNew(
                catalog.Query,
                TestContext.Current.CancellationToken,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default);
            Task completed = await Task.WhenAny(
                queryTask,
                Task.Delay(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
            Assert.Same(queryTask, completed);
            Assert.Equal(
                CanonicalSupportMatrixCatalogState.Loading,
                (await queryTask).State);
        }
        finally
        {
            source.AllowLoad.Set();
#pragma warning disable xUnit1051 // Cleanup must observe the worker after test cancellation.
            _ = await load.WaitAsync(TimeSpan.FromSeconds(5));
#pragma warning restore xUnit1051
        }

        Assert.Equal(CanonicalSupportMatrixCatalogState.Current, catalog.Query().State);
    }

    /// <summary>Concurrent reloads cannot publish reporting state out of catalog order.</summary>
    [Fact]
    public async Task CatalogSerializesReloadAndReportingPublication()
    {
        CapabilityCatalogLoadResult seed = fixture.Seed;
        var source = new ConcurrentProbeSource(seed.Candidate!);
        var catalog = new CanonicalCapabilityCatalog(source);

        Assert.Equal(CanonicalSupportMatrixCatalogState.Loading, catalog.Query().State);
        Assert.Equal(0, source.LoadCount);

        CapabilityCatalogReloadResult[] reloads = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(_ => Task.Run(
                () => catalog.Reload(TestContext.Current.CancellationToken),
                TestContext.Current.CancellationToken)));

        Assert.Equal(1, source.MaximumConcurrentLoads);
        int latestGeneration = reloads.Max(static reload =>
            int.Parse(
                reload.Snapshot!.CatalogVersion.Split('.')[^1],
                System.Globalization.CultureInfo.InvariantCulture));
        CanonicalCapabilityCatalogSnapshot latest = catalog.GetCurrentSnapshot();
        Assert.Equal(
            $"1.0.{latestGeneration}",
            latest.CatalogVersion);
    }

    /// <summary>One explicitly constructed host query observes its own catalog publication.</summary>
    [Fact]
    public void FocusedQueryUsesTheSharedCanonicalCatalogPublication()
    {
        var host = CompositionHostServices.Create(IsolatedLocalState.CreateDirectory());
        ICanonicalSupportMatrixQuery query = host.CanonicalSupportMatrixQuery;
        CapabilityCatalogReloadResult reload =
            host.Catalog.Reload(
                TestContext.Current.CancellationToken);

        CanonicalSupportMatrixQueryResult result = query.Query();

        Assert.True(reload.Succeeded);
        Assert.Equal(CanonicalSupportMatrixCatalogState.Current, result.State);
        Assert.Equal(reload.Snapshot!.ResolutionToken, result.Matrix!.ResolutionToken);
        Assert.Equal(95, result.Matrix.Rows.Count);
        Assert.Equal(
            reload.Snapshot.Capabilities.Count + reload.Snapshot.DynamicRoutes.Count,
            result.Matrix.Rows.Count);
    }

    /// <summary>The authorable IC, mode and IC Count rows are a fixed literal table; a support change shows as a diff here.</summary>
    [Fact]
    public void AuthorableRoutesMatchTheFixedIcModeIcCountTable()
    {
        var host = CompositionHostServices.Create(IsolatedLocalState.CreateDirectory());
        Assert.True(host.Catalog.Reload(TestContext.Current.CancellationToken).Succeeded);

        string[] expected =
        [
            "NT51917|ctrlram-replace|1-ic",
            "NT51917|ctrlram-replace|2-ic",
            "NT51917|ctrlram-replace|3-ic",
            "NT51917|customized-merge|not-applicable",
            "NT51917|standard-merge|selector-free",
            "NT51919|ab-merge|selector-free",
            "NT51919|ctrlram-replace|1-ic",
            "NT51919|ctrlram-replace|2-8-ic",
            "NT51919|customized-merge|not-applicable",
            "NT51919|standard-merge|selector-free",
            "NT51923|ctrlram-replace|1-ic",
            "NT51923|ctrlram-replace|2-plus-ic",
            "NT51923|customized-merge|not-applicable",
            "NT51923|standard-merge|selector-free",
            "NT51925|ctrlram-replace|1-ic",
            "NT51925|ctrlram-replace|2-plus-ic",
            "NT51925|standard-merge|selector-free",
            "NT51926|ctrlram-replace|1-ic",
            "NT51926|ctrlram-replace|2-plus-ic",
            "NT51926|customized-merge|not-applicable",
            "NT51926|standard-merge|selector-free",
            "NT51927|ctrlram-replace|1-ic",
            "NT51927|ctrlram-replace|2-ic",
            "NT51927|ctrlram-replace|3-ic",
            "NT51927|customized-merge|not-applicable",
            "NT51927|standard-merge|selector-free",
            "NT51928BT|standard-merge|selector-free",
            "NT51928|ctrlram-replace|1-ic",
            "NT51928|ctrlram-replace|2-ic",
            "NT51928|ctrlram-replace|3-ic",
            "NT51928|customized-merge|not-applicable",
            "NT51928|standard-merge|selector-free",
            "NT51929|ab-merge|selector-free",
            "NT51929|ctrlram-replace|1-ic",
            "NT51929|ctrlram-replace|2-8-ic",
            "NT51929|customized-merge|not-applicable",
            "NT51929|standard-merge|selector-free",
            "NT51932|ab-merge|selector-free",
            "NT51932|ctrlram-replace|1-ic",
            "NT51932|ctrlram-replace|2-8-ic",
            "NT51932|customized-merge|not-applicable",
            "NT51932|standard-merge|selector-free",
            "NT51950|ab-merge|1-ic",
            "NT51950|ab-merge|2-plus-ic",
            "NT51950|ctrlram-replace|1-ic",
            "NT51950|ctrlram-replace|2-ic",
            "NT51950|customized-merge|not-applicable",
            "NT51950|standard-merge|selector-free",
            "NT51951|ab-merge|selector-free",
            "NT51951|ctrlram-replace|1-ic",
            "NT51951|ctrlram-replace|2-ic",
            "NT51951|customized-merge|not-applicable",
            "NT51951|standard-merge|selector-free",
        ];
        string[] actual =
        [
            .. host.CanonicalSupportMatrixQuery.Query().Matrix!.Rows
                .Where(static row => row.Authoring.Value == CapabilityAuthoringAvailability.Available)
                .Select(static row => $"{row.Identity.IcId}|{row.Identity.WorkflowId}|{row.Identity.IcCountVariant}")
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ];

        Assert.Equal(expected, actual);
    }

    private sealed class ConcurrentProbeSource(
        CanonicalCapabilityCatalogCandidate seed) :
        ICanonicalCapabilityCatalogSource
    {
        private int _activeLoads;
        private int _generation;
        private int _maximumConcurrentLoads;

        internal int LoadCount => Volatile.Read(ref _generation);

        internal int MaximumConcurrentLoads => Volatile.Read(ref _maximumConcurrentLoads);

        public CapabilityCatalogLoadResult Load(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int active = Interlocked.Increment(ref _activeLoads);
            UpdateMaximum(active);
            try
            {
                Thread.Sleep(5);
                int generation = Interlocked.Increment(ref _generation);
                return CapabilityCatalogLoadResult.Success(
                    new CanonicalCapabilityCatalogCandidate(
                        seed.CatalogId,
                        $"1.0.{generation}",
                        seed.SourceSha256,
                        seed.Definitions,
                        seed.DynamicDefinitions));
            }
            finally
            {
                _ = Interlocked.Decrement(ref _activeLoads);
            }
        }

        private void UpdateMaximum(int active)
        {
            int current = Volatile.Read(ref _maximumConcurrentLoads);
            while (active > current)
            {
                int observed = Interlocked.CompareExchange(
                    ref _maximumConcurrentLoads,
                    active,
                    current);
                if (observed == current)
                {
                    return;
                }

                current = observed;
            }
        }
    }

    private sealed class BlockingProbeSource(
        CanonicalCapabilityCatalogCandidate candidate) :
        ICanonicalCapabilityCatalogSource,
        IDisposable
    {
        internal TaskCompletionSource LoadStarted { get; } = new(
            TaskCreationOptions.RunContinuationsAsynchronously);

        internal ManualResetEventSlim AllowLoad { get; } = new(false);

        public CapabilityCatalogLoadResult Load(CancellationToken cancellationToken)
        {
            _ = LoadStarted.TrySetResult();
            AllowLoad.Wait(cancellationToken);
            return CapabilityCatalogLoadResult.Success(candidate);
        }

        public void Dispose()
        {
            AllowLoad.Dispose();
        }
    }
}

/// <summary>Loads the production candidate before the host query test timeout begins.</summary>
public sealed class CanonicalSupportMatrixSeedFixture
{
    internal CapabilityCatalogLoadResult Seed { get; } =
        CompositionHostServices.CreateCanonicalCapabilityCatalogSource().Load(CancellationToken.None);
}
