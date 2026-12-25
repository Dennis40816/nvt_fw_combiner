using Avalonia;
using System.Diagnostics.CodeAnalysis;
using NvtFwCombiner.Bootstrap;
using ManagedDistributionPayloadIssue = Nvt.Core.Launcher.Setup.ManagedDistributionPayloadIssue;
using ManagedLauncherEntryOutcome = Nvt.Core.Launcher.Setup.ManagedLauncherEntryOutcome;

namespace NvtFwCombiner.DistributionLauncher;

internal enum DistributionLauncherExitCode
{
    LaunchInstalled = 0,
    SetupRequired = 10,
    RecoveryRequired = 11,
    Busy = 12,
    HealthUnavailable = 13,
    LaunchFailed = 14,
    PayloadUnavailable = 15,
    PayloadInvalid = 16,
    TerminationUnconfirmed = 17,
    HostUnavailable = 18,
    Cancelled = 1223, // Windows ERROR_CANCELLED
}

internal static class Program
{
    [STAThread]
    [SuppressMessage("Design", "CA1031:Do not catch general exception types",
        Justification = "Failure-window errors must still return HostUnavailable.")]
    public static int Main(string[] args)
    {
        ManagedDistributionLauncherHostServices? host = null;
        using CancellationTokenSource lifetime = new();
        try
        {
            Task<ManagedDistributionLauncherHostResult> result;
            try
            {
                if (args.Length > 0)
                {
                    return ReleasePayloadExtraction.Execute(args);
                }

                host = ManagedDistributionLauncherHostServices.Create();
                TaskCompletionSource checking = new(TaskCreationOptions.RunContinuationsAsynchronously);
                result = host.RunAsync(lifetime.Token, checking.SetResult).AsTask();
                _ = Task.WhenAny(result, checking.Task).GetAwaiter().GetResult();
            }
            catch (Exception exception) when (exception is
                ArgumentException or FormatException or InvalidOperationException or IOException or UnauthorizedAccessException)
            {
                if (args.Length > 0)
                {
                    return (int)DistributionLauncherExitCode.HostUnavailable;
                }
                result = Task.FromException<ManagedDistributionLauncherHostResult>(exception);
            }
            try
            {
                return result.IsCompletedSuccessfully && result.Result is { Setup: null, Recovery: null } entry &&
                    MapExitCode(entry.PayloadIssue, entry.Entry?.Outcome, hasSetup: false) == DistributionLauncherExitCode.LaunchInstalled
                    ? (int)DistributionLauncherExitCode.LaunchInstalled
                    : App.ConfigureAndRun(result, host?.ManagedRoot ?? string.Empty, lifetime);
            }
            catch (Exception)
            {
                return (int)DistributionLauncherExitCode.HostUnavailable;
            }
        }
        finally
        {
            host?.Dispose();
        }
    }

    internal static Avalonia.AppBuilder BuildAvaloniaApp()
    {
        return Avalonia.AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont();
    }

    internal static DistributionLauncherExitCode MapExitCode(
        ManagedDistributionPayloadIssue payloadIssue,
        ManagedLauncherEntryOutcome? entryOutcome,
        bool hasSetup)
    {
        return (payloadIssue, entryOutcome, hasSetup) switch
        {
            (ManagedDistributionPayloadIssue.None, ManagedLauncherEntryOutcome.LaunchInstalled, false) =>
                DistributionLauncherExitCode.LaunchInstalled,
            (ManagedDistributionPayloadIssue.None, ManagedLauncherEntryOutcome.SetupRequired, true) =>
                DistributionLauncherExitCode.SetupRequired,
            (ManagedDistributionPayloadIssue.None, ManagedLauncherEntryOutcome.RecoveryRequired, false) =>
                DistributionLauncherExitCode.RecoveryRequired,
            (ManagedDistributionPayloadIssue.None, ManagedLauncherEntryOutcome.Busy, false) =>
                DistributionLauncherExitCode.Busy,
            (ManagedDistributionPayloadIssue.None, ManagedLauncherEntryOutcome.HealthUnavailable, false) =>
                DistributionLauncherExitCode.HealthUnavailable,
            (ManagedDistributionPayloadIssue.None, ManagedLauncherEntryOutcome.LaunchFailed, false) =>
                DistributionLauncherExitCode.LaunchFailed,
            (ManagedDistributionPayloadIssue.Unavailable, null, false) =>
                DistributionLauncherExitCode.PayloadUnavailable,
            (ManagedDistributionPayloadIssue.Invalid, null, false) =>
                DistributionLauncherExitCode.PayloadInvalid,
            (ManagedDistributionPayloadIssue.None, ManagedLauncherEntryOutcome.TerminationUnconfirmed, false) =>
                DistributionLauncherExitCode.TerminationUnconfirmed,
            _ => DistributionLauncherExitCode.HostUnavailable,
        };
    }
}
