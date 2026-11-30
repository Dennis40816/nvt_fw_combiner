// Copyright (c) 2026. All rights reserved.

using System.Text;
using NvtFwCombiner.Application.Tests.VersionManagement;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.UserScripts;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Strict approval parsing, exact-hash lifecycle and concurrent updates.</summary>
public sealed partial class UserScriptStoreTests
{
    /// <summary>Exclusive file custody defers a writer until release, with manual-clock retry.</summary>
    [Fact]
    public async Task ContendedApprovalLockWaitsUntilReleased()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-store");
        string lockPath = workspace.Write("user/.user-scripts.lock", []);
        ManualTimeProvider clock = new();
        UserScriptApprovalStore store = new(workspace.PathFor("user"), clock);
        Task<UserScriptApprovalResult> pending;
        using (FileStream heldLock = new(lockPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            pending = store.SetApprovalAsync(Hash('a'), true, TestContext.Current.CancellationToken).AsTask();
            await clock.WaitForActiveTimerCountAsync(1).WaitAsync(TestContext.Current.CancellationToken);
            Assert.False(pending.IsCompleted);
        }

        clock.Advance(TimeSpan.FromMilliseconds(10));
        UserScriptApprovalResult result = await pending;

        Assert.Equal(new UserScriptApprovalResult(true), result);
    }

    /// <summary>Cancellation while awaiting another process's lock cannot create an approval file.</summary>
    [Fact]
    public async Task CancellationWhileLockIsHeldDoesNotPersistApproval()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-store");
        string lockPath = workspace.Write("user/.user-scripts.lock", []);
        using FileStream heldLock = new(lockPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        using CancellationTokenSource cancellation = new();
        ManualTimeProvider clock = new();
        UserScriptApprovalStore store = new(workspace.PathFor("user"), clock);
        Task<UserScriptApprovalResult> pending = store.SetApprovalAsync(Hash('a'), true, cancellation.Token).AsTask();
        await clock.WaitForActiveTimerCountAsync(1).WaitAsync(TestContext.Current.CancellationToken);

        cancellation.Cancel();

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        Assert.False(File.Exists(workspace.PathFor("user/script-approvals.json")));
    }

    /// <summary>An unavailable user-folder destination is typed and cannot report a persisted approval.</summary>
    [Fact]
    public async Task UnavailableApprovalDestinationFailsClosed()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-store");
        _ = workspace.Write("user", [1]);
        UserScriptApprovalStore store = new(workspace.PathFor("user"), TimeProvider.System);

