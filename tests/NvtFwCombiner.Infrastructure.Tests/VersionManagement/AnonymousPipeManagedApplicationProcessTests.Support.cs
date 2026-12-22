using System.IO.Pipes;
using System.Diagnostics.CodeAnalysis;
using CoreTransport = Nvt.Core.Launcher.Transport;
using ManagedProcessLifetimeLease = Nvt.Core.Launcher.Transport.ManagedProcessLifetimeLease;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using Nvt.Core.Processes;
using NvtFwCombiner.Application.Tests.VersionManagement;
using NvtFwCombiner.Infrastructure.VersionManagement;
using NvtFwCombiner.TestSupport;
using Nvt.Core.Launcher.Contracts;
using ManagedProcessLifetimeStatus = Nvt.Core.Launcher.Coordination.ManagedProcessLifetimeStatus;
using ManagedProcessStartResult = Nvt.Core.Launcher.Coordination.ManagedProcessStartResult;
using ManagedLauncherEntryCoordinator = Nvt.Core.Launcher.Setup.ManagedLauncherEntryCoordinator;

namespace NvtFwCombiner.Infrastructure.Tests.VersionManagement;

public sealed partial class AnonymousPipeManagedApplicationProcessTests
{
    private static CoreTransport.ImmutableBootstrapWaitBudget CoreStartupBudget =>
        new(StartupBudget.RemainingOperation, StartupBudget.RemainingTotal);

    // Core waits at most 500 ms of clock time for termination cleanup. This clock never advances, so a launch waits for
    // the cleanup result itself and a loaded machine cannot turn a confirmed termination into an unconfirmed one.
    private static ManualTimeProvider CleanupSignalClock => new();

