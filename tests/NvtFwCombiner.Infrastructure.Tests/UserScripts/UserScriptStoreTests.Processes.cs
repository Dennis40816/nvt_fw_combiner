// Copyright (c) 2026. All rights reserved.

using System.Globalization;
using System.IO.Pipes;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Infrastructure.UserScripts;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.UserScripts;

/// <summary>Real interprocess lock evidence using the existing test executable and shared process runner.</summary>
public sealed partial class UserScriptStoreTests
{
    private const string WriterFolderKey = "NFC_SCRIPT_STORE_TEST_FOLDER";
    private const string WriterPipeKey = "NFC_SCRIPT_STORE_TEST_PIPE";
    private const string WriterOffsetKey = "NFC_SCRIPT_STORE_TEST_OFFSET";

    /// <summary>Two real processes released from a pipe barrier preserve all exact-hash updates.</summary>
    [Fact]
    public async Task ConcurrentProcessesLoseNoApprovals()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-script-processes");
        string executable = Path.Combine(AppContext.BaseDirectory,
            OperatingSystem.IsWindows() ? "NvtFwCombiner.Infrastructure.Tests.exe" : "NvtFwCombiner.Infrastructure.Tests");
        Assert.True(File.Exists(executable), "The xUnit test apphost is required for cross-process approval evidence.");
        string firstPipe = "nfc-script-first-" + Guid.NewGuid().ToString("N");
        string secondPipe = "nfc-script-second-" + Guid.NewGuid().ToString("N");
        using NamedPipeServerStream first = CreateWriterPipe(firstPipe);
        using NamedPipeServerStream second = CreateWriterPipe(secondPipe);
        using CancellationTokenSource watchdog = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        watchdog.CancelAfter(TimeSpan.FromMinutes(5)); // Hang watchdog only, never a performance assertion.
        SystemExternalProcessRunner runner = new(ExternalProcessRunnerSeams.Production with { Capacity = new ExternalProcessCapacity(2) });
        Task<ExternalProcessResult>[] children =
        [
            runner.RunAsync(WriterCommand(executable, workspace, firstPipe, 0), watchdog.Token).AsTask(),
            runner.RunAsync(WriterCommand(executable, workspace, secondPipe, 32), watchdog.Token).AsTask(),
        ];

        ExternalProcessResult[] completed;
        try
        {
            await Task.WhenAll(AwaitWriterReadyAsync(first, watchdog.Token), AwaitWriterReadyAsync(second, watchdog.Token));
            await first.WriteAsync(new ReadOnlyMemory<byte>([1]), watchdog.Token);
            await second.WriteAsync(new ReadOnlyMemory<byte>([1]), watchdog.Token);
            completed = await Task.WhenAll(children);
        }
        finally
        {
            await watchdog.CancelAsync();
            try
            {
                _ = await Task.WhenAll(children);
            }
            catch (OperationCanceledException) when (watchdog.IsCancellationRequested)
            {
                // The shared runner owns termination and cleanup of a failed/hung child.
            }
        }

        UserScriptApprovalStore reader = new(workspace.PathFor("user"), TimeProvider.System);
        UserScriptApprovalResult[] approvals = await Task.WhenAll(Enumerable.Range(0, 64).Select(index =>
            reader.ReadApprovalAsync(index.ToString("x64", CultureInfo.InvariantCulture), TestContext.Current.CancellationToken).AsTask()));

        Assert.All(completed, result => Assert.Equal(0, result.ExitCode));
        Assert.All(completed, result => Assert.False(result.TimedOut));
        Assert.All(completed, result => Assert.Equal(ExternalProcessCleanup.Complete, result.Cleanup));
        Assert.All(approvals, result => Assert.Equal(new UserScriptApprovalResult(true), result));
    }

    /// <summary>Child-only entry point selected by xUnit's method filter; uses no interpreter or nested build.</summary>
    [Fact]
    public async Task ApprovalWriterProcessEntry()
    {
        string? folder = Environment.GetEnvironmentVariable(WriterFolderKey);
        if (folder is null)
        {
            return;
        }

        string pipe = Environment.GetEnvironmentVariable(WriterPipeKey) ?? throw new InvalidOperationException("Missing writer barrier.");
        int offset = int.Parse(Environment.GetEnvironmentVariable(WriterOffsetKey) ??
            throw new InvalidOperationException("Missing writer offset."), CultureInfo.InvariantCulture);
        using NamedPipeClientStream barrier = new(".", pipe, PipeDirection.InOut, PipeOptions.Asynchronous);
        await barrier.ConnectAsync(TestContext.Current.CancellationToken);
        await barrier.WriteAsync(new ReadOnlyMemory<byte>([1]), TestContext.Current.CancellationToken);
        byte[] signal = new byte[1];
        await barrier.ReadExactlyAsync(signal, TestContext.Current.CancellationToken);
        UserScriptApprovalStore store = new(folder, TimeProvider.System);

        foreach (int index in Enumerable.Range(offset, 32))
        {
            UserScriptApprovalResult result = await store.SetApprovalAsync(index.ToString("x64", CultureInfo.InvariantCulture),
                true, TestContext.Current.CancellationToken);
            Assert.Equal(new UserScriptApprovalResult(true), result);
        }
    }

    private static NamedPipeServerStream CreateWriterPipe(string pipe)
    {
        return new(pipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
    }

    private static async Task AwaitWriterReadyAsync(NamedPipeServerStream pipe, CancellationToken cancellationToken)
    {
        await pipe.WaitForConnectionAsync(cancellationToken);
        byte[] signal = new byte[1];
        await pipe.ReadExactlyAsync(signal, cancellationToken);
    }

    private static ExternalProcessStartInfo WriterCommand(string executable, TempWorkspace workspace, string pipe, int offset)
    {
        Dictionary<string, string> environment = new(StringComparer.OrdinalIgnoreCase);
        string[] inheritedKeys = ["SystemRoot", "DOTNET_ROOT", "DOTNET_ROOT_X64", "DOTNET_ROOT_X86", "TEMP", "TMP", "TMPDIR", "NFC_TEST_AREA_ROOT"];
        foreach (string key in inheritedKeys)
        {
            if (Environment.GetEnvironmentVariable(key) is { } value)
            {
                environment.Add(key, value);
            }
        }

        environment.Add(WriterFolderKey, workspace.PathFor("user"));
        environment.Add(WriterPipeKey, pipe);
        environment.Add(WriterOffsetKey, offset.ToString(CultureInfo.InvariantCulture));
        return new(executable, AppContext.BaseDirectory,
            ["-method", "NvtFwCombiner.Infrastructure.Tests.UserScripts.UserScriptStoreTests.ApprovalWriterProcessEntry", "-noLogo"],
            TimeSpan.FromMinutes(5), environment);
    }
}
