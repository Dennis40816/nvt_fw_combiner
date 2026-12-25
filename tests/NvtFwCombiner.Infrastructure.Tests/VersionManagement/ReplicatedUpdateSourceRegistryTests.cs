using ReplicatedUpdateSourceRegistry = Nvt.Core.Launcher.Integration.ReplicatedUpdateSourceRegistry;
using UpdateSourceRegistryEntryStatus = Nvt.Core.Launcher.Integration.UpdateSourceRegistryEntryStatus;
using UpdateSourceRegistryEntry = Nvt.Core.Launcher.Integration.UpdateSourceRegistryEntry;
using UpdateCatalogPublicationAssertion = Nvt.Core.Launcher.Integration.UpdateCatalogPublicationAssertion;
using UpdateSourceRegistrySnapshot = Nvt.Core.Launcher.Integration.UpdateSourceRegistrySnapshot;
using UpdateSourceRegistryLoadIssue = Nvt.Core.Launcher.Integration.UpdateSourceRegistryLoadIssue;
using UpdateSourceRegistryLoadResult = Nvt.Core.Launcher.Integration.UpdateSourceRegistryLoadResult;
using UpdateSourceRegistryReplicaObservation = Nvt.Core.Launcher.Integration.UpdateSourceRegistryReplicaObservation;
using IUpdateSourceRegistry = Nvt.Core.Launcher.Integration.IUpdateSourceRegistry;
using NvtFwCombiner.Application.VersionManagement;

namespace NvtFwCombiner.Infrastructure.Tests.VersionManagement;

/// <summary>Locks deterministic fail-closed selection across Registry replicas.</summary>
public sealed class ReplicatedUpdateSourceRegistryTests
{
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

    /// <summary>The NFC wrapper forwards shared publications and ordered replica observations without translation.</summary>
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
            result.Replicas);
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
            result.Replicas);
    }

    private static UpdateSourceRegistrySnapshot Snapshot(long revision, char digestCharacter)
    {
        string catalogPath = Path.GetFullPath(Path.Combine("registry-tests", $"{revision}.json"));
        return UpdateSourceRegistrySnapshot.Create(VersionManagementCoreLimits.Value, NvtFwCombiner.Infrastructure.VersionManagement.CoreExperienceTranslation.Product,
            VersionManagementCoreLimits.ProductionRegistryId,
            revision,
            new DateTimeOffset(2026, 8, 27, 0, 0, 0, TimeSpan.Zero),
            UpdateCatalogPublicationAssertion.Create("1.0.1", 1, new string(digestCharacter, 64)),
            new string(digestCharacter, 64),
            [UpdateSourceRegistryEntry.Create(catalogPath, UpdateSourceRegistryEntryStatus.Latest)]);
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