        UserScriptApprovalResult result = await store.SetApprovalAsync(Hash('a'), true, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.Unavailable, result.Failure);
        Assert.False(result.Approved);
    }

    /// <summary>Approvals persist across instances and revocation removes only the exact hash.</summary>
    [Fact]
    public async Task ApprovalAndRevocationPersistExactHashes()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-store");
        UserScriptApprovalStore store = new(workspace.PathFor("user"), TimeProvider.System);
        UserScriptApprovalStore reader = new(workspace.PathFor("user"), TimeProvider.System);

        Assert.False(await reader.IsApprovedAsync(Hash('a'), TestContext.Current.CancellationToken));
        await store.ApproveAsync(Hash('A'), TestContext.Current.CancellationToken);
        await store.ApproveAsync(Hash('b'), TestContext.Current.CancellationToken);
        Assert.True(await reader.IsApprovedAsync(Hash('a'), TestContext.Current.CancellationToken));
        Assert.False(await reader.IsApprovedAsync(Hash('c'), TestContext.Current.CancellationToken));
        UserScriptApprovalResult removed = await store.SetApprovalAsync(Hash('a'), false, TestContext.Current.CancellationToken);

        Assert.Null(removed.Failure);
        Assert.False(removed.Approved);
        Assert.False(await reader.IsApprovedAsync(Hash('a'), TestContext.Current.CancellationToken));
        Assert.True(await reader.IsApprovedAsync(Hash('b'), TestContext.Current.CancellationToken));
        Assert.Empty(Directory.EnumerateFiles(workspace.PathFor("user"), "*.tmp"));
    }

    /// <summary>Malformed documents always mean not approved and are preserved on attempted writes.</summary>
    [Theory]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{\"schemaVersion\":1,\"approvedSha256\":[],\"unknown\":true}")]
    [InlineData("{\"schemaVersion\":1,\"schemaVersion\":1,\"approvedSha256\":[]}")]
    [InlineData("{\"schemaVersion\":1,\"approvedSha256\":[],\"approvedSha256\":[]}")]
    [InlineData("{\"schemaVersion\":\"1\",\"approvedSha256\":[]}")]
    [InlineData("{\"schemaVersion\":2,\"approvedSha256\":[]}")]
    [InlineData("{\"schemaVersion\":1,\"approvedSha256\":null}")]
    [InlineData("{\"schemaVersion\":null,\"approvedSha256\":[]}")]
    [InlineData("{\"schemaVersion\":1,\"approvedSha256\":{}}")]
    [InlineData("{\"schemaVersion\":1,\"approvedSha256\":\"hash\"}")]
    [InlineData("{\"schemaVersion\":1,\"approvedSha256\":[123]}")]
    [InlineData("{\"schemaVersion\":1,\"approvedSha256\":[null]}")]
    [InlineData("{\"schemaVersion\":1,\"approvedSha256\":[\"bad\"]}")]
    [InlineData("{\"approvedSha256\":[]}")]
    [InlineData("{\"schemaVersion\":1}")]
    public async Task CorruptApprovalFileFailsClosedAndIsNotReplaced(string json)
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-store");
        WriteApprovals(workspace, json);
        UserScriptApprovalStore store = new(workspace.PathFor("user"), TimeProvider.System);

        UserScriptApprovalResult read = await store.ReadApprovalAsync(Hash('a'), TestContext.Current.CancellationToken);
        UserScriptApprovalResult write = await store.SetApprovalAsync(Hash('a'), true, TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.InvalidApprovalDocument, read.Failure);
        Assert.False(read.Approved);
        Assert.False(await store.IsApprovedAsync(Hash('a'), TestContext.Current.CancellationToken));
        Assert.Equal(UserScriptStoreFailure.InvalidApprovalDocument, write.Failure);
        Assert.False(write.Approved);
        Assert.Equal(Encoding.UTF8.GetBytes(json), await ReadBytesAsync(workspace.PathFor("user/script-approvals.json")));
    }

    /// <summary>Duplicate array approvals are refused even when each entry is a valid hash.</summary>
    [Fact]
    public async Task DuplicateApprovalHashesAreRefused()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-store");
        WriteApprovals(workspace, ApprovalJson(Hash('a'), Hash('a')));
        UserScriptApprovalStore store = new(workspace.PathFor("user"), TimeProvider.System);

        UserScriptApprovalResult result = await store.ReadApprovalAsync(Hash('a'), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.InvalidApprovalDocument, result.Failure);
        Assert.False(result.Approved);
    }

    /// <summary>The original void port exposes a typed persistence exception instead of pretending approval succeeded.</summary>
    [Fact]
    public async Task LegacyApprovalWriteReportsTypedFailure()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-store");
        WriteApprovals(workspace, "{}");
        UserScriptApprovalStore store = new(workspace.PathFor("user"), TimeProvider.System);

        UserScriptApprovalPersistenceException failure = await Assert.ThrowsAsync<UserScriptApprovalPersistenceException>(() =>
            store.ApproveAsync(Hash('a'), TestContext.Current.CancellationToken).AsTask());

        Assert.Equal(UserScriptStoreFailure.InvalidApprovalDocument, failure.Failure);
        Assert.False(await store.IsApprovedAsync(Hash('a'), TestContext.Current.CancellationToken));
    }

    /// <summary>Persisted hashes must use the canonical lowercase form.</summary>
    [Fact]
    public async Task NonCanonicalPersistedHashIsRefused()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-store");
        WriteApprovals(workspace, ApprovalJson(Hash('A')));
        UserScriptApprovalStore store = new(workspace.PathFor("user"), TimeProvider.System);

        UserScriptApprovalResult result = await store.ReadApprovalAsync(Hash('a'), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.InvalidApprovalDocument, result.Failure);
        Assert.False(result.Approved);
    }

    /// <summary>Oversized approval data cannot grant approval.</summary>
    [Fact]
    public async Task OversizedApprovalFileIsRefused()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-store");
        _ = workspace.Write("user/script-approvals.json", new byte[UserScriptStorageLimits.MaximumApprovalBytes + 1]);
        UserScriptApprovalStore store = new(workspace.PathFor("user"), TimeProvider.System);

        UserScriptApprovalResult result = await store.ReadApprovalAsync(Hash('a'), TestContext.Current.CancellationToken);

        Assert.Equal(UserScriptStoreFailure.TooLarge, result.Failure);
        Assert.False(result.Approved);
    }

    /// <summary>Independent instances racing through a shared file lock preserve every addition.</summary>
    [Fact]
    public async Task ConcurrentStoreInstancesLoseNoApprovals()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-store");
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<UserScriptApprovalResult>[] writers = [.. Enumerable.Range(0, 32).Select(index => Task.Run(async () =>
        {
            await release.Task.WaitAsync(TestContext.Current.CancellationToken);
            UserScriptApprovalStore store = new(workspace.PathFor("user"), TimeProvider.System);
            return await store.SetApprovalAsync(index.ToString("x64", System.Globalization.CultureInfo.InvariantCulture), true,
                TestContext.Current.CancellationToken);
        }, TestContext.Current.CancellationToken))];

        release.SetResult();
        UserScriptApprovalResult[] results = await Task.WhenAll(writers);
        UserScriptApprovalStore reader = new(workspace.PathFor("user"), TimeProvider.System);
        UserScriptApprovalResult[] persisted = await Task.WhenAll(Enumerable.Range(0, 32).Select(index =>
            reader.ReadApprovalAsync(index.ToString("x64", System.Globalization.CultureInfo.InvariantCulture),
                TestContext.Current.CancellationToken).AsTask()));

        Assert.All(results, result => Assert.Equal(new UserScriptApprovalResult(true), result));
        Assert.All(persisted, result => Assert.Equal(new UserScriptApprovalResult(true), result));
    }
}
