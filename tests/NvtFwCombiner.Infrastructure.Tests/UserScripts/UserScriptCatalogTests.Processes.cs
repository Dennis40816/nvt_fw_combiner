// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.IO.Pipes;
using Nvt.Core.Processes;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.UserScripts;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Real process boundaries exercise the shared revision and abrupt interruption before atomic promotion.</summary>
public sealed partial class UserScriptCatalogTests
{
    private const string CatalogFolderKey = "NFC_CATALOG_TEST_FOLDER";
    private const string CatalogPipeKey = "NFC_CATALOG_TEST_PIPE";

    /// <summary>A completed write in another process invalidates the parent's old catalog revision.</summary>
    [Fact]
    public async Task AnotherProcessInvalidatesParentRevision()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptCatalogSnapshot before = await fixture.SeedAsync(2);
        SystemExternalProcessRunner runner = new();
        ExternalProcessStartInfo command = CatalogChildCommand(fixture, null);

        ExternalProcessResult child = await runner.RunAsync(command, TestContext.Current.CancellationToken);
        UserScriptCatalogResult result = await fixture.Catalog.SaveGlobalsAsync(new(before.Globals, before.Revision), TestContext.Current.CancellationToken);
        UserScriptCatalogSnapshot current = await fixture.ReadAsync();

