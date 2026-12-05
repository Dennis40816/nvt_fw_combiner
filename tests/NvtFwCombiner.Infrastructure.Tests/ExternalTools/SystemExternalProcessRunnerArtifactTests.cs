// Copyright (c) 2026. All rights reserved.

using System.IO.Pipes;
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
            [], TimeSpan.FromMinutes(1))
        {
            LaunchCustody = lease.Transfer(),
        };
        SystemExternalProcessRunner runner = new();
        Task<ExternalProcessResult> execution = runner.RunAsync(command, TestContext.Current.CancellationToken).AsTask();
        ExternalProcessStartFailedException expected = await Assert.ThrowsAsync<ExternalProcessStartFailedException>(() => execution);
        using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        Task observation = ObserveReadinessAsync(pipe.WaitForConnectionAsync(stop.Token), execution, stop.Token);
        TaskCompletionSource released = new(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            Assert.True(observation.IsCompleted, "An already failed execution must not wait for an impossible connection.");
            ExternalProcessStartFailedException actual = await Assert.ThrowsAsync<ExternalProcessStartFailedException>(() => observation);
            Assert.Same(expected, actual);
            Task cleanup = ReleaseCustodyAsync(command, released.Task, stop.Token);
            Assert.True(cleanup.IsCompleted, "A refused launch has no invocation that could publish ResourcesReleased.");
            await cleanup;
            using FileStream writer = new(artifact, FileMode.Open, FileAccess.Write, FileShare.None);
        }
        finally
        {
            await stop.CancelAsync();
            command.TakeLaunchCustody()?.Dispose();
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
        TaskCompletionSource released = new(TaskCreationOptions.RunContinuationsAsynchronously);
        SystemExternalProcessRunner runner = new(ExternalProcessRunnerSeams.Production with
        {
            TerminateTree = _ => { },
            Observe = phase =>
            {
                if (phase == ExternalProcessRunnerPhase.ResourcesReleased)
                {
                    released.SetResult();
                }
            },
            Capacity = new ExternalProcessCapacity(1),
        });
        using StagedArtifactFileLease lease = new();
        Assert.True(await lease.ProtectAsync(artifact, new ReadOnlyMemory<byte>([1, 2, 3]), TestContext.Current.CancellationToken));
        string script = "$p=[System.IO.Pipes.NamedPipeClientStream]::new('.', '" + pipeName +
            "', [System.IO.Pipes.PipeDirection]::InOut); $p.Connect(); $p.WriteByte(1); [void]$p.ReadByte(); $p.Dispose()";
        ExternalProcessStartInfo command = new(
            Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"),
            workspace.Root, ["-NoLogo", "-NoProfile", "-NonInteractive", "-Command", script], TimeSpan.FromMinutes(1))
        {
            LaunchCustody = lease.Transfer(),
        };
        using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        Task<ExternalProcessResult> execution = runner.RunAsync(command, cancellation.Token).AsTask();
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
            await ReleaseCustodyAsync(command, released.Task, TestContext.Current.CancellationToken);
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

    private static async Task ReleaseCustodyAsync(
        ExternalProcessStartInfo command, Task released, CancellationToken cancellationToken)
    {
        IDisposable? unclaimed = command.TakeLaunchCustody();
        if (unclaimed is not null)
        {
            unclaimed.Dispose();
        }
        else
        {
            await released.WaitAsync(cancellationToken);
        }
    }
}
