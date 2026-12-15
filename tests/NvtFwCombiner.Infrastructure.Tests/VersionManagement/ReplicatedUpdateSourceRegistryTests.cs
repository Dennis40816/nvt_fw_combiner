using NvtFwCombiner.Application.VersionManagement;
using NvtFwCombiner.Infrastructure.VersionManagement;

namespace NvtFwCombiner.Infrastructure.Tests.VersionManagement;

/// <summary>Locks deterministic fail-closed selection across Registry replicas.</summary>
public sealed class ReplicatedUpdateSourceRegistryTests
{
    /// <summary>The highest valid monotonic revision wins regardless of replica order.</summary>
    [Fact]
    public async Task HighestValidRevisionWins()
    {
        UpdateSourceRegistrySnapshot primary = Snapshot(7, 'a');
        UpdateSourceRegistrySnapshot backup = Snapshot(8, 'b');
        var registry = new ReplicatedUpdateSourceRegistry(
            [new StubRegistry(Success(primary)), new StubRegistry(Success(backup))]);

        UpdateSourceRegistryLoadResult result = await registry.LoadAsync(
            TestContext.Current.CancellationToken);

        Assert.Same(backup, result.Snapshot);
        Assert.Equal(UpdateSourceRegistryLoadIssue.None, result.Issue);
        Assert.Equal<UpdateSourceRegistryReplicaObservation>(
            [new(1, UpdateSourceRegistryLoadIssue.None, 7, false), new(2, UpdateSourceRegistryLoadIssue.None, 8, true)],
            result.Replicas!);
        Assert.Null(result.Replicas![0].BackupNumber);
        Assert.Equal(1, result.Replicas[1].BackupNumber);
    }

    /// <summary>A newer primary wins by the same revision rule; ordering is only a tie-breaker.</summary>
    [Fact]
    public async Task NewerPrimaryWinsOverOlderBackup()
    {
        UpdateSourceRegistrySnapshot primary = Snapshot(8, 'b');
        var registry = new ReplicatedUpdateSourceRegistry(
            [new StubRegistry(Success(primary)), new StubRegistry(Success(Snapshot(7, 'a')))]);

        UpdateSourceRegistryLoadResult result = await registry.LoadAsync(
            TestContext.Current.CancellationToken);

        Assert.Same(primary, result.Snapshot);
        Assert.Collection(
            result.Replicas!,
            replica => Assert.True(replica.IsSelected),
            replica =>
            {
                Assert.False(replica.IsSelected);
                Assert.Equal(7, replica.RegistryRevision);
            });
    }

    /// <summary>An invalid replica cannot hide the other valid complete publication.</summary>
    [Fact]
    public async Task OneInvalidReplicaFallsBackToOtherValidReplica()
    {
        UpdateSourceRegistrySnapshot backup = Snapshot(4, 'c');
        var registry = new ReplicatedUpdateSourceRegistry(
            [
                new StubRegistry(new(null, UpdateSourceRegistryLoadIssue.InvalidManifest)),
                new StubRegistry(Success(backup)),
            ]);

        UpdateSourceRegistryLoadResult result = await registry.LoadAsync(
            TestContext.Current.CancellationToken);

        Assert.Same(backup, result.Snapshot);
        Assert.Equal(UpdateSourceRegistryLoadIssue.None, result.Issue);
    }

    /// <summary>When no replica is valid, the primary typed failure remains deterministic.</summary>
    [Fact]
    public async Task NoValidReplicaReturnsPrimaryFailure()
    {
        var registry = new ReplicatedUpdateSourceRegistry(
            [
                new StubRegistry(new(null, UpdateSourceRegistryLoadIssue.RegistryMissing)),
                new StubRegistry(new(null, UpdateSourceRegistryLoadIssue.InvalidManifest)),
            ]);

        UpdateSourceRegistryLoadResult result = await registry.LoadAsync(
            TestContext.Current.CancellationToken);

        Assert.Null(result.Snapshot);
        Assert.Equal(UpdateSourceRegistryLoadIssue.RegistryMissing, result.Issue);
        Assert.Equal(
            [UpdateSourceRegistryLoadIssue.RegistryMissing, UpdateSourceRegistryLoadIssue.InvalidManifest],
            result.Replicas!.Select(static replica => replica.Issue));
        Assert.All(result.Replicas!, static replica => Assert.False(replica.IsSelected));
    }

