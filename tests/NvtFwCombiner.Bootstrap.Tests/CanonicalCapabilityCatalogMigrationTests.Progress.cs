using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class CanonicalCapabilityCatalogMigrationTests
{
    /// <summary>The production source emits each real route completion before one typed terminal result.</summary>
    [Fact]
    public async Task SourceReportsCanonicalRouteMaterializationProgress()
    {
        Assert.NotNull(typeof(CompositionHostServices).GetMethod(
            nameof(CompositionHostServices.Create),
            Type.EmptyTypes));
        var host = CompositionHostServices.Create(IsolatedLocalState.CreateDirectory());

        List<CanonicalCapabilityCatalogLoadUpdate> first = await ReadUpdatesAsync(
            host.CanonicalCatalogLoader.LoadAsync(TestContext.Current.CancellationToken));
        CapabilityCatalogReloadResult firstResult = TerminalResult(first);
        Assert.True(firstResult.Succeeded);
        List<double> reports = ProgressValues(first);

        CanonicalCapabilityCatalogSnapshot snapshot = host.Catalog.GetCurrentSnapshot();
        int routeCount = snapshot.Capabilities.Count + snapshot.DynamicRoutes.Count;
        Assert.True(routeCount > 1);
        Assert.Equal(
            Enumerable.Range(0, routeCount + 1)
                .Select(completed => (double)completed / (routeCount + 1))
                .Append(1),
            reports);

        Assert.True(host.Catalog.Reload(TestContext.Current.CancellationToken).Succeeded);

        List<CanonicalCapabilityCatalogLoadUpdate> retry = await ReadUpdatesAsync(
            host.CanonicalCatalogLoader.LoadAsync(TestContext.Current.CancellationToken));
        Assert.True(TerminalResult(retry).Succeeded);
        Assert.Equal(reports, ProgressValues(retry));

        CanonicalCapabilityCatalogSnapshot published = host.Catalog.GetCurrentSnapshot();
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ReadUpdatesAsync(
            host.CanonicalCatalogLoader.LoadAsync(cancelled.Token)));
        Assert.Same(published, host.Catalog.GetCurrentSnapshot());
    }

    /// <summary>Concurrent operations retain distinct FIFO progress and terminal-result streams.</summary>
    [Fact]
    public async Task ConcurrentCatalogLoadsKeepProgressRequestScoped()
    {
        var firstEntered = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirst = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        int invocation = 0;
        var catalog = new CanonicalCapabilityCatalog(
            CompositionHostServices.CreateCanonicalCapabilityCatalogSource(
                () =>
                {
                    int current = Interlocked.Increment(ref invocation);
                    if (current == 1)
                    {
                        _ = firstEntered.TrySetResult();
                        releaseFirst.Task.GetAwaiter().GetResult();
                    }

                    return BuiltInCanonicalCapabilityPolicy.Load() with
                    {
                        CatalogVersion = $"parallel-{current}",
                        SourceSha256 = new string(current == 1 ? 'a' : 'b', 64),
                    };
                }));

        Task<List<CanonicalCapabilityCatalogLoadUpdate>> first = ReadUpdatesAsync(
            catalog.LoadAsync(TestContext.Current.CancellationToken));
        await firstEntered.Task.WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken);
        Task<List<CanonicalCapabilityCatalogLoadUpdate>> second = ReadUpdatesAsync(
            catalog.LoadAsync(TestContext.Current.CancellationToken));
        _ = releaseFirst.TrySetResult();

        List<CanonicalCapabilityCatalogLoadUpdate>[] operations =
            await Task.WhenAll(first, second);
        CapabilityCatalogReloadResult firstResult = TerminalResult(operations[0]);
        CapabilityCatalogReloadResult secondResult = TerminalResult(operations[1]);
        Assert.True(firstResult.Succeeded);
        Assert.True(secondResult.Succeeded);
        Assert.Equal("parallel-1", firstResult.Snapshot!.CatalogVersion);
        Assert.Equal("parallel-2", secondResult.Snapshot!.CatalogVersion);
        Assert.NotSame(firstResult.Snapshot, secondResult.Snapshot);
        Assert.NotEqual(
            firstResult.Snapshot.ResolutionToken,
            secondResult.Snapshot.ResolutionToken);
        Assert.Equal(2, invocation);
        Assert.Equal(ProgressValues(operations[0]), ProgressValues(operations[1]));
    }

    /// <summary>Typed failure and unexpected exceptions close only their own stream before Retry.</summary>
    [Fact]
    public async Task FailedCatalogLoadClosesProgressAndRetryStartsFresh()
    {
        int invocation = 0;
        var catalog = new CanonicalCapabilityCatalog(
            CompositionHostServices.CreateCanonicalCapabilityCatalogSource(
                () => Interlocked.Increment(ref invocation) is 1 or 3
                    ? throw new InvalidDataException("Catalog unavailable.")
                    : BuiltInCanonicalCapabilityPolicy.Load()));

        List<CanonicalCapabilityCatalogLoadUpdate> failed = await ReadUpdatesAsync(
            catalog.LoadAsync(TestContext.Current.CancellationToken));
        CapabilityCatalogReloadResult failure = TerminalResult(failed);
        Assert.False(failure.Succeeded);
        Assert.Empty(ProgressValues(failed));

        List<CanonicalCapabilityCatalogLoadUpdate> retry = await ReadUpdatesAsync(
            catalog.LoadAsync(TestContext.Current.CancellationToken));
        CapabilityCatalogReloadResult success = TerminalResult(retry);
        Assert.True(success.Succeeded);
        Assert.True(ProgressValues(retry).Count > 1);

        List<CanonicalCapabilityCatalogLoadUpdate> retained = await ReadUpdatesAsync(
            catalog.LoadAsync(TestContext.Current.CancellationToken));
        CapabilityCatalogReloadResult retainedFailure = TerminalResult(retained);
        Assert.False(retainedFailure.Succeeded);
        Assert.True(retainedFailure.RetainedLastKnownGood);
        Assert.Same(success.Snapshot, retainedFailure.Snapshot);
        Assert.DoesNotContain(1d, ProgressValues(retained));

        var unexpectedCatalog = new CanonicalCapabilityCatalog(
            CompositionHostServices.CreateCanonicalCapabilityCatalogSource(
                () => throw new InvalidOperationException("Unexpected failure.")));
        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => ReadUpdatesAsync(
            unexpectedCatalog.LoadAsync(TestContext.Current.CancellationToken)));
    }

    /// <summary>A streamed invalid candidate cannot replace the last-known-good snapshot and Retry is fresh.</summary>
    [Fact]
    public async Task StreamedInvalidCandidateRetainsLastKnownGoodBeforeRetry()
    {
        CapabilityCatalogLoadResult valid =
            CompositionHostServices.CreateCanonicalCapabilityCatalogSource().Load(
                TestContext.Current.CancellationToken);
        Assert.True(valid.Succeeded);
        var invalid = new CanonicalCapabilityCatalogCandidate(
            "canonical-capability-catalog",
            "invalid-empty",
            new string('c', 64),
            []);
        var catalog = new CanonicalCapabilityCatalog(
            new QueuedCandidateSource(
                valid,
                CapabilityCatalogLoadResult.Success(invalid),
                valid));

        CapabilityCatalogReloadResult seed = TerminalResult(await ReadUpdatesAsync(
            catalog.LoadAsync(TestContext.Current.CancellationToken)));
        CapabilityCatalogReloadResult rejected = TerminalResult(await ReadUpdatesAsync(
            catalog.LoadAsync(TestContext.Current.CancellationToken)));

        Assert.False(rejected.Succeeded);
        Assert.True(rejected.RetainedLastKnownGood);
        Assert.Same(seed.Snapshot, rejected.Snapshot);
        Assert.Equal(
            CapabilityCatalogIssueCodes.InvalidCandidate,
            Assert.Single(rejected.Issues).Code);

        CapabilityCatalogReloadResult retry = TerminalResult(await ReadUpdatesAsync(
            catalog.LoadAsync(TestContext.Current.CancellationToken)));
        Assert.True(retry.Succeeded);
        Assert.NotSame(seed.Snapshot, retry.Snapshot);
    }

    internal static async Task<List<CanonicalCapabilityCatalogLoadUpdate>> ReadUpdatesAsync(
        IAsyncEnumerable<CanonicalCapabilityCatalogLoadUpdate> updates)
    {
        var collected = new List<CanonicalCapabilityCatalogLoadUpdate>();
        await foreach (CanonicalCapabilityCatalogLoadUpdate update in updates.WithCancellation(
                           TestContext.Current.CancellationToken))
        {
            collected.Add(update);
        }

        return collected;
    }

    private static async Task ReadUpdatesAsync(
        IAsyncEnumerable<CanonicalCapabilityCatalogLoadUpdate> updates,
        List<CanonicalCapabilityCatalogLoadUpdate> collected)
    {
        await foreach (CanonicalCapabilityCatalogLoadUpdate update in updates.WithCancellation(
                           TestContext.Current.CancellationToken))
        {
            collected.Add(update);
        }
    }

    internal static CapabilityCatalogReloadResult TerminalResult(
        IReadOnlyList<CanonicalCapabilityCatalogLoadUpdate> updates)
    {
        CanonicalCapabilityCatalogLoadUpdate terminal = Assert.Single(
            updates,
            static update => update.Result is not null);
        Assert.Same(terminal, updates[^1]);
        return terminal.Result!;
    }

    private static List<double> ProgressValues(
        IEnumerable<CanonicalCapabilityCatalogLoadUpdate> updates)
    {
        return [.. updates.Where(static update => update.Progress.HasValue)
            .Select(static update => update.Progress!.Value)];
    }

    private sealed class QueuedCandidateSource(
        params CapabilityCatalogLoadResult[] results) :
        ICanonicalCapabilityCatalogSource
    {
        private readonly Queue<CapabilityCatalogLoadResult> _results = new(results);

        public CapabilityCatalogLoadResult Load(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return _results.Dequeue();
        }
    }
}
