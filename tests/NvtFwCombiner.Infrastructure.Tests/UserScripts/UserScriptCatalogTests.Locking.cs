// Copyright (c) 2026. All rights reserved.

using System.IO.Pipes;
using NvtFwCombiner.Application.Tests.VersionManagement;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.UserScripts;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Library and settings writers share folder custody across instances and processes.</summary>
public sealed partial class UserScriptCatalogTests
{
    /// <summary>Each surviving write waits on the shared lock and persists only after custody is released.</summary>
    [Theory]
    [InlineData("library")]
    [InlineData("globals")]
    [InlineData("interpreters")]
    public async Task ContendedFolderLockDefersWritesUntilReleased(string route)
    {
        ArgumentNullException.ThrowIfNull(route);
        using ScriptCatalogFixture fixture = new();
        UserScriptCatalogSnapshot before = await fixture.SeedAsync(1);
        ManualTimeProvider clock = new();
        UserScriptCatalog catalog = fixture.CreateCatalog(timeProvider: clock);
        Task<UserScriptStoreFailure?> pending;
        using (FileStream held = new(fixture.Workspace.PathFor("user/.user-scripts.lock"),
            FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            pending = WriteLockRouteAsync(route, fixture, catalog, before.Revision, TestContext.Current.CancellationToken);
            await AssertFolderWriteWaitingAsync(pending, clock, TestContext.Current.CancellationToken);
        }

        clock.Advance(TimeSpan.FromMilliseconds(10));
        Assert.Null(await pending);
        UserScriptCatalogSnapshot after = await fixture.ReadAsync();
        Assert.Equal(before.Revision + 1, after.Revision);
        await AssertLockRoutePersistedAsync(route, fixture, before, after);
    }

    /// <summary>Cancellation during actual lock contention preserves every existing document and version.</summary>
    [Theory]
    [InlineData("library")]
    [InlineData("globals")]
    [InlineData("interpreters")]
    public async Task CancellationWhileFolderLockIsHeldDoesNotPersistWrites(string route)
    {
        ArgumentNullException.ThrowIfNull(route);
        using ScriptCatalogFixture fixture = new();
        UserScriptCatalogSnapshot before = await fixture.SeedAsync(1);
        byte[] globals = await ScriptCatalogFixture.ReadBytesAsync(fixture.Workspace.PathFor("user/script-globals.json"));
        byte[] revision = await ScriptCatalogFixture.ReadBytesAsync(fixture.Workspace.PathFor("user/script-revision.json"));
        ManualTimeProvider clock = new();
        UserScriptCatalog catalog = fixture.CreateCatalog(timeProvider: clock);
        using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using (FileStream held = new(fixture.Workspace.PathFor("user/.user-scripts.lock"),
            FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            Task<UserScriptStoreFailure?> pending = WriteLockRouteAsync(route, fixture, catalog, before.Revision, cancellation.Token);
            await AssertFolderWriteWaitingAsync(pending, clock, TestContext.Current.CancellationToken);
            await cancellation.CancelAsync();
            if (route == "library")
            {
                _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
            }
            else
            {
                Assert.Equal(UserScriptStoreFailure.Unavailable, await pending);
            }
        }

        AssertUnchanged(before, await fixture.ReadAsync());
        Assert.Equal(globals, await ScriptCatalogFixture.ReadBytesAsync(fixture.Workspace.PathFor("user/script-globals.json")));
        Assert.Equal(revision, await ScriptCatalogFixture.ReadBytesAsync(fixture.Workspace.PathFor("user/script-revision.json")));
        Assert.False(File.Exists(fixture.Workspace.PathFor("user/script-interpreters.json")));
        Assert.Empty(Directory.EnumerateFiles(fixture.Workspace.PathFor("user"), "*.tmp", SearchOption.AllDirectories));
    }

    /// <summary>Overlapping settings owners retain the first commit and reject the waiting stale edit.</summary>
    [Fact]
    public async Task ConcurrentSettingsInstancesSerializeAndRejectStaleEdit()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptCatalogSnapshot before = await fixture.SeedAsync(1);
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        UserScriptCatalog first = fixture.CreateCatalog(beforeReplace: async token =>
        {
            entered.SetResult();
            await release.Task.WaitAsync(token);
        });
        ManualTimeProvider clock = new();
        UserScriptCatalog second = fixture.CreateCatalog(timeProvider: clock);
        Task<UserScriptCatalogResult> writer = first.SaveGlobalsAsync(new([], before.Revision), TestContext.Current.CancellationToken).AsTask();
        Task<UserScriptStoreFailure?>? pending = null;
        try
        {
            await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
            pending = WriteLockRouteAsync("interpreters", fixture, second, before.Revision, TestContext.Current.CancellationToken);
            await AssertFolderWriteWaitingAsync(pending, clock, TestContext.Current.CancellationToken);
        }
        finally
        {
            release.SetResult();
            _ = Assert.IsType<UserScriptCatalogResult.Ready>(await writer);
            clock.Advance(TimeSpan.FromMilliseconds(10));
        }

        Assert.Equal(UserScriptStoreFailure.StaleRevision, await Assert.IsType<Task<UserScriptStoreFailure?>>(pending, exactMatch: false));
        UserScriptCatalogSnapshot after = await fixture.ReadAsync();
        Assert.Equal(before.Revision + 1, after.Revision);
        Assert.Empty(after.Globals);
        Assert.Equal<UserScriptCatalogEntry>(before.Entries, after.Entries);
        Assert.False(File.Exists(fixture.Workspace.PathFor("user/script-interpreters.json")));
    }

    /// <summary>A child holds custody through atomic settings promotion while each parent writer waits.</summary>
    [Theory]
    [InlineData("library")]
    [InlineData("globals")]
    [InlineData("interpreters")]
    public async Task AnotherProcessHoldsFolderLockThroughSettingsCommit(string route)
    {
        ArgumentNullException.ThrowIfNull(route);
        using ScriptCatalogFixture fixture = new();
        UserScriptCatalogSnapshot before = await fixture.SeedAsync(1);
        byte[] globals = await ScriptCatalogFixture.ReadBytesAsync(fixture.Workspace.PathFor("user/script-globals.json"));
        string pipeName = "nfc-catalog-lock-" + Guid.NewGuid().ToString("N");
        using NamedPipeServerStream pipe = new(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        using CancellationTokenSource watchdog = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        watchdog.CancelAfter(TimeSpan.FromMinutes(5)); // Hang watchdog only; no elapsed-time assertion.
        ManualTimeProvider clock = new();
        UserScriptCatalog catalog = fixture.CreateCatalog(timeProvider: clock);
        SystemExternalProcessRunner runner = new();
        Task<ExternalProcessResult> child = runner.RunAsync(CatalogChildCommand(fixture, pipeName), watchdog.Token).AsTask();
        try
        {
            await pipe.WaitForConnectionAsync(watchdog.Token);
            byte[] signal = new byte[1];
            await pipe.ReadExactlyAsync(signal, watchdog.Token);
            Task<UserScriptStoreFailure?> pending = WriteLockRouteAsync(route, fixture, catalog, before.Revision, watchdog.Token);
            await AssertFolderWriteWaitingAsync(pending, clock, watchdog.Token);
            Assert.Equal(globals, await ScriptCatalogFixture.ReadBytesAsync(fixture.Workspace.PathFor("user/script-globals.json")));
            await pipe.WriteAsync(new ReadOnlyMemory<byte>([1]), watchdog.Token);
            ExternalProcessResult completed = await child;
            Assert.Equal(0, completed.ExitCode);
            Assert.False(completed.TimedOut);
            Assert.Equal(ExternalProcessCleanup.Complete, completed.Cleanup);
            clock.Advance(TimeSpan.FromMilliseconds(10));
            UserScriptStoreFailure? failure = await pending;
            Assert.Equal(route == "library" ? null : UserScriptStoreFailure.StaleRevision, failure);
        }
        finally
        {
            await CancelCatalogChildAsync(watchdog, child);
        }

        UserScriptCatalogSnapshot after = await fixture.ReadAsync();
        Assert.Equal(before.Revision + (route == "library" ? 2 : 1), after.Revision);
        Assert.Empty(after.Globals);
        Assert.False(File.Exists(fixture.Workspace.PathFor("user/script-interpreters.json")));
        Assert.Equal<UserScriptCatalogEntry>(before.Entries, after.Entries.Where(entry => entry.Script.Name != "new.py"));
        if (route == "library")
        {
            await AssertLockRoutePersistedAsync(route, fixture, before, after);
        }
    }

    private static async Task AssertFolderWriteWaitingAsync(Task pending, ManualTimeProvider clock, CancellationToken cancellationToken)
    {
        Task waiting = clock.WaitForActiveTimerCountAsync(1);
        Assert.Same(waiting, await Task.WhenAny(waiting, pending).WaitAsync(cancellationToken));
        Assert.False(pending.IsCompleted);
    }

    private static async Task<UserScriptStoreFailure?> WriteLockRouteAsync(string route, ScriptCatalogFixture fixture,
        UserScriptCatalog catalog, long revision, CancellationToken cancellationToken)
    {
        switch (route)
        {
            case "library":
                string source = fixture.Workspace.Write("new.py", [9, 8]);
                return (await catalog.ImportAsync("new.py", source, cancellationToken)).Failure;
            case "globals":
                return (await catalog.SaveGlobalsAsync(new([], revision), cancellationToken)) is UserScriptCatalogResult.Refused refused
                    ? refused.Failure : null;
            case "interpreters":
                return (await catalog.SaveInterpreterSettingsAsync(new(new(), revision), cancellationToken)) is
                    UserScriptInterpreterSettingsResult.Refused refusedSettings ? refusedSettings.Failure : null;
            default:
                throw new ArgumentOutOfRangeException(nameof(route));
        }
    }

    private static async Task AssertLockRoutePersistedAsync(string route, ScriptCatalogFixture fixture,
        UserScriptCatalogSnapshot before, UserScriptCatalogSnapshot after)
    {
        switch (route)
        {
            case "library":
                UserScriptCatalogEntry imported = Assert.Single(after.Entries, entry => entry.Script.Name == "new.py");
                UserScriptLibraryResult read = await fixture.Catalog.ReadAsync(imported.Script, TestContext.Current.CancellationToken);
                Assert.Null(read.Failure);
                Assert.Equal<byte>([9, 8], read.Bytes.ToArray());
                Assert.Equal(before.Entries.Length + 1, after.Entries.Length);
                break;
            case "globals":
                Assert.Empty(after.Globals);
                Assert.Equal<UserScriptCatalogEntry>(before.Entries, after.Entries);
                break;
            case "interpreters":
                UserScriptInterpreterSettingsResult.Ready settings = Assert.IsType<UserScriptInterpreterSettingsResult.Ready>(
                    await fixture.Catalog.ReadInterpreterSettingsAsync(TestContext.Current.CancellationToken));
                Assert.Equal(new UserScriptInterpreterSettings(), settings.Settings);
                Assert.Equal(after.Revision, settings.Revision);
                Assert.True(File.Exists(fixture.Workspace.PathFor("user/script-interpreters.json")));
                Assert.Equal<UserScriptGlobalEntry>(before.Globals, after.Globals);
                Assert.Equal<UserScriptCatalogEntry>(before.Entries, after.Entries);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(route));
        }
    }
}