        Assert.Equal(0, child.ExitCode);
        Assert.Equal(ExternalProcessCleanup.Complete, child.Cleanup);
        Assert.False(child.TimedOut);
        Assert.Empty(current.Globals);
        Assert.True(current.Revision > before.Revision);
        Assert.Equal(UserScriptStoreFailure.StaleRevision, Assert.IsType<UserScriptCatalogResult.Refused>(result).Failure);
    }

    /// <summary>Killing a process before staging preserves the old document and consumes its reserved revision.</summary>
    [Fact]
    public async Task ProcessDeathBeforeReplacePreservesGlobalsAndRevision()
    {
        using ScriptCatalogFixture fixture = new();
        UserScriptCatalogSnapshot before = await fixture.SeedAsync(2);
        byte[] original = await ScriptCatalogFixture.ReadBytesAsync(fixture.Workspace.PathFor("user/script-globals.json"));
        string pipeName = "nfc-catalog-crash-" + Guid.NewGuid().ToString("N");
        using NamedPipeServerStream pipe = new(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        using CancellationTokenSource watchdog = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        watchdog.CancelAfter(TimeSpan.FromMinutes(5)); // Hang watchdog, never an elapsed-time assertion.
        using CancellationTokenSource terminate = CancellationTokenSource.CreateLinkedTokenSource(watchdog.Token);
        SystemExternalProcessRunner runner = new();
        Task<ExternalProcessResult> child = runner.RunAsync(CatalogChildCommand(fixture, pipeName), terminate.Token).AsTask();

        try
        {
            await pipe.WaitForConnectionAsync(watchdog.Token);
            byte[] signal = new byte[1];
            await pipe.ReadExactlyAsync(signal, watchdog.Token);
            Assert.Empty(Directory.EnumerateFiles(fixture.Workspace.PathFor("user"), ".script-globals.json.*.tmp"));
        }
        finally
        {
            // The existing runner owns termination and process-tree cleanup.
            await CancelCatalogChildAsync(terminate, child);
        }

        UserScriptCatalogSnapshot restarted = Assert.IsType<UserScriptCatalogResult.Ready>(
            await fixture.CreateCatalog().ReadCatalogAsync([], watchdog.Token)).Snapshot;
        UserScriptCatalogResult stale = await fixture.Catalog.SaveGlobalsAsync(new([], before.Revision), watchdog.Token);

        Assert.Equal(original, await ScriptCatalogFixture.ReadBytesAsync(fixture.Workspace.PathFor("user/script-globals.json")));
        Assert.Equal<UserScriptGlobalEntry>(before.Globals, restarted.Globals);
        Assert.True(restarted.Revision > before.Revision);
        Assert.Equal(UserScriptStoreFailure.StaleRevision, Assert.IsType<UserScriptCatalogResult.Refused>(stale).Failure);
    }

    /// <summary>Child-only test entry uses the existing adapter and waits for release or termination before staging while the directory scope is held.</summary>
    [Fact]
    public async Task CatalogMutationProcessEntry()
    {
        string? folder = Environment.GetEnvironmentVariable(CatalogFolderKey);
        if (folder is null)
        {
            return;
        }

        string? pipeName = Environment.GetEnvironmentVariable(CatalogPipeKey);
        UserScriptCatalogSeams seams = new(TimeProvider.System, NoRulesAsync, NoInterpreterVersionAsync);
        if (pipeName is not null)
        {
            seams = seams with { BeforeGlobalsReplace = token => WaitForParentAsync(folder, pipeName, token) };
        }

        UserScriptCatalog catalog = new(folder, seams, new UserScriptInterpreterResolver(false, NoExecutable));
        UserScriptCatalogSnapshot before = await ScriptCatalogFixture.ReadAsync(catalog);
        UserScriptCatalogResult saved = await catalog.SaveGlobalsAsync(new([], before.Revision), TestContext.Current.CancellationToken);
        _ = Assert.IsType<UserScriptCatalogResult.Ready>(saved);
    }

    private static async ValueTask WaitForParentAsync(string folder, string pipeName, CancellationToken cancellationToken)
    {
        Assert.Empty(Directory.EnumerateFiles(folder, ".script-globals.json.*.tmp"));
        using NamedPipeClientStream barrier = new(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        await barrier.ConnectAsync(cancellationToken);
        await barrier.WriteAsync(new ReadOnlyMemory<byte>([1]), cancellationToken);
        byte[] signal = new byte[1];
        await barrier.ReadExactlyAsync(signal, cancellationToken);
        Assert.Equal(1, signal[0]);
    }

    private static async Task CancelCatalogChildAsync(CancellationTokenSource cancellation, Task<ExternalProcessResult> child)
    {
        await cancellation.CancelAsync();
        try
        {
            _ = await child;
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            // The shared runner has reclaimed the cancelled child before returning.
        }
    }

    private static ExternalProcessStartInfo CatalogChildCommand(ScriptCatalogFixture fixture, string? pipeName)
    {
        string executable = Path.Combine(AppContext.BaseDirectory,
            OperatingSystem.IsWindows() ? "NvtFwCombiner.Infrastructure.Tests.exe" : "NvtFwCombiner.Infrastructure.Tests");
        Assert.True(File.Exists(executable), "The test apphost is required for process-boundary evidence.");
        Dictionary<string, string> environment = new(StringComparer.OrdinalIgnoreCase);
        string[] inherited = ["SystemRoot", "DOTNET_ROOT", "DOTNET_ROOT_X64", "DOTNET_ROOT_X86", "TEMP", "TMP", "TMPDIR", "NFC_TEST_AREA_ROOT", "NFC_TESTDATA_ROOT"];
        foreach (string key in inherited)
        {
            if (Environment.GetEnvironmentVariable(key) is { } value)
            {
                environment.Add(key, value);
            }
        }

        environment.Add(CatalogFolderKey, fixture.Workspace.PathFor("user"));
        if (pipeName is not null)
        {
            environment.Add(CatalogPipeKey, pipeName);
        }

        return new(executable, AppContext.BaseDirectory,
            ["-method", "NvtFwCombiner.Infrastructure.Tests.UserScripts.UserScriptCatalogTests.CatalogMutationProcessEntry", "-noLogo"],
            TimeSpan.FromMinutes(5), environment);
    }

    /// <summary>Returns no rules after validating the script and observing cancellation.</summary>
    internal static ValueTask<ImmutableArray<UserScriptRule>> NoRulesAsync(UserScriptIdentity script, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(script);
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(ImmutableArray<UserScriptRule>.Empty);
    }

    private static ValueTask<string?> NoInterpreterVersionAsync(ResolvedUserScriptInterpreter interpreter, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(interpreter);
        cancellationToken.ThrowIfCancellationRequested();
        throw new InvalidOperationException("An absent interpreter must never be probed.");
    }

    private static string? NoExecutable(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return null;
    }
}
