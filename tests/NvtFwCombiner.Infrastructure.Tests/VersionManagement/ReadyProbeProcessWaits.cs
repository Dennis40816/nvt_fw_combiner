using System.Diagnostics;
using NvtFwCombiner.Infrastructure.VersionManagement;
using ManagedLauncherEntryCoordinator = Nvt.Core.Launcher.Setup.ManagedLauncherEntryCoordinator;
using ManagedProcessLifetimeLease = Nvt.Core.Launcher.Transport.ManagedProcessLifetimeLease;
using ManagedProcessLifetimeStatus = Nvt.Core.Launcher.Coordination.ManagedProcessLifetimeStatus;

namespace NvtFwCombiner.Infrastructure.Tests.VersionManagement;

// Observes a real ready-probe child through the marker file in which it writes its process id.
internal static class ReadyProbeProcessWaits
{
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

    internal static bool IsRunning(int processId)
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

    // A released lifetime lock is not enough: the process can still have its executable and DLLs loaded.
    internal static async Task WaitForApplicationLifetimeExitAsync(
        string statePath,
        string marker,
        object launch)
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
                $"launch={launch}, lifetime={LifetimeStatus(statePath)}. " +
                exception.Message);
        }

        long deadline = Environment.TickCount64 + 10_000;
        ManagedProcessLifetimeStatus status;
        bool running;
        while (true)
        {
            status = LifetimeStatus(statePath);
            running = IsRunning(processId);
            if ((status == ManagedProcessLifetimeStatus.Exited && !running) || Environment.TickCount64 >= deadline)
            {
                break;
            }
            await Task.Delay(25, TestContext.Current.CancellationToken);
        }
        Assert.True(
            status == ManagedProcessLifetimeStatus.Exited && !running,
            $"Application probe process did not exit in time: pid={processId}, running={running}, " +
            $"marker='{marker}', statePath='{statePath}', lifetime={status}, launch={launch}.");
    }

    private static ManagedProcessLifetimeStatus LifetimeStatus(string statePath)
    {
        return ManagedProcessLifetimeLease.GetStatus(
            InheritedManagedProcessLifetime.Protocol,
            statePath,
            Nvt.Core.Launcher.Coordination.ManagedProcessLifetimeKind.Application);
    }
}
