// Copyright (c) 2026. All rights reserved.

using System.IO.Pipes;
using Nvt.Core.Processes;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.ExternalTools;

/// <summary>Artifact custody follows actual OS exit even after bounded cancellation returns.</summary>
public sealed class SystemExternalProcessRunnerArtifactTests
{
    /// <summary>A failed launch is observed even though no child can ever connect to its pipe.</summary>
    [Fact]
    public async Task FailedInterpreterLaunchDoesNotWaitForPipeOrReleaseSignal()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-artifact-start-failure");
        using NamedPipeServerStream pipe = new("nfc-artifact-" + Guid.NewGuid().ToString("N"),
            PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        using StagedArtifactFileLease lease = new();
        string artifact = workspace.Write("script.py", [1, 2, 3]);
        Assert.True(await lease.ProtectAsync(artifact, new ReadOnlyMemory<byte>([1, 2, 3]), TestContext.Current.CancellationToken));
        ExternalProcessStartInfo command = new(workspace.PathFor("missing-interpreter.exe"), workspace.Root,
            [], TimeSpan.FromMinutes(1));
        SystemExternalProcessRunner runner = lease.BindToExit(new SystemExternalProcessRunner());
        Task<ExternalProcessResult> execution = runner.RunAsync(command, TestContext.Current.CancellationToken).AsTask();
        ExternalProcessStartFailedException expected = await Assert.ThrowsAsync<ExternalProcessStartFailedException>(() => execution);
        using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        Task observation = ObserveReadinessAsync(pipe.WaitForConnectionAsync(stop.Token), execution, stop.Token);
        try
        {
            Assert.True(observation.IsCompleted, "An already failed execution must not wait for an impossible connection.");
            ExternalProcessStartFailedException actual = await Assert.ThrowsAsync<ExternalProcessStartFailedException>(() => observation);
            Assert.Same(expected, actual);
            // A failed launch leaves the complete lease with the caller. No release signal can arrive.
            lease.Dispose();
            using FileStream writer = new(artifact, FileMode.Open, FileAccess.Write, FileShare.None);
        }
        finally
        {
            await stop.CancelAsync();
            _ = await Record.ExceptionAsync(() => observation);
        }
    }

    /// <summary>A live child keeps its artifacts protected after the runner detaches cancellation cleanup.</summary>
    [Fact]
    public async Task CancellationKeepsArtifactsLockedUntilActualChildExit()
    {
        using TempWorkspace workspace = TempWorkspace.Create("nfc-artifact-custody");
        string artifact = workspace.Write("script.py", [1, 2, 3]);
        string pipeName = "nfc-artifact-" + Guid.NewGuid().ToString("N");
        using NamedPipeServerStream pipe = new(pipeName, PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        bool started = false;
        TaskCompletionSource released = new(TaskCreationOptions.RunContinuationsAsynchronously);
        SystemExternalProcessRunner runner = new CoreProcessHooks()
        {
            TerminateTree = _ => { },
            Observe = phase =>
            {
                if (phase == "Started")
                {
                    started = true;
                }
                if (phase == "ResourcesReleased")
                {
                    released.SetResult();
                }
            },
            Capacity = new CoreProcessHooks.CapacityProbe(1),
        }.Create();
        using StagedArtifactFileLease lease = new();
        Assert.True(await lease.ProtectAsync(artifact, new ReadOnlyMemory<byte>([1, 2, 3]), TestContext.Current.CancellationToken));
        string script = "$p=[System.IO.Pipes.NamedPipeClientStream]::new('.', '" + pipeName +
            "', [System.IO.Pipes.PipeDirection]::InOut); $p.Connect(); $p.WriteByte(1); [void]$p.ReadByte(); $p.Dispose()";
        ExternalProcessStartInfo command = new(
            Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"),
            workspace.Root, ["-NoLogo", "-NoProfile", "-NonInteractive", "-Command", script], TimeSpan.FromMinutes(1));
        using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        Task<ExternalProcessResult> execution = lease.BindToExit(runner).RunAsync(command, cancellation.Token).AsTask();
        try
        {
            await ObserveReadinessAsync(pipe.WaitForConnectionAsync(TestContext.Current.CancellationToken),
                execution, TestContext.Current.CancellationToken);
            byte[] ready = new byte[1];
            await ObserveReadinessAsync(pipe.ReadExactlyAsync(ready, TestContext.Current.CancellationToken).AsTask(),
                execution, TestContext.Current.CancellationToken);
            Assert.Equal([1], ready);

            await cancellation.CancelAsync();
            _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => execution);

            lease.Dispose();
            Assert.False(released.Task.IsCompleted);
            _ = Assert.Throws<IOException>(() =>
            {
                using FileStream writer = new(artifact, FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
            });
            await pipe.WriteAsync(new ReadOnlyMemory<byte>([1]), TestContext.Current.CancellationToken);
            await released.Task.WaitAsync(TestContext.Current.CancellationToken);
            using FileStream afterExit = new(artifact, FileMode.Open, FileAccess.Write, FileShare.None);
        }
        finally
        {
            // Closing the pipe also releases the child if an assertion fails before the explicit signal.
            pipe.Dispose();
            await cancellation.CancelAsync();
            if (started)
            {
                await released.Task.WaitAsync(TestContext.Current.CancellationToken);
            }
        }
    }

    private static async Task ObserveReadinessAsync(
        Task readiness, Task<ExternalProcessResult> execution, CancellationToken cancellationToken)
    {
        _ = await Task.WhenAny(readiness, execution).WaitAsync(cancellationToken);
        if (execution.IsCompleted)
        {
            ExternalProcessResult result = await execution;
            Assert.Fail($"Interpreter exited before the handshake: exit {result.ExitCode}; stdout: {result.StandardOutput}; stderr: {result.StandardError}");
        }

        await readiness.WaitAsync(cancellationToken);
    }
}
