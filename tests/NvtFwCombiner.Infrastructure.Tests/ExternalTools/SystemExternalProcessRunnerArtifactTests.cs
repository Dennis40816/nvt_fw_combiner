// Copyright (c) 2026. All rights reserved.

using System.IO.Pipes;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.ExternalTools;

/// <summary>Artifact custody follows actual OS exit even after bounded cancellation returns.</summary>
public sealed class SystemExternalProcessRunnerArtifactTests
{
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
            await pipe.WaitForConnectionAsync(TestContext.Current.CancellationToken);
            byte[] ready = new byte[1];
            await pipe.ReadExactlyAsync(ready, TestContext.Current.CancellationToken);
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
            command.TakeLaunchCustody()?.Dispose();
            await released.Task.WaitAsync(TestContext.Current.CancellationToken);
        }
    }
}
