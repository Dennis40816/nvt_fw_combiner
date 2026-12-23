// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Reflection;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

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
