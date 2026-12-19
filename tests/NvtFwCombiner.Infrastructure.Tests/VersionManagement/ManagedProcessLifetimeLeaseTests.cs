using ManagedProcessLifetimeLease = Nvt.Core.Launcher.Transport.ManagedProcessLifetimeLease;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Nvt.Core.Processes;
using NvtFwCombiner.Infrastructure.VersionManagement;
using NvtFwCombiner.TestSupport;
using ManagedProcessLifetimeStatus = Nvt.Core.Launcher.Coordination.ManagedProcessLifetimeStatus;
using InheritedManagedProcessLifetimeOutcome = Nvt.Core.Launcher.Transport.InheritedManagedProcessLifetimeOutcome;
using ManagedProcessLifetimeKind = Nvt.Core.Launcher.Coordination.ManagedProcessLifetimeKind;
using IInheritedManagedProcessLifetimeCapture = Nvt.Core.Launcher.Transport.IInheritedManagedProcessLifetimeCapture;

namespace NvtFwCombiner.Infrastructure.Tests.VersionManagement;

/// <summary>Locks the inherited managed-tree lifetime authority and recovery boundary.</summary>
[Collection(nameof(ReadyProbeProcessSerialGroup))]
public sealed partial class ManagedProcessLifetimeLeaseTests
{
    private const string BehaviorEnvironment = "NVT_READY_PROBE_BEHAVIOR";

