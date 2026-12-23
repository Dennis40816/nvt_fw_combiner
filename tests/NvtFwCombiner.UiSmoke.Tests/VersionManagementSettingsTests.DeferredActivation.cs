using System.Reflection;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Nvt.Core.Launcher.Contracts;
using VersionManagerState = Nvt.Core.Launcher.Activation.VersionManagerState;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using IVersionManagementExperience = Nvt.Core.Launcher.Integration.IVersionManagementExperience;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class VersionManagementSettingsTests
{
    /// <summary>An activation accepted while the launcher starts is handed off again after the window reopens.</summary>
    [AvaloniaFact]
    public async Task ActivationAcceptedDuringHandoffStartsAnotherHandoffAfterReopen()
    {
        var inner = new RecordingVersionExperience(Snapshot(retentionReviewDue: false));
        var prepareEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var prepareRelease = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        IVersionManagementExperience experience =
            DispatchProxy.Create<IVersionManagementExperience, WindowLifetimeStorageProxy>();
        ((WindowLifetimeStorageProxy)experience).Call = (method, args) =>
            method == nameof(IVersionManagementExperience.PrepareActivationAsync)
                ? new ValueTask<VersionManagerState>(PrepareAsync())
                : typeof(IVersionManagementExperience).GetMethod(method)!.Invoke(inner, args);
        async Task<VersionManagerState> PrepareAsync()
        {
            prepareEntered.SetResult();
            await prepareRelease.Task;
            return await inner.PrepareActivationAsync(ManagedAppVersion.Parse("0.10.4"), CancellationToken.None);
        }

        var handoff = new GatedWindowLifetimeHandoff();
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            PresentationTestHost.CreateServices("0.10.5", experience, handoff), ShellPreferenceSnapshot.Default);
        window.Show();
        await ReportControlTestHost.AwaitHistoryReadyAsync(window);
        await window.StartupWork;
        MainWindowViewModel shell = Assert.IsType<MainWindowViewModel>(window.DataContext);
        shell.Settings.ApplyVersionSnapshot(inner.Current);
        SettingsVersionRowViewModel installed = Assert.Single(shell.Settings.VersionRows,
            row => row.Version == ManagedAppVersion.Parse("0.10.4"));
        shell.Settings.RequestVersionPrimaryActionCommand.Execute(installed);
        int activationRequests = 0;
        shell.Settings.ActivationRequested += (_, _) => activationRequests++;
        Task confirmation = shell.Settings.ConfirmVersionActionCommand.ExecuteAsync(null);
        await prepareEntered.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        int deadlines = 0;
        window.CloseDeadlineFactory = _ => ++deadlines == 1
            ? Task.CompletedTask
            : Task.Delay(TimeSpan.FromSeconds(5));

        window.RequestStableLauncherRestart();
        window.Close();
        await handoff.Entered.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        using var watchdog = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        prepareRelease.SetResult();
        while (activationRequests == 0)
        {
            watchdog.Token.ThrowIfCancellationRequested();
            Dispatcher.UIThread.RunJobs();
            await Task.Yield();
        }

        Assert.Equal(WindowClosePhase.HandingOff, window.ClosePhase);
        Assert.Equal(1, handoff.Attempts);
        handoff.Release(started: false);
        while (handoff.Attempts < 2 || window.ClosePhase != WindowClosePhase.Open || !window.IsEnabled)
        {
            watchdog.Token.ThrowIfCancellationRequested();
            Dispatcher.UIThread.RunJobs();
            await Task.Yield();
        }

        await confirmation;
        Assert.Equal(2, handoff.Attempts);
        Assert.NotNull(inner.Current.State!.PendingActivation);
    }
}