    /// <summary>Caller cancellation wins over the replica deadline and remains an exception.</summary>
    [Fact]
    public async Task CallerCancellationPropagatesWhileReplicaIsSynchronouslyBlocked()
    {
        using var releasePrimary = new ManualResetEventSlim();
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        var registry = new ReplicatedUpdateSourceRegistry(
            [new SynchronouslyBlockingRegistry(releasePrimary)]);

        try
        {
            _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => registry.LoadAsync(cancellation.Token).AsTask());
        }
        finally
        {
            releasePrimary.Set();
        }
    }

    /// <summary>Identical replicas retain primary precedence without synthesizing another snapshot.</summary>
    [Fact]
    public async Task SameRevisionAndDigestSelectPrimary()
    {
        UpdateSourceRegistrySnapshot primary = Snapshot(9, 'd');
        UpdateSourceRegistrySnapshot backup = Snapshot(9, 'd');
        var registry = new ReplicatedUpdateSourceRegistry(
            [new StubRegistry(Success(primary)), new StubRegistry(Success(backup))]);

        UpdateSourceRegistryLoadResult result = await registry.LoadAsync(
            TestContext.Current.CancellationToken);

        Assert.Same(primary, result.Snapshot);
        Assert.Equal<UpdateSourceRegistryReplicaObservation>(
            [new(1, UpdateSourceRegistryLoadIssue.None, 9, true), new(2, UpdateSourceRegistryLoadIssue.None, 9, false)],
            result.Replicas!);
    }

    /// <summary>Equal revisions with different exact bytes are an authority conflict.</summary>
    [Fact]
    public async Task SameRevisionDifferentDigestFailsClosed()
    {
        var registry = new ReplicatedUpdateSourceRegistry(
            [
                new StubRegistry(Success(Snapshot(9, 'd'))),
                new StubRegistry(Success(Snapshot(9, 'e'))),
            ]);

        UpdateSourceRegistryLoadResult result = await registry.LoadAsync(
            TestContext.Current.CancellationToken);

        Assert.Null(result.Snapshot);
        Assert.Equal(UpdateSourceRegistryLoadIssue.ReplicaConflict, result.Issue);
    }

    /// <summary>The runtime model rejects a Registry from another logical authority.</summary>
    [Fact]
    public void ForeignRegistryAuthorityCannotEnterTheRuntimeModel()
    {
        _ = Assert.Throws<ArgumentException>(() => new UpdateSourceRegistrySnapshot(
            "foreign-registry",
            10,
            new DateTimeOffset(2026, 8, 27, 0, 0, 0, TimeSpan.Zero),
            new UpdateCatalogPublicationAssertion("1.0.1", 1, new string('e', 64)),
            new string('e', 64),
            [new UpdateSourceRegistryEntry(
                Path.GetFullPath(Path.Combine("registry-tests", "10.json")),
                UpdateSourceRegistryEntryStatus.Latest)]));
    }

    /// <summary>Shared immutable publications retain their identity across both replica translations.</summary>
    [Fact]
    public async Task SharedPublicationPreservesSelectionObservations()
    {
        UpdateSourceRegistrySnapshot publication = Snapshot(9, 'd');
        var registry = new ReplicatedUpdateSourceRegistry(
            [new StubRegistry(Success(publication)), new StubRegistry(Success(publication))]);

        UpdateSourceRegistryLoadResult result = await registry.LoadAsync(TestContext.Current.CancellationToken);

        Assert.Same(publication, result.Snapshot);
        Assert.Equal(UpdateSourceRegistryLoadIssue.None, result.Issue);
        Assert.Equal<UpdateSourceRegistryReplicaObservation>(
            [new(1, UpdateSourceRegistryLoadIssue.None, 9, true), new(2, UpdateSourceRegistryLoadIssue.None, 9, true)],
            result.Replicas!);
    }

    /// <summary>A transport failure remains a typed unavailable observation while a valid backup wins.</summary>
    [Fact]
    public async Task ThrowingPrimaryAllowsValidBackup()
    {
        UpdateSourceRegistrySnapshot backup = Snapshot(4, 'c');
        var registry = new ReplicatedUpdateSourceRegistry(
            [new ThrowingRegistry(), new StubRegistry(Success(backup))]);

        UpdateSourceRegistryLoadResult result = await registry.LoadAsync(TestContext.Current.CancellationToken);

        Assert.Same(backup, result.Snapshot);
        Assert.Equal(UpdateSourceRegistryLoadIssue.None, result.Issue);
        Assert.Equal<UpdateSourceRegistryReplicaObservation>(
            [new(1, UpdateSourceRegistryLoadIssue.RegistryUnavailable, null, false), new(2, UpdateSourceRegistryLoadIssue.None, 4, true)],
            result.Replicas!);
    }

    private static UpdateSourceRegistrySnapshot Snapshot(long revision, char digestCharacter)
    {
        string catalogPath = Path.GetFullPath(Path.Combine("registry-tests", $"{revision}.json"));
        return new UpdateSourceRegistrySnapshot(
            UpdateSourceRegistrySnapshot.ProductionRegistryId,
            revision,
            new DateTimeOffset(2026, 8, 27, 0, 0, 0, TimeSpan.Zero),
            new UpdateCatalogPublicationAssertion("1.0.1", 1, new string(digestCharacter, 64)),
            new string(digestCharacter, 64),
            [new UpdateSourceRegistryEntry(catalogPath, UpdateSourceRegistryEntryStatus.Latest)]);
    }

    private static UpdateSourceRegistryLoadResult Success(UpdateSourceRegistrySnapshot snapshot)
    {
        return new(snapshot, UpdateSourceRegistryLoadIssue.None);
    }

    private sealed class StubRegistry(UpdateSourceRegistryLoadResult result) : IUpdateSourceRegistry
    {
        public ValueTask<UpdateSourceRegistryLoadResult> LoadAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(result);
        }
    }

    private sealed class ThrowingRegistry : IUpdateSourceRegistry
    {
        public ValueTask<UpdateSourceRegistryLoadResult> LoadAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new IOException("Registry transport failed.");
        }
    }

    private sealed class SynchronouslyBlockingRegistry(ManualResetEventSlim release)
        : IUpdateSourceRegistry
    {
        public ValueTask<UpdateSourceRegistryLoadResult> LoadAsync(
            CancellationToken cancellationToken)
        {
            release.Wait(CancellationToken.None);
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(new UpdateSourceRegistryLoadResult(
                null,
                UpdateSourceRegistryLoadIssue.RegistryUnavailable));
        }
    }
}