    /// <summary>Core advertises the exact installed NFC lifetime protocol and writer-derived job identity.</summary>
    [Theory]
    [InlineData(ManagedProcessLifetimeKind.Application, ".application-lifetime.v1.lock")]
    [InlineData(ManagedProcessLifetimeKind.Launcher, ".launcher-lifetime.v1.lock")]
    [InlineData(ManagedProcessLifetimeKind.Bootstrap, ".bootstrap-lifetime.v1.lock")]
    public void ProductLifetimeAdvertisementKeepsInstalledProtocol(ManagedProcessLifetimeKind kind, string suffix)
    {
        if (!OperatingSystem.IsWindows()) { return; }
        using var workspace = TempWorkspace.Create();
        string state = workspace.PathFor("state/version-manager.v1.json");
        using ManagedProcessLifetimeLease? lease = ManagedProcessLifetimeLease.TryAcquire(
            InheritedManagedProcessLifetime.Protocol, state, kind);
        Assert.NotNull(lease);
        var info = new ProcessStartInfo();
        lease.ApplyInheritedContext(info);
        Assert.Equal("v1", info.Environment["NVT_FW_COMBINER_PROCESS_LIFETIME_CONTEXT"]);
        Assert.Equal(lease.InheritedHandleValue.ToInt64().ToString(CultureInfo.InvariantCulture),
            info.Environment["NVT_FW_COMBINER_PROCESS_LIFETIME_HANDLE"]);
        Assert.Equal(state, info.Environment["NVT_FW_COMBINER_PROCESS_LIFETIME_STATE_PATH"]);
        Assert.Equal(kind.ToString(), info.Environment["NVT_FW_COMBINER_PROCESS_LIFETIME_KIND"]);
        string digest = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(Nvt.Core.Launcher.Persistence.FileSystemVersionManagerWriteLease.GetLockPath(state) + suffix)));
        string expectedJob = @"Local\NvtFwCombiner.ManagedTree." + digest[..32];
        string job = Assert.IsType<string>(info.Environment["NVT_FW_COMBINER_PROCESS_LIFETIME_JOB"]);
        if (kind == ManagedProcessLifetimeKind.Bootstrap)
        {
            Assert.StartsWith(expectedJob + ".Invocation.", job, StringComparison.Ordinal);
            Assert.True(Guid.TryParseExact(job[(expectedJob.Length + ".Invocation.".Length)..], "N", out _));
        }
        else { Assert.Equal(expectedJob, job); }
        Assert.True(File.Exists(state + suffix));
    }

    /// <summary>The OS-owned lifetime lease blocks overlap and releases authoritatively on exit.</summary>
    [Fact]
    public void ChildOwnedLifetimeLeaseTransitionsFromActiveToExited()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }
        using var workspace = TempWorkspace.Create();
        string statePath = workspace.PathFor("state/version-manager.v1.json");
        ManagedProcessLifetimeLease? lease = ManagedProcessLifetimeLease.TryAcquire(InheritedManagedProcessLifetime.Protocol, statePath, ManagedProcessLifetimeLease.ApplicationSuffix);

        Assert.NotNull(lease);
        Assert.Equal(
            ManagedProcessLifetimeStatus.Active,
            ManagedProcessLifetimeLease.GetStatus(InheritedManagedProcessLifetime.Protocol, statePath, ManagedProcessLifetimeLease.ApplicationSuffix));
        lease.Dispose();
        Assert.Equal(
            ManagedProcessLifetimeStatus.Exited,
            ManagedProcessLifetimeLease.GetStatus(InheritedManagedProcessLifetime.Protocol, statePath, ManagedProcessLifetimeLease.ApplicationSuffix));
    }

    /// <summary>Only total absence is unmanaged; every advertised partial or malformed context fails closed.</summary>
    [Theory]
    [InlineData(null, null, null, InheritedManagedProcessLifetimeOutcome.NotInherited)]
    [InlineData("v1", null, null, InheritedManagedProcessLifetimeOutcome.InvalidInheritedContext)]
    [InlineData(null, "owned-client", null, InheritedManagedProcessLifetimeOutcome.InvalidInheritedContext)]
    [InlineData(null, null, "job", InheritedManagedProcessLifetimeOutcome.InvalidInheritedContext)]
    [InlineData("", null, null, InheritedManagedProcessLifetimeOutcome.InvalidInheritedContext)]
    [InlineData("v1", "", "job", InheritedManagedProcessLifetimeOutcome.InvalidInheritedContext)]
    [InlineData("v1", "owned-client", "", InheritedManagedProcessLifetimeOutcome.InvalidInheritedContext)]
    [InlineData("bad", "owned-client", "job", InheritedManagedProcessLifetimeOutcome.InvalidInheritedContext)]
    [InlineData("v1", "owned-client", "job", InheritedManagedProcessLifetimeOutcome.InvalidInheritedContext)]
    public async Task InheritedLifetimeContextClassifiesAbsenceSeparatelyFromManagedLoss(
        string? context,
        string? handle,
        string? job,
        InheritedManagedProcessLifetimeOutcome expected)
    {
        using AnonymousPipeServerStream? pipe = handle == "owned-client"
            ? new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.Inheritable)
            : null;
        if (pipe is not null)
        {
            handle = DuplicateLifetimeClientHandle(pipe);
        }
        string? priorContext = Environment.GetEnvironmentVariable(InheritedManagedProcessLifetime.ContextEnvironment);
        string? priorHandle = Environment.GetEnvironmentVariable(InheritedManagedProcessLifetime.HandleEnvironment);
        string? priorJob = Environment.GetEnvironmentVariable(InheritedManagedProcessLifetime.JobEnvironment);
        string? priorStatePath = Environment.GetEnvironmentVariable(InheritedManagedProcessLifetime.StatePathEnvironment);
        string? priorKind = Environment.GetEnvironmentVariable(InheritedManagedProcessLifetime.KindEnvironment);
        try
        {
            Environment.SetEnvironmentVariable(InheritedManagedProcessLifetime.ContextEnvironment, context);
            Environment.SetEnvironmentVariable(InheritedManagedProcessLifetime.HandleEnvironment, handle);
            Environment.SetEnvironmentVariable(InheritedManagedProcessLifetime.JobEnvironment, job);
            Environment.SetEnvironmentVariable(InheritedManagedProcessLifetime.StatePathEnvironment, null);
            Environment.SetEnvironmentVariable(InheritedManagedProcessLifetime.KindEnvironment, null);
            using IInheritedManagedProcessLifetimeCapture capture = InheritedManagedProcessLifetime.Capture(
                Path.GetFullPath("managed-state.json"),
                ManagedProcessLifetimeKind.Application,
                managedContextAdvertised: false);
            Assert.Equal(expected, capture.Outcome);
            Assert.Null(Environment.GetEnvironmentVariable(InheritedManagedProcessLifetime.ContextEnvironment));
            Assert.Null(Environment.GetEnvironmentVariable(InheritedManagedProcessLifetime.HandleEnvironment));
            Assert.Null(Environment.GetEnvironmentVariable(InheritedManagedProcessLifetime.JobEnvironment));
            Assert.Null(Environment.GetEnvironmentVariable(InheritedManagedProcessLifetime.StatePathEnvironment));
            Assert.Null(Environment.GetEnvironmentVariable(InheritedManagedProcessLifetime.KindEnvironment));
            if (pipe is not null)
            {
                pipe.DisposeLocalCopyOfClientHandle();
                using var reader = new StreamReader(pipe);
                Assert.Null(await reader.ReadLineAsync(TestContext.Current.CancellationToken).AsTask()
                    .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable(InheritedManagedProcessLifetime.ContextEnvironment, priorContext);
            Environment.SetEnvironmentVariable(InheritedManagedProcessLifetime.HandleEnvironment, priorHandle);
            Environment.SetEnvironmentVariable(InheritedManagedProcessLifetime.JobEnvironment, priorJob);
            Environment.SetEnvironmentVariable(InheritedManagedProcessLifetime.StatePathEnvironment, priorStatePath);
            Environment.SetEnvironmentVariable(InheritedManagedProcessLifetime.KindEnvironment, priorKind);
        }
    }

    /// <summary>A managed invocation cannot downgrade missing lifetime authority to unmanaged startup.</summary>
    [Fact]
    public void ManagedInvocationWithoutLifetimeContextFailsClosed()
    {
        using IInheritedManagedProcessLifetimeCapture capture = InheritedManagedProcessLifetime.Capture(
            Path.GetFullPath("managed-state.json"),
            ManagedProcessLifetimeKind.Application,
            managedContextAdvertised: true);

        Assert.Equal(InheritedManagedProcessLifetimeOutcome.InvalidInheritedContext, capture.Outcome);
    }

    /// <summary>A real lifetime handle is owned and closed before companion metadata is rejected.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("invalid")]
    public async Task InheritedLifetimeClosesHandleWhenContextMetadataIsMissingOrInvalid(
        string? context)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }
        using var pipe = new AnonymousPipeServerStream(
            PipeDirection.In,
            HandleInheritability.Inheritable);
        string inheritedDuplicate = DuplicateLifetimeClientHandle(pipe);
        string? priorContext = Environment.GetEnvironmentVariable(InheritedManagedProcessLifetime.ContextEnvironment);
        string? priorHandle = Environment.GetEnvironmentVariable(InheritedManagedProcessLifetime.HandleEnvironment);
        string? priorJob = Environment.GetEnvironmentVariable(InheritedManagedProcessLifetime.JobEnvironment);
        string? priorStatePath = Environment.GetEnvironmentVariable(InheritedManagedProcessLifetime.StatePathEnvironment);
        string? priorKind = Environment.GetEnvironmentVariable(InheritedManagedProcessLifetime.KindEnvironment);
        try
        {
            Environment.SetEnvironmentVariable(InheritedManagedProcessLifetime.ContextEnvironment, context);
            Environment.SetEnvironmentVariable(InheritedManagedProcessLifetime.HandleEnvironment, inheritedDuplicate);
            Environment.SetEnvironmentVariable(InheritedManagedProcessLifetime.JobEnvironment, null);
            Environment.SetEnvironmentVariable(InheritedManagedProcessLifetime.StatePathEnvironment, null);
            Environment.SetEnvironmentVariable(InheritedManagedProcessLifetime.KindEnvironment, null);

            using IInheritedManagedProcessLifetimeCapture capture = InheritedManagedProcessLifetime.Capture(
                Path.GetFullPath("managed-state.json"),
                ManagedProcessLifetimeKind.Application,
                managedContextAdvertised: false);
            pipe.DisposeLocalCopyOfClientHandle();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(
                TestContext.Current.CancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(2));
            using var reader = new StreamReader(pipe);

            Assert.Equal(
                InheritedManagedProcessLifetimeOutcome.InvalidInheritedContext,
                capture.Outcome);
            Assert.Empty(await reader.ReadToEndAsync(timeout.Token));
            Assert.Null(Environment.GetEnvironmentVariable(InheritedManagedProcessLifetime.ContextEnvironment));
            Assert.Null(Environment.GetEnvironmentVariable(InheritedManagedProcessLifetime.HandleEnvironment));
            Assert.Null(Environment.GetEnvironmentVariable(InheritedManagedProcessLifetime.JobEnvironment));
            Assert.Null(Environment.GetEnvironmentVariable(InheritedManagedProcessLifetime.StatePathEnvironment));
            Assert.Null(Environment.GetEnvironmentVariable(InheritedManagedProcessLifetime.KindEnvironment));
        }
        finally
        {
            Environment.SetEnvironmentVariable(InheritedManagedProcessLifetime.ContextEnvironment, priorContext);
            Environment.SetEnvironmentVariable(InheritedManagedProcessLifetime.HandleEnvironment, priorHandle);
            Environment.SetEnvironmentVariable(InheritedManagedProcessLifetime.JobEnvironment, priorJob);
            Environment.SetEnvironmentVariable(InheritedManagedProcessLifetime.StatePathEnvironment, priorStatePath);
            Environment.SetEnvironmentVariable(InheritedManagedProcessLifetime.KindEnvironment, priorKind);
        }
    }

    /// <summary>A real READY-advertised process with no lifetime authority exits before opening the channel.</summary>
    [Fact]
    public async Task ReadyAdvertisedProcessWithoutLifetimeExitsFailClosed()
    {
        using var workspace = TempWorkspace.Create();
        string probe = Path.Combine(AppContext.BaseDirectory, "ready-probe", "NvtFwCombiner.ReadyProbe.exe");
        var startInfo = new ProcessStartInfo
        {
            FileName = probe,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add("--state-path");
        startInfo.ArgumentList.Add(workspace.PathFor("state/version-manager.v1.json"));
        startInfo.Environment[AnonymousPipeManagedApplicationProcess.ExpectedVersionEnvironment] = "0.10.6";
        using Process process = Process.Start(startInfo) ?? throw new InvalidOperationException("Probe did not start.");

        await process.WaitForExitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(24, process.ExitCode);
    }

    /// <summary>A real managed entry rejects a lifetime inherited for another path or role.</summary>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task ManagedEntryRejectsWrongPathOrSwappedRole(bool wrongPath, bool wrongRole)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }
        using var workspace = TempWorkspace.Create();
        string statePath = workspace.PathFor("state/version-manager.v1.json");
        ManagedProcessLifetimeKind inheritedKind = wrongRole
            ? ManagedProcessLifetimeKind.Launcher
            : ManagedProcessLifetimeKind.Application;
        using ManagedProcessLifetimeLease? lease = ManagedProcessLifetimeLease.TryAcquire(InheritedManagedProcessLifetime.Protocol, statePath, inheritedKind);
        Assert.NotNull(lease);
        var startInfo = new ProcessStartInfo
        {
            FileName = Path.Combine(AppContext.BaseDirectory, "ready-probe", "NvtFwCombiner.ReadyProbe.exe"),
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add("--state-path");
        startInfo.ArgumentList.Add(wrongPath ? workspace.PathFor("state/other.json") : statePath);
        startInfo.Environment[AnonymousPipeManagedApplicationProcess.ExpectedVersionEnvironment] = "0.10.6";
        lease.ApplyInheritedContext(startInfo);
        using Process process = ProcessLaunchGate.StartContained(
            startInfo,
            [new ProcessInheritedHandle(
                InheritedManagedProcessLifetime.HandleEnvironment,
                lease.InheritedHandleValue)]) ??
            throw new InvalidOperationException("Probe did not start.");

        await process.WaitForExitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(24, process.ExitCode);
    }

    /// <summary>A root exit cannot clear recovery while a real grandchild remains in the managed job.</summary>
    [Fact]
    public async Task ManagedTreeAuthorityRemainsActiveUntilGrandchildExit()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }
        using var workspace = TempWorkspace.Create();
        string statePath = workspace.PathFor("state/version-manager.v1.json");
        string marker = workspace.PathFor("tree/grandchild.txt");
        _ = Directory.CreateDirectory(Path.GetDirectoryName(marker)!);
        string probe = Path.Combine(AppContext.BaseDirectory, "ready-probe", "NvtFwCombiner.ReadyProbe.exe");
        using ManagedProcessLifetimeLease? lease = ManagedProcessLifetimeLease.TryAcquire(InheritedManagedProcessLifetime.Protocol, statePath, ManagedProcessLifetimeLease.ApplicationSuffix);
        Assert.NotNull(lease);
        var startInfo = new ProcessStartInfo
        {
            FileName = probe,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        startInfo.Environment[BehaviorEnvironment] = "tree-root-exit";
        startInfo.Environment["NVT_READY_PROBE_TREE_MARKER"] = marker;
        startInfo.ArgumentList.Add("--state-path");
        startInfo.ArgumentList.Add(Path.GetFullPath(statePath));
        startInfo.Environment[AnonymousPipeManagedApplicationProcess.ExpectedVersionEnvironment] = "0.10.6";
        lease.ApplyInheritedContext(startInfo);

        using Process root = ProcessLaunchGate.StartContained(
            startInfo,
            [new ProcessInheritedHandle(
                InheritedManagedProcessLifetime.HandleEnvironment,
                lease.InheritedHandleValue)]) ??
            throw new InvalidOperationException("Tree probe did not start.");
        long startDeadline = Environment.TickCount64 + 5_000;
        while (!File.Exists(marker) && Environment.TickCount64 < startDeadline)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
        await root.WaitForExitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(0, root.ExitCode);
        Assert.True(File.Exists(marker));
        Assert.Equal(
            ManagedProcessLifetimeStatus.Active,
            ManagedProcessLifetimeLease.GetStatus(InheritedManagedProcessLifetime.Protocol, statePath, ManagedProcessLifetimeLease.ApplicationSuffix));
        Assert.True(lease.TerminateTreeAndConfirmEmpty(TimeSpan.FromSeconds(5)));
        lease.Dispose();

        long deadline = Environment.TickCount64 + 5_000;
        while (ManagedProcessLifetimeLease.GetStatus(InheritedManagedProcessLifetime.Protocol, statePath, ManagedProcessLifetimeLease.ApplicationSuffix) != ManagedProcessLifetimeStatus.Exited &&
               Environment.TickCount64 < deadline)
        {
            await Task.Delay(25, TestContext.Current.CancellationToken);
        }
        Assert.Equal(
            ManagedProcessLifetimeStatus.Exited,
            ManagedProcessLifetimeLease.GetStatus(InheritedManagedProcessLifetime.Protocol, statePath, ManagedProcessLifetimeLease.ApplicationSuffix));
        using ManagedProcessLifetimeLease? restarted = ManagedProcessLifetimeLease.TryAcquire(InheritedManagedProcessLifetime.Protocol, statePath, ManagedProcessLifetimeLease.ApplicationSuffix);
        Assert.NotNull(restarted);
    }

    private static string DuplicateLifetimeClientHandle(AnonymousPipeServerStream pipe)
    {
        IntPtr process = GetLifetimeCurrentProcess();
        IntPtr source = new(long.Parse(
            pipe.GetClientHandleAsString(),
            NumberStyles.None,
            CultureInfo.InvariantCulture));
        if (!DuplicateLifetimeHandle(
                process,
                source,
                process,
                out SafeFileHandle duplicate,
                desiredAccess: 0,
                inheritHandle: true,
                options: 2))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
#pragma warning disable CA2000 // Ownership transfers to the lifetime capture through the raw handle.
        string value = duplicate.DangerousGetHandle().ToInt64().ToString(CultureInfo.InvariantCulture);
        duplicate.SetHandleAsInvalid();
        duplicate.Dispose();
#pragma warning restore CA2000
        return value;
    }

    [LibraryImport("kernel32.dll", EntryPoint = "DuplicateHandle", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DuplicateLifetimeHandle(
        IntPtr sourceProcess,
        IntPtr sourceHandle,
        IntPtr targetProcess,
        out SafeFileHandle targetHandle,
        uint desiredAccess,
        [MarshalAs(UnmanagedType.Bool)] bool inheritHandle,
        uint options);

    [LibraryImport("kernel32.dll", EntryPoint = "GetCurrentProcess")]
    private static partial IntPtr GetLifetimeCurrentProcess();
}