    private static CoreTransport.ImmutableBootstrapProcessLaunch CreateBootstrapLaunch(
        Process process,
        AnonymousPipeServerStream admissionPipe,
        string root)
    {
        ManagedProcessLifetimeLease lifetime = ManagedProcessLifetimeLease.TryAcquire(
            InheritedManagedProcessLifetime.Protocol,
            Path.Combine(root, "state.json"),
            Nvt.Core.Launcher.Coordination.ManagedProcessLifetimeKind.Bootstrap) ??
            throw new InvalidOperationException("Bootstrap lifetime was not acquired.");
#pragma warning disable CA2000 // Gate and lifetime ownership transfer into the returned receipt.
        return new(
            Task.FromResult<Process?>(process),
            admissionPipe,
            new CoreTransport.BootstrapStartAuthorization(InheritedManagedProcessLifetime.ProtocolNames),
            lifetime,
            CoreTransport.ManagedProcessTermination.Instance,
            ManagedLauncherEntryCoordinator.DefaultCleanupObservationBudget)
        { CleanupObservationClock = CleanupSignalClock };
#pragma warning restore CA2000
    }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification =
        "Process, pipe, gate, and lifetime ownership transfer into the returned receipt.")]
    private static CoreTransport.ImmutableBootstrapProcessLaunch StartBootstrapTree(
        string root,
        string marker,
        string behavior,
        out AnonymousPipeClientStream client,
        out int processId)
    {
        _ = Directory.CreateDirectory(Path.GetDirectoryName(marker)!);
        string statePath = Path.Combine(root, "bootstrap-state.json");
        ManagedProcessLifetimeLease lifetime = ManagedProcessLifetimeLease.TryAcquire(
            InheritedManagedProcessLifetime.Protocol,
            statePath,
            Nvt.Core.Launcher.Coordination.ManagedProcessLifetimeKind.Bootstrap) ??
            throw new InvalidOperationException("Bootstrap lifetime was not acquired.");
        AnonymousPipeServerStream pipe = new(PipeDirection.In, HandleInheritability.Inheritable);
        client = new AnonymousPipeClientStream(PipeDirection.Out, pipe.GetClientHandleAsString());
        CoreTransport.BootstrapStartAuthorization startGate = new(InheritedManagedProcessLifetime.ProtocolNames);
        ProcessStartInfo startInfo = new()
        {
            FileName = Path.Combine(
                AppContext.BaseDirectory,
                "ready-probe",
                "NvtFwCombiner.ReadyProbe.exe"),
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add("--state-path");
        startInfo.ArgumentList.Add(statePath);
        startInfo.Environment[BehaviorEnvironment] = behavior;
        startInfo.Environment["NVT_READY_PROBE_TREE_MARKER"] = marker;
        lifetime.ApplyInheritedContext(startInfo);
        Process process = ProcessLaunchGate.StartContained(
            startInfo,
            [new ProcessInheritedHandle(
                InheritedManagedProcessLifetime.HandleEnvironment,
                lifetime.InheritedHandleValue)]) ??
            throw new InvalidOperationException("Bootstrap tree probe did not start.");
        processId = process.Id;
        return new(
            Task.FromResult<Process?>(process),
            pipe,
            startGate,
            lifetime,
            CoreTransport.ManagedProcessTermination.Instance,
            ManagedLauncherEntryCoordinator.DefaultCleanupObservationBudget)
        { CleanupObservationClock = CleanupSignalClock };
    }

    private static void AssertProcessExited(int processId)
    {
        _ = Assert.Throws<ArgumentException>(() => Process.GetProcessById(processId));
    }

    private static Process StartSilentProbe(string root)
    {
        string probe = Path.Combine(
            AppContext.BaseDirectory,
            "ready-probe",
            "NvtFwCombiner.ReadyProbe.exe");
        ProcessStartInfo startInfo = new()
        {
            FileName = probe,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        startInfo.Environment[BehaviorEnvironment] = "tree-grandchild";
        startInfo.Environment["NVT_READY_PROBE_TREE_MARKER"] = Path.Combine(root, "silent-probe");
        return Process.Start(startInfo) ?? throw new InvalidOperationException("Probe did not start.");
    }

    internal static async Task<int> WaitForProcessMarkerAsync(string marker)
    {
        using CancellationTokenSource guard = new(ManagedLauncherEntryCoordinator.StartupHangGuard);
        while (!guard.IsCancellationRequested)
        {
            try
            {
                if (File.Exists(marker))
                {
                    string value = await File.ReadAllTextAsync(
                        marker,
                        TestContext.Current.CancellationToken);
                    if (int.TryParse(
                            value,
                            System.Globalization.NumberStyles.None,
                            System.Globalization.CultureInfo.InvariantCulture,
                            out int processId))
                    {
                        return processId;
                    }
                }
            }
            catch (IOException)
            {
            }
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
        throw new Xunit.Sdk.XunitException("Process marker was not readable before its deadline.");
    }

    private static bool IsRunning(int processId)
    {
        if (processId == 0)
        {
            return false;
        }
        try
        {
            using Process process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static void TerminateProcess(int processId)
    {
        try
        {
            using Process process = Process.GetProcessById(processId);
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                _ = process.WaitForExit(5_000);
            }
        }
        catch (Exception exception) when (exception is ArgumentException or Win32Exception)
        {
        }
    }

    // Deletes the workspace. When the test already failed and deletion also fails, both are reported, so a
    // cleanup IOException does not hide the test's own assertion; with no earlier failure, a cleanup failure is
    // reported as is.
    private static void DisposeWorkspaceAfter(TempWorkspace workspace, ExceptionDispatchInfo? failure)
    {
        try
        {
            workspace.Dispose();
        }
        catch (Exception cleanup) when (
            failure is not null && cleanup is IOException or UnauthorizedAccessException)
        {
            throw new AggregateException(
                "The test failed, and deleting its workspace also failed.",
                failure.SourceException,
                cleanup);
        }
        failure?.Throw();
    }

    private static async Task WaitForApplicationLifetimeExitAsync(
        string statePath,
        string marker,
        ManagedProcessStartResult result)
    {
        int processId;
        try
        {
            processId = await WaitForProcessMarkerAsync(marker);
        }
        catch (Xunit.Sdk.XunitException exception)
        {
            throw new Xunit.Sdk.XunitException(
                $"Application child observation timed out: marker='{marker}', statePath='{statePath}', " +
                $"outcome={result.Outcome}, exitCode={result.ExitCode}, " +
                $"lifetime={ManagedProcessLifetimeLease.GetStatus(InheritedManagedProcessLifetime.Protocol, statePath, Nvt.Core.Launcher.Coordination.ManagedProcessLifetimeKind.Application)}. " +
                exception.Message);
        }

        long deadline = Environment.TickCount64 + 10_000;
        ManagedProcessLifetimeStatus status;
        while ((status = ManagedProcessLifetimeLease.GetStatus(InheritedManagedProcessLifetime.Protocol, statePath, Nvt.Core.Launcher.Coordination.ManagedProcessLifetimeKind.Application)) != ManagedProcessLifetimeStatus.Exited &&
               Environment.TickCount64 < deadline)
        {
            await Task.Delay(25, TestContext.Current.CancellationToken);
        }
        Assert.True(
            status == ManagedProcessLifetimeStatus.Exited,
            $"Application lifetime exit timed out: pid={processId}, marker='{marker}', " +
            $"statePath='{statePath}', lifetime={status}, outcome={result.Outcome}, exitCode={result.ExitCode}.");
    }

    private static async ValueTask<ManagedProcessStartResult> RunAsync(
        string managedRoot,
        ManagedAppVersion version,
        string behavior,
        TimeSpan deadline,
        CancellationToken cancellationToken,
        Action? afterChildObserved = null,
        string? processMarker = null)
    {
        processMarker ??= afterChildObserved is null ? null : Path.Combine(managedRoot, "cancellation-child.txt");
        string? previous = Environment.GetEnvironmentVariable(BehaviorEnvironment);
        string? previousMarker = Environment.GetEnvironmentVariable("NVT_READY_PROBE_PROCESS_MARKER");
        try
        {
            Environment.SetEnvironmentVariable(BehaviorEnvironment, behavior);
            Environment.SetEnvironmentVariable("NVT_READY_PROBE_PROCESS_MARKER", processMarker);
            using TestExecutableLaunchLease executableLease = ExecutableLease(managedRoot, version);
            string statePath = Path.Combine(managedRoot, "state", "version-manager.v1.json");
            Task<ManagedProcessStartResult> running = new AnonymousPipeManagedApplicationProcess(statePath)
                .StartUntilReadyAsync(managedRoot, version, executableLease, deadline, cancellationToken).AsTask();
            if (afterChildObserved is not null)
            {
                _ = await WaitForProcessMarkerAsync(processMarker!).ConfigureAwait(false);
                afterChildObserved();
            }
            return await running.ConfigureAwait(false);
        }
        finally
        {
            Environment.SetEnvironmentVariable(BehaviorEnvironment, previous);
            Environment.SetEnvironmentVariable("NVT_READY_PROBE_PROCESS_MARKER", previousMarker);
        }
    }

    private static void PrepareProbe(string managedRoot, ManagedAppVersion version)
    {
        string probeRoot = Path.Combine(AppContext.BaseDirectory, "ready-probe");
        string versionRoot = Path.Combine(managedRoot, "versions", version.ToString());
        _ = Directory.CreateDirectory(versionRoot);
        foreach (string source in Directory.EnumerateFiles(probeRoot))
        {
            string fileName = Path.GetFileName(source);
            string targetName = string.Equals(fileName, "NvtFwCombiner.ReadyProbe.exe", StringComparison.OrdinalIgnoreCase)
                ? "NvtFwCombiner.exe"
                : fileName;
            File.Copy(source, Path.Combine(versionRoot, targetName));
        }
    }

    private static TestExecutableLaunchLease ExecutableLease(
        string managedRoot,
        ManagedAppVersion version)
    {
        string workingDirectory = Path.Combine(managedRoot, "versions", version.ToString());
        return new TestExecutableLaunchLease(
            Path.Combine(workingDirectory, "NvtFwCombiner.exe"),
            workingDirectory);
    }

    private sealed record TestExecutableLaunchLease(
        string ExecutablePath,
        string WorkingDirectory,
        bool IsValidForStart = true) : IManagedExecutableLaunchLease
    {
        public bool TryValidateForStart()
        {
            return IsValidForStart;
        }
        public void Dispose() { }
    }

    private sealed class CountingExecutableLaunchLease(
        string executablePath,
        string workingDirectory) : IManagedExecutableLaunchLease
    {
        public string ExecutablePath { get; } = executablePath;

        public string WorkingDirectory { get; } = workingDirectory;

        public int DisposeCount { get; private set; }

        public bool TryValidateForStart()
        {
            return true;
        }

        public void Dispose()
        {
            DisposeCount++;
        }
    }

    private sealed class AggregateKillFailureOperations(bool rootExitsDuringKill)
        : IManagedProcessTerminationOperations
    {
        private bool _rootExited;
        public int HasExitedCalls { get; private set; }

        public bool HasExited(Process process)
        {
            HasExitedCalls++;
            return _rootExited;
        }

        public void Kill(Process process)
        {
            _rootExited = rootExitsDuringKill;
            throw new AggregateException("Injected partial tree-kill failure.");
        }

        public bool WaitForExit(Process process, TimeSpan timeout)
        {
            throw new InvalidOperationException("Wait must not follow a failed tree kill.");
        }

        public int GetExitCode(Process process)
        {
            return 0;
        }
    }

    private sealed class ExpiringWaitOperations : IManagedProcessTerminationOperations
    {
        public TimeSpan? ObservedTimeout { get; private set; }

        public bool HasExited(Process process)
        {
            return false;
        }

        public void Kill(Process process)
        {
        }

        public bool WaitForExit(Process process, TimeSpan timeout)
        {
            ObservedTimeout = timeout;
            return false;
        }

        public int GetExitCode(Process process)
        {
            return 0;
        }
    }
}
