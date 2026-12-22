using Avalonia;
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
    public static int Main(string[] args)
    {
        try
        {
            if (args.Length > 0)
            {
                return ReleasePayloadExtraction.Execute(args);
            }

            using ManagedDistributionLauncherHostServices host = ManagedDistributionLauncherHostServices.Create();
            using CancellationTokenSource lifetime = new();
            TaskCompletionSource checking = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Task<ManagedDistributionLauncherHostResult> result = host.RunAsync(lifetime.Token, checking.SetResult).AsTask();
            _ = Task.WhenAny(result, checking.Task).GetAwaiter().GetResult();
            return result.IsCompleted && result.GetAwaiter().GetResult() is { Setup: null, Recovery: null } entry
                ? (int)MapExitCode(entry.PayloadIssue, entry.Entry?.Outcome, hasSetup: false)
                : App.ConfigureAndRun(result, host.ManagedRoot, lifetime);
        }
        catch (Exception exception) when (exception is
            ArgumentException or FormatException or InvalidOperationException or IOException or
            UnauthorizedAccessException)
        {
            return (int)DistributionLauncherExitCode.HostUnavailable;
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
