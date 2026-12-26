// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Reflection;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;
using IVersionManagementExperience = Nvt.Core.Launcher.Integration.IVersionManagementExperience;
using ManagedAppVersion = Nvt.Core.Launcher.Contracts.ManagedAppVersion;
using VersionInstallOperationResult = Nvt.Core.Launcher.Integration.VersionInstallOperationResult;
using VersionManagementSnapshot = Nvt.Core.Launcher.Integration.VersionManagementSnapshot;
using VersionManagerState = Nvt.Core.Launcher.Activation.VersionManagerState;
using VersionSourceStatus = Nvt.Core.Launcher.Integration.VersionSourceStatus;
using UpdateCatalogVersionSnapshot = Nvt.Core.Launcher.Contracts.UpdateCatalogVersionSnapshot;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class VersionManagementSettingsTests
{
    /// <summary>A version switch with unsaved Hex edits is saved only after the edits are given up.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task VersionSwitchAsksBeforeUnsavedHexEditsAreLost(bool discard)
    {
        using var workspace = TempWorkspace.Create("hex-version-switch");
        var experience = new RecordingVersionExperience(Snapshot(retentionReviewDue: false));
        var handoff = new RecordingStableLauncherHandoff(started: true);
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            PresentationTestHost.CreateServices("0.10.5", experience, handoff), ShellPreferenceSnapshot.Default);
        TaskCompletionSource closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        window.Closed += (_, _) => closed.TrySetResult();
        window.Show();
        await ReportControlTestHost.AwaitHistoryReadyAsync(window);
        await window.StartupWork;
        MainWindowViewModel shell = Assert.IsType<MainWindowViewModel>(window.DataContext);
        try
        {
            HexEditorWorkspaceViewModel editor = await HexEditorDiscardConfirmationTests.OpenDirtyDocumentAsync(
                shell, workspace.Write("source.bin", [0x10]));
            shell.OpenSettingsCommand.Execute(null);
            shell.Settings.SelectSectionCommand.Execute(SettingsSection.Version);
            shell.Settings.ApplyVersionSnapshot(experience.Current);
            SettingsVersionRowViewModel target = shell.Settings.VersionRows.First(
                row => row.PrimaryAction == SettingsVersionPrimaryAction.Switch);
            shell.Settings.RequestVersionPrimaryActionCommand.Execute(target);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            // Press the version question's own button, so focus starts where it does for a user.
            Button confirm = Assert.Single(window.GetVisualDescendants().OfType<Button>(), button =>
                button.IsEffectivelyVisible && button.Command == shell.Settings.ConfirmVersionActionCommand);
            HexEditorDiscardConfirmationTests.Press(window, confirm);
            Task change = shell.Settings.ConfirmVersionActionCommand.ExecutionTask!;
            (Button keep, Button discardEdits) = HexEditorDiscardConfirmationTests.FindDialogButtons(window);

            Assert.False(change.IsCompleted);
            Assert.True(shell.IsSettingsModalOpen);
            Assert.Equal(shell.Text.HexEditorDiscardTitle, shell.Navigation.ConfirmationTitle);
            Assert.True(keep.IsFocused);
            Assert.Empty(experience.Activations);

            HexEditorDiscardConfirmationTests.Press(window, discard ? discardEdits : keep);
            await change.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

            if (discard)
            {
                await closed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
                Assert.Equal([target.Version], experience.Activations);
                Assert.Equal(1, handoff.Attempts);
            }
            else
            {
                Assert.Empty(experience.Activations);
                Assert.Equal(0, handoff.Attempts);
                Assert.True(editor.HasUnsavedChanges);
                Assert.True(shell.IsSettingsModalOpen);
                Assert.False(shell.Navigation.IsNavigationClearConfirmationOpen);
                Assert.False(shell.Settings.IsVersionBusy);
            }
        }
        finally
        {
            if (!closed.Task.IsCompleted)
            {
                await ReportControlTestHost.CloseAndFlushAsync(window);
            }
        }
    }

    /// <summary>An installation that finishes after Exit was confirmed asks nothing and still reaches the launcher.</summary>
    [AvaloniaFact]
    public async Task InstallFinishingAfterConfirmedExitAsksNothingAndStartsTheLauncher()
    {
        using var workspace = TempWorkspace.Create("hex-version-install-exit");
        UpdateCatalogVersionSnapshot available = CatalogVersion("0.10.6");
        VersionManagementSnapshot initial = Snapshot(retentionReviewDue: false);
        initial = initial with
        {
            Catalog = UpdateCatalogFixtures.Catalog([available]),
            VerifiedCandidate = new(available.Version, available.Identity, available.ReleaseNotes),
            SourceStatus = VersionSourceStatus.Connected,
        };
        var inner = new RecordingVersionExperience(initial);
        var installRelease = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        IVersionManagementExperience experience =
            DispatchProxy.Create<IVersionManagementExperience, WindowLifetimeStorageProxy>();
        ((WindowLifetimeStorageProxy)experience).Call = (method, args) =>
            method == nameof(IVersionManagementExperience.InstallAsync)
                ? new ValueTask<VersionInstallOperationResult>(InstallAsync())
                : typeof(IVersionManagementExperience).GetMethod(method)!.Invoke(inner, args);
        async Task<VersionInstallOperationResult> InstallAsync()
        {
            await installRelease.Task;
            return await inner.InstallAsync(available.Version, CancellationToken.None);
        }

        var handoff = new GatedWindowLifetimeHandoff();
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            PresentationTestHost.CreateServices("0.10.5", experience, handoff), ShellPreferenceSnapshot.Default);
        TaskCompletionSource closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        window.Closed += (_, _) => closed.TrySetResult();
        window.Show();
        await ReportControlTestHost.AwaitHistoryReadyAsync(window);
        await window.StartupWork;
        MainWindowViewModel shell = Assert.IsType<MainWindowViewModel>(window.DataContext);
        _ = await HexEditorDiscardConfirmationTests.OpenDirtyDocumentAsync(shell, workspace.Write("source.bin", [0x10]));
        shell.Settings.ApplyVersionSnapshot(initial);
        SettingsVersionRowViewModel candidate = Assert.Single(shell.Settings.VersionRows,
            row => row.Version == available.Version);
        shell.Settings.RequestVersionPrimaryActionCommand.Execute(candidate);
        Task install = shell.Settings.ConfirmVersionActionCommand.ExecuteAsync(null);

        window.Close();
        (_, Button exit) = HexEditorDiscardConfirmationTests.FindDialogButtons(window);
        Assert.True(shell.Navigation.IsExitConfirmationOpen);
        HexEditorDiscardConfirmationTests.Press(window, exit);
        Assert.Equal(WindowClosePhase.Draining, window.ClosePhase);
        installRelease.SetResult();

        Task first = await Task.WhenAny(handoff.Entered, closed.Task)
            .WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);
        Assert.False(shell.Navigation.IsNavigationClearConfirmationOpen);
        Assert.Same(handoff.Entered, first);
        Assert.Equal([available.Version], inner.Activations);
        handoff.Release(started: true);
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await install.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    /// <summary>After a failed handoff, Close still asks before unsaved Hex edits are lost.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CloseAfterFailedHandoffAsksBeforeUnsavedHexEditsAreLost(bool discard)
    {
        using var workspace = TempWorkspace.Create("hex-version-second-close");
        var experience = new RecordingVersionExperience(Snapshot(retentionReviewDue: false));
        _ = await experience.PrepareActivationAsync(ManagedAppVersion.Parse("0.10.4"), CancellationToken.None);
        var handoff = new RecordingStableLauncherHandoff(started: false);
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            PresentationTestHost.CreateServices("0.10.5", experience, handoff), ShellPreferenceSnapshot.Default);
        TaskCompletionSource closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        window.Closed += (_, _) => closed.TrySetResult();
        window.Show();
        await ReportControlTestHost.AwaitHistoryReadyAsync(window);
        await window.StartupWork;
        MainWindowViewModel shell = Assert.IsType<MainWindowViewModel>(window.DataContext);
        try
        {
            HexEditorWorkspaceViewModel editor = await HexEditorDiscardConfirmationTests.OpenDirtyDocumentAsync(
                shell, workspace.Write("source.bin", [0x10]));
            window.RequestStableLauncherRestart();
            window.Close();
            await window.CloseAttempt.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.Equal(WindowClosePhase.Open, window.ClosePhase);

            window.Close();
            (Button keep, Button discardEdits) = HexEditorDiscardConfirmationTests.FindDialogButtons(window);
            Assert.Equal(shell.Text.HexEditorDiscardTitle, shell.Navigation.ConfirmationTitle);
            Assert.Equal(WindowClosePhase.Open, window.ClosePhase);
            HexEditorDiscardConfirmationTests.Press(window, discard ? discardEdits : keep);

            if (discard)
            {
                await closed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            }
            else
            {
                Assert.False(shell.Navigation.IsNavigationClearConfirmationOpen);
                Assert.Equal(WindowClosePhase.Open, window.ClosePhase);
                Assert.True(editor.HasUnsavedChanges);
                Assert.True(shell.Settings.CanRetryPendingActivation);
            }
            Assert.Equal(1, handoff.Attempts);
            Assert.NotNull(experience.Current.State!.PendingActivation);
        }
        finally
        {
            if (!closed.Task.IsCompleted)
            {
                // The edits are still unsaved, so this close asks too.
                window.Close();
                (_, Button discardEdits) = HexEditorDiscardConfirmationTests.FindDialogButtons(window);
                HexEditorDiscardConfirmationTests.Press(window, discardEdits);
                await closed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            }
        }
    }

    /// <summary>A Close that asks about unsaved Hex edits wins over a restart that is still being prepared.</summary>
    [AvaloniaTheory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public async Task CloseQuestionStopsARestartStillBeingPrepared(bool retry, bool closeWhileAsking)
    {
        using var workspace = TempWorkspace.Create("hex-version-close-race");
        var inner = new RecordingVersionExperience(Snapshot(retentionReviewDue: false));
        TaskCompletionSource? hold = null;
        string held = retry
            ? nameof(IVersionManagementExperience.InitializeAsync)
            : nameof(IVersionManagementExperience.PrepareActivationAsync);
        IVersionManagementExperience experience =
            DispatchProxy.Create<IVersionManagementExperience, WindowLifetimeStorageProxy>();
        ((WindowLifetimeStorageProxy)experience).Call = (method, args) =>
        {
            object? result = typeof(IVersionManagementExperience).GetMethod(method)!.Invoke(inner, args);
            return (method == held && hold is not null, retry) switch
            {
                (false, _) => result,
                (true, true) => new ValueTask<VersionManagementSnapshot>(
                    After((ValueTask<VersionManagementSnapshot>)result!, hold!.Task)),
                (true, false) => new ValueTask<VersionManagerState>(
                    After((ValueTask<VersionManagerState>)result!, hold!.Task)),
            };
        };
        static async Task<T> After<T>(ValueTask<T> value, Task release)
        {
            await release;
            return await value;
        }

        var handoff = new RecordingStableLauncherHandoff(started: false);
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            PresentationTestHost.CreateServices("0.10.5", experience, handoff), ShellPreferenceSnapshot.Default);
        TaskCompletionSource closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        window.Closed += (_, _) => closed.TrySetResult();
        window.Show();
        await ReportControlTestHost.AwaitHistoryReadyAsync(window);
        await window.StartupWork;
        MainWindowViewModel shell = Assert.IsType<MainWindowViewModel>(window.DataContext);
        try
        {
            HexEditorWorkspaceViewModel editor = await HexEditorDiscardConfirmationTests.OpenDirtyDocumentAsync(
                shell, workspace.Write("source.bin", [0x10]));
            if (retry)
            {
                _ = await inner.PrepareActivationAsync(ManagedAppVersion.Parse("0.10.4"), CancellationToken.None);
            }
            window.RequestStableLauncherRestart();
            window.Close();
            await window.CloseAttempt.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.Equal(WindowClosePhase.Open, window.ClosePhase);
            int attempts = handoff.Attempts;

            hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Task restart;
            if (retry)
            {
                restart = shell.Settings.RetryPendingActivationCommand.ExecuteAsync(null);
            }
            else
            {
                shell.OpenSettingsCommand.Execute(null);
                shell.Settings.SelectSectionCommand.Execute(SettingsSection.Version);
                shell.Settings.ApplyVersionSnapshot(inner.Current);
                shell.Settings.RequestVersionPrimaryActionCommand.Execute(shell.Settings.VersionRows.First(
                    row => row.PrimaryAction == SettingsVersionPrimaryAction.Switch));
                restart = shell.Settings.ConfirmVersionActionCommand.ExecuteAsync(null);
            }
            (_, Button confirmRestart) = HexEditorDiscardConfirmationTests.FindDialogButtons(window);
            if (closeWhileAsking)
            {
                // The restart question is still open, so this Close asks nothing of its own.
                window.Close();
            }
            HexEditorDiscardConfirmationTests.Press(window, confirmRestart);
            Assert.False(restart.IsCompleted);

            if (!closeWhileAsking)
            {
                window.Close();
                (Button keep, _) = HexEditorDiscardConfirmationTests.FindDialogButtons(window);
                HexEditorDiscardConfirmationTests.Press(window, keep);
            }
            hold.SetResult();
            await restart.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(WindowClosePhase.Open, window.ClosePhase);
            Assert.Equal(attempts, handoff.Attempts);
            Assert.True(editor.HasUnsavedChanges);
            Assert.NotNull(inner.Current.State!.PendingActivation);
            Assert.False(shell.Settings.IsVersionBusy);
            Assert.Contains("Pending switch: saved", shell.Settings.VersionOperationStatus, StringComparison.Ordinal);
            Assert.False(shell.Settings.IsVersionOperationStatusVisible);
            Assert.True(shell.Settings.HasPendingRecoveryNotice);
            Assert.Contains("Version switch: saved", shell.Settings.PendingRecoveryMessage, StringComparison.Ordinal);
            Assert.True(shell.Settings.CanRetryPendingActivation);
        }
        finally
        {
            _ = hold?.TrySetResult();
            if (!closed.Task.IsCompleted)
            {
                window.Close();
                (_, Button discardEdits) = HexEditorDiscardConfirmationTests.FindDialogButtons(window);
                HexEditorDiscardConfirmationTests.Press(window, discardEdits);
                await closed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            }
        }
    }

    /// <summary>Retry after a failed handoff restarts the app, so it asks about unsaved Hex edits too.</summary>
    [AvaloniaFact]
    public async Task RetryPendingActivationAsksBeforeUnsavedHexEditsAreLost()
    {
        using var workspace = TempWorkspace.Create("hex-version-retry");
        var experience = new RecordingVersionExperience(Snapshot(retentionReviewDue: false));
        var handoff = new RecordingStableLauncherHandoff(started: true);
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            PresentationTestHost.CreateServices("0.10.5", experience, handoff), ShellPreferenceSnapshot.Default);
        window.Show();
        await ReportControlTestHost.AwaitHistoryReadyAsync(window);
        await window.StartupWork;
        MainWindowViewModel shell = Assert.IsType<MainWindowViewModel>(window.DataContext);
        try
        {
            HexEditorWorkspaceViewModel editor = await HexEditorDiscardConfirmationTests.OpenDirtyDocumentAsync(
                shell, workspace.Write("source.bin", [0x10]));
            typeof(SettingsViewModel).GetProperty(nameof(SettingsViewModel.PendingRecoveryStatus),
                    BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(shell.Settings, PendingActivationRecoveryStatus.ConfirmedKept);
            shell.Settings.PublishPendingRecoveryStatus();

            Task retry = shell.Settings.RetryPendingActivationCommand.ExecuteAsync(null);
            (Button keep, _) = HexEditorDiscardConfirmationTests.FindDialogButtons(window);

            Assert.False(retry.IsCompleted);
            HexEditorDiscardConfirmationTests.Press(window, keep);
            await retry.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

            Assert.Equal(WindowClosePhase.Open, window.ClosePhase);
            Assert.Equal(0, handoff.Attempts);
            Assert.True(editor.HasUnsavedChanges);
            Assert.True(shell.Settings.CanRetryPendingActivation);
        }
        finally
        {
            await ReportControlTestHost.CloseAndFlushAsync(window);
        }
    }
}
