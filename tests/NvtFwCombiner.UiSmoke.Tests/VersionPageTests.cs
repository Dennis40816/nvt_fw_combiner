using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Coordination;
using Nvt.Core.Launcher.Integration;
using NvtFwCombiner.Application.Configuration;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.UiSmoke.Tests.VersionManagementSettingsTests;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Checks Version page navigation, confirmations and results against typed service responses.</summary>
[Collection(UiAvaloniaRuntimeCollection.Name)]
public sealed class VersionPageTests
{
    /// <summary>Restart returns to the unsaved editor before preparing or retrying an activation.</summary>
    [AvaloniaTheory]
    [InlineData(false, "Switch")]
    [InlineData(false, "Switch", "Traditional Chinese")]
    [InlineData(true, "Switch")]
    [InlineData(false, "Install")]
    [InlineData(true, "Install")]
    [InlineData(false, "Retry")]
    [InlineData(true, "Retry")]
    public async Task RestartPreservesUnsavedSettingsDraft(bool toolchain, string action, string language = "English")
    {
        var experience = new RecordingVersionExperience(AutomaticUpdate(Snapshot(false)) with { ShouldPromptForUpdate = false });
        var handoff = new RecordingStableLauncherHandoff(started: true);
        var runtime = new ToolchainUiSession();
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            CreateDraftServices(runtime, experience, handoff),
            ShellPreferenceSnapshot.Default with { Language = language });
        window.Show();
        await window.StartupWork;
        MainWindowViewModel shell = Assert.IsType<MainWindowViewModel>(window.DataContext);
        SettingsViewModel settings = shell.Settings;
        if (action == "Retry")
        {
            _ = await experience.PrepareActivationAsync(ManagedAppVersion.Parse("0.10.4"), TestContext.Current.CancellationToken);
            _ = await settings.HandleLauncherHandoffFailureAsync(TestContext.Current.CancellationToken);
            Assert.True(settings.RetryPendingActivationCommand.CanExecute(null));
        }
        VersionManagerState before = experience.Current.State!;
        shell.OpenSettingsCommand.Execute(null);
        SettingsSection editor = toolchain ? SettingsSection.Toolchain : SettingsSection.EventBufferFormat;
        settings.SelectSectionCommand.Execute(editor);
        if (toolchain)
        {
            await settings.ToolchainLoadTask;
            settings.SelectToolchainCandidateCommand.Execute(runtime.Verified);
        }
        else
        {
            await settings.EventBufferFormatLoadTask;
            Assert.Single(settings.EventBufferFormatRows).AliasName = "Unpublished";
        }

        settings.SelectSectionCommand.Execute(SettingsSection.Version);
        await settings.WhenOperationsIdleAsync();
        if (action == "Retry")
        {
            await settings.RetryPendingActivationCommand.ExecuteAsync(null);
            Assert.True(settings.CanRetryPendingActivation);
            Assert.NotNull(before.PendingActivation);
            Assert.Equal(before.PendingActivation, experience.Current.State!.PendingActivation);
            _ = Assert.Single(experience.Activations);
        }
        else
        {
            if (action == "Install")
            {
                await settings.RunVersionSelfTestCommand.ExecuteAsync(null);
                Assert.NotEmpty(settings.VersionOperationStatus);
            }
            SettingsVersionRowViewModel target = Assert.Single(settings.VersionRows,
                row => action == "Install" ? row.IsAvailable : row.IsLastKnownGood);
            settings.RequestVersionPrimaryActionCommand.Execute(target);
            await settings.ConfirmVersionActionCommand.ExecuteAsync(null);
            if (action == "Install")
            {
                Assert.Equal([target.Version], experience.Installations);
                Assert.Equal(shell.Text.Format("VersionInstalled", target.Version), settings.VersionOperationStatus);
                Assert.Equal(SettingsVersionPrimaryAction.Switch,
                    Assert.Single(settings.VersionRows, row => row.Version == target.Version).PrimaryAction);
            }
            Assert.Empty(experience.Activations);
        }

        Assert.Equal(WindowClosePhase.Open, window.ClosePhase);
        Assert.Equal(0, handoff.Attempts);
        Assert.True(shell.IsSettingsModalOpen);
        Assert.Equal(editor, settings.SelectedSection);
        if (toolchain)
        {
            Assert.True(settings.IsToolchainCloseConfirmationOpen);
            Assert.True(settings.HasToolchainUnsavedChanges);
            Assert.Equal(runtime.Verified.Identity!.Path, settings.ToolchainSource);
        }
        else
        {
            Assert.True(settings.IsEventBufferFormatCloseConfirmationOpen);
            Assert.True(settings.HasEventBufferFormatUnsavedChanges);
            Assert.Equal("Unpublished", Assert.Single(settings.EventBufferFormatRows).AliasName);
        }
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        string expected = language == "Traditional Chinese"
            ? "將捨棄草稿，之後請再切換一次版本。"
            : "Your draft will be discarded. Then start the version change again.";
        Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(),
            block => block.IsEffectivelyVisible && block.Text == expected);
        await ReportControlTestHost.CloseAndFlushAsync(window);
    }

    private static PresentationHostServices CreateDraftServices(
        ToolchainUiSession runtime, RecordingVersionExperience? experience, RecordingStableLauncherHandoff? handoff)
    {
        PresentationHostServices host = PresentationTestHost.CreateServices("0.10.5");
        return new PresentationHostServices(host.Composition, host.FileReveal, host.SupportMatrix,
            host.SystemInformation, host.SystemDiagnosticsExporter, host.RawBinaryEditorFileSessions,
            host.CanonicalCatalogLoader, host.ExternalEnvironmentLoader, host.LocalFiles, host.LocalStateDirectory,
            experience, null, handoff, host.EventBufferFormatConfigurationSessionFactory,
            _ => Task.FromResult<IToolchainRuntimeConfigurationSession>(runtime));
    }

    /// <summary>With no files selected, cancelling Exit preserves the alias and confirming exits in one step.</summary>
    [AvaloniaFact]
    public async Task ExitWithoutFilesPreservesUnsavedAliasUntilConfirmed()
    {
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            PresentationTestHost.CreateServices("0.10.5"), ShellPreferenceSnapshot.Default);
        MainWindowViewModel shell = await ShowSmallWindowAsync(window);
        shell.OpenSettingsCommand.Execute(null);
        shell.Settings.SelectSectionCommand.Execute(SettingsSection.EventBufferFormat);
        await shell.Settings.EventBufferFormatLoadTask;
        Assert.Single(shell.Settings.EventBufferFormatRows).AliasName = "Unpublished";
        Assert.False(shell.HasSelectedFiles);
        TaskCompletionSource closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        window.Closed += (_, _) => _ = closed.TrySetResult();
        // Settings takes its initial focus in a posted job, which has run before a user can close the window.
        Dispatcher.UIThread.RunJobs();

        window.Close();
        Assert.True(shell.Navigation.IsExitConfirmationOpen);
        (Button cancel, _) = HexEditorDiscardConfirmationTests.FindDialogButtons(window);
        Assert.Equal("Discard unsaved changes?", shell.Navigation.ConfirmationTitle);
        Assert.Equal("Unsaved Settings changes will be lost.", shell.Navigation.ConfirmationDetail);
        Assert.True(cancel.IsFocused);
        HexEditorDiscardConfirmationTests.Press(window, cancel);
        Assert.Equal(WindowClosePhase.Open, window.ClosePhase);
        Assert.False(shell.Navigation.IsNavigationClearConfirmationOpen);
        Assert.True(shell.IsSettingsModalOpen);
        Assert.Equal("Unpublished", Assert.Single(shell.Settings.EventBufferFormatRows).AliasName);

        window.Close();
        (_, Button exit) = HexEditorDiscardConfirmationTests.FindDialogButtons(window);
        HexEditorDiscardConfirmationTests.Press(window, exit);
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    /// <summary>After cancelling Exit and discarding the Toolchain change, no draft or file needs confirmation.</summary>
    [AvaloniaFact]
    public async Task ExitWithoutFilesStopsAskingAfterToolchainDraftIsDiscarded()
    {
        var runtime = new ToolchainUiSession();
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            CreateDraftServices(runtime, null, null), ShellPreferenceSnapshot.Default with { Language = "Traditional Chinese" });
        MainWindowViewModel shell = await ShowSmallWindowAsync(window);
        shell.OpenSettingsCommand.Execute(null);
        shell.Settings.SelectSectionCommand.Execute(SettingsSection.Toolchain);
        await shell.Settings.ToolchainLoadTask;
        shell.Settings.SelectToolchainCandidateCommand.Execute(runtime.Verified);
        Assert.False(shell.HasSelectedFiles);

        window.Close();
        Assert.True(shell.Navigation.IsExitConfirmationOpen);
        (Button cancel, _) = HexEditorDiscardConfirmationTests.FindDialogButtons(window);
        Assert.Equal("捨棄未儲存的變更？", shell.Navigation.ConfirmationTitle);
        Assert.Equal("「設定」中未儲存的變更將會遺失。", shell.Navigation.ConfirmationDetail);
        HexEditorDiscardConfirmationTests.Press(window, cancel);
        Assert.True(shell.IsSettingsModalOpen);
        Assert.Equal(runtime.Verified.Identity!.Path, shell.Settings.ToolchainSource);
        await shell.Settings.DiscardToolchainChangesCommand.ExecuteAsync(null);
        Assert.False(shell.Settings.HasToolchainUnsavedChanges);

        TaskCompletionSource closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        window.Closed += (_, _) => _ = closed.TrySetResult();
        window.Close();
        Assert.False(shell.Navigation.IsNavigationClearConfirmationOpen);
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    /// <summary>Deleting the text typed into an initially blank alias restores the saved draft state.</summary>
    [Fact]
    public async Task ClearingInitiallyNullAliasLeavesNoUnsavedChanges()
    {
        SettingsViewModel settings = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5"), ShellPreferenceSnapshot.Default).Settings;
        settings.SelectSectionCommand.Execute(SettingsSection.EventBufferFormat);
        await settings.EventBufferFormatLoadTask;
        EventBufferFormatDraftRowViewModel row = Assert.Single(settings.EventBufferFormatRows);
        Assert.Null(row.AliasName);
        row.AliasName = "Temporary";
        Assert.True(settings.HasEventBufferFormatUnsavedChanges);
        row.AliasName = string.Empty;
        Assert.False(settings.HasEventBufferFormatUnsavedChanges);
    }

    /// <summary>Switch asks about the alias first. Only a new switch after discarding it may ask about Hex edits.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SwitchAsksAboutSettingsBeforeHexEdits(bool discard)
    {
        using var workspace = TempWorkspace.Create("version-draft-hex");
        var experience = new RecordingVersionExperience(Snapshot(false));
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            PresentationTestHost.CreateServices("0.10.5", experience), ShellPreferenceSnapshot.Default);
        MainWindowViewModel shell = await ShowSmallWindowAsync(window);
        HexEditorWorkspaceViewModel editor = await HexEditorDiscardConfirmationTests.OpenDirtyDocumentAsync(
            shell, workspace.Write("source.bin", [0x10]));
        SettingsViewModel settings = shell.Settings;
        VersionManagerState before = experience.Current.State!;
        shell.OpenSettingsCommand.Execute(null);
        settings.SelectSectionCommand.Execute(SettingsSection.EventBufferFormat);
        await settings.EventBufferFormatLoadTask;
        Assert.Single(settings.EventBufferFormatRows).AliasName = "Unpublished";

        await PressVersionActionAsync(window, settings, SettingsVersionPrimaryAction.Switch);
        Assert.True(settings.IsEventBufferFormatCloseConfirmationOpen);
        Assert.False(shell.Navigation.IsNavigationClearConfirmationOpen);
        Assert.Empty(experience.Activations);
        Button answer = Assert.Single(window.GetVisualDescendants().OfType<Button>(), button =>
            button.IsEffectivelyVisible && button.Command ==
                (discard ? settings.ConfirmEventBufferFormatCloseCommand : settings.CancelEventBufferFormatCloseCommand));
        HexEditorDiscardConfirmationTests.Press(window, answer);

        Assert.False(settings.IsEventBufferFormatCloseConfirmationOpen);
        Assert.False(shell.Navigation.IsNavigationClearConfirmationOpen);
        Assert.Equal(before.ActiveVersion, experience.Current.State!.ActiveVersion);
        Assert.True(editor.HasUnsavedChanges);
        Assert.Empty(experience.Activations);
        if (discard)
        {
            Assert.False(settings.HasEventBufferFormatUnsavedChanges);
            Assert.False(shell.IsSettingsModalOpen);
            shell.OpenSettingsCommand.Execute(null);
            await PressVersionActionAsync(window, settings, SettingsVersionPrimaryAction.Switch);
            Task change = settings.ConfirmVersionActionCommand.ExecutionTask!;
            (Button keep, _) = HexEditorDiscardConfirmationTests.FindDialogButtons(window);
            Assert.Equal(shell.Text.HexEditorDiscardTitle, shell.Navigation.ConfirmationTitle);
            Assert.Empty(experience.Activations);
            HexEditorDiscardConfirmationTests.Press(window, keep);
            await change.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.True(editor.HasUnsavedChanges);
            Assert.Empty(experience.Activations);
        }
        else
        {
            Assert.True(shell.IsSettingsModalOpen);
            Assert.True(settings.HasEventBufferFormatUnsavedChanges);
            Assert.Equal("Unpublished", Assert.Single(settings.EventBufferFormatRows).AliasName);
        }
        await ReportControlTestHost.CloseAndFlushAsync(window);
    }

    /// <summary>Finishing an install leaves focus on Exit. After Cancel, Tab reaches the pending draft question.</summary>
    [AvaloniaFact]
    public async Task InstallFinishingWithUnsavedAliasKeepsFocusOnExit()
    {
        using var workspace = TempWorkspace.Create("version-draft-exit");
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        VersionManagementSnapshot initial = AutomaticUpdate(Snapshot(false)) with { ShouldPromptForUpdate = false };
        var experience = new RecordingVersionExperience(initial) { InstallRelease = release.Task };
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            PresentationTestHost.CreateServices("0.10.5", experience), ShellPreferenceSnapshot.Default);
        MainWindowViewModel shell = await ShowSmallWindowAsync(window);
        _ = await HexEditorDiscardConfirmationTests.OpenDirtyDocumentAsync(shell, workspace.Write("source.bin", [0x10]));
        SettingsViewModel settings = shell.Settings;
        shell.OpenSettingsCommand.Execute(null);
        await PressVersionActionAsync(window, settings, SettingsVersionPrimaryAction.Install);
        Task install = settings.ConfirmVersionActionCommand.ExecutionTask!;
        Assert.False(install.IsCompleted);
        settings.SelectSectionCommand.Execute(SettingsSection.EventBufferFormat);
        await settings.EventBufferFormatLoadTask;
        window.UpdateLayout();
        TextBox alias = Assert.Single(window.GetVisualDescendants().OfType<TextBox>(),
            box => box.IsEffectivelyVisible && box.DataContext is EventBufferFormatDraftRowViewModel);
        Assert.True(alias.Focus());
        alias.SelectAll();
        window.KeyTextInput("Unpublished");
        Assert.True(settings.HasEventBufferFormatUnsavedChanges);

        window.Close();
        (Button cancel, _) = HexEditorDiscardConfirmationTests.FindDialogButtons(window);
        Assert.True(shell.Navigation.IsExitConfirmationOpen);
        Assert.Equal("source.bin · Hex Editor changes: not saved\n" +
            "Unsaved Settings changes will be lost.\n" +
            "Choose Cancel or Exit. Your source files will be kept.", shell.Navigation.ConfirmationDetail);
        shell.SelectedLanguage = "Traditional Chinese";
        string[] lines = shell.Navigation.ConfirmationDetail.Split('\n');
        Assert.Equal(3, lines.Length);
        Assert.Equal(shell.Text.ExitSettingsDetail, lines[1]);
        Assert.Equal(shell.Text.ExitTitle, shell.Navigation.ConfirmationTitle);
        Assert.StartsWith("請選「取消」", lines[2], StringComparison.Ordinal);
        Assert.True(cancel.IsFocused);
        release.SetResult();
        await install.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();
        Assert.True(settings.IsEventBufferFormatCloseConfirmationOpen);
        Assert.True(shell.Navigation.IsExitConfirmationOpen);
        Assert.True(cancel.IsFocused);
        Assert.Empty(experience.Activations);

        HexEditorDiscardConfirmationTests.Press(window, cancel);
        Assert.False(shell.Navigation.IsExitConfirmationOpen);
        Assert.True(settings.IsEventBufferFormatCloseConfirmationOpen);
        Button keep = Assert.Single(window.GetVisualDescendants().OfType<Button>(), button =>
            button.IsEffectivelyVisible && button.Command == settings.CancelEventBufferFormatCloseCommand);
        window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
        Assert.True(keep.IsFocused);
        await ReportControlTestHost.CloseAndFlushAsync(window);
    }

    /// <summary>An update found in the background does not take focus from the exit question.</summary>
    [AvaloniaFact]
    public async Task DiscoveryKeepsFocusOnExitQuestion()
    {
        using var workspace = TempWorkspace.Create("version-discovery-exit");
        VersionManagementSnapshot update = AutomaticUpdate(Snapshot(false));
        var experience = new RecordingVersionExperience(update with { ShouldPromptForUpdate = false });
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            PresentationTestHost.CreateServices("0.10.5", experience), ShellPreferenceSnapshot.Default);
        MainWindowViewModel shell = await ShowSmallWindowAsync(window);
        _ = await HexEditorDiscardConfirmationTests.OpenDirtyDocumentAsync(shell, workspace.Write("source.bin", [0x10]));
        SettingsViewModel settings = shell.Settings;
        shell.OpenSettingsCommand.Execute(null);
        settings.SelectSectionCommand.Execute(SettingsSection.Version);
        await settings.WhenOperationsIdleAsync();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        window.Close();
        (Button cancel, _) = HexEditorDiscardConfirmationTests.FindDialogButtons(window);
        Assert.True(cancel.IsFocused);

        settings.ApplyVersionSnapshot(update);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Assert.True(settings.IsVersionConfirmationOpen);
        Assert.True(cancel.IsFocused);
        HexEditorDiscardConfirmationTests.Press(window, cancel);
        await ReportControlTestHost.CloseAndFlushAsync(window);
    }

    private static async Task PressVersionActionAsync(
        MainWindow window, SettingsViewModel settings, SettingsVersionPrimaryAction action)
    {
        settings.SelectSectionCommand.Execute(SettingsSection.Version);
        await settings.WhenOperationsIdleAsync();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Button primary = window.GetVisualDescendants().OfType<Button>().First(button =>
            button.IsEffectivelyVisible && button.Command == settings.RequestVersionPrimaryActionCommand &&
            button.CommandParameter is SettingsVersionRowViewModel row && row.PrimaryAction == action);
        HexEditorDiscardConfirmationTests.Press(window, primary);
        Button confirm = Assert.Single(window.GetVisualDescendants().OfType<Button>(), button =>
            button.IsEffectivelyVisible && button.Command == settings.ConfirmVersionActionCommand);
        HexEditorDiscardConfirmationTests.Press(window, confirm);
    }

    /// <summary>An active Launcher blocks deletion even for an older application version.</summary>
    [Theory]
    [InlineData("English", "The Launcher still needs this version.\nReopen NVT FW Combiner through the Launcher.")]
    [InlineData("Traditional Chinese", "啟動器仍需要這個版本。\n請透過啟動器重新開啟 NVT FW Combiner。")]
    public async Task LauncherOwnerExplainsWhyDeletionIsBlocked(string language, string expected)
    {
        VersionManagementSnapshot initial = Snapshot(retentionReviewDue: true);
        var experience = new RecordingVersionExperience(initial)
        {
            DeleteResult = new(new(ManagedVersionDeleteBlock.LauncherOwner, false),
                VersionDeleteOperationIssue.PolicyBlocked, null, initial),
        };
        SettingsViewModel settings = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", experience),
            ShellPreferenceSnapshot.Default with { Language = language }).Settings;
        settings.ApplyVersionSnapshot(initial);
        settings.RequestDeleteVersionCommand.Execute(Assert.Single(settings.VersionRows, row => row.VersionLabel == "0.10.3"));

        await settings.ConfirmVersionActionCommand.ExecuteAsync(null);

        Assert.False(settings.IsVersionConfirmationOpen);
        Assert.Equal(expected, settings.VersionOperationStatus);
        Assert.Contains(settings.VersionRows, row => row.VersionLabel == "0.10.3");
        Assert.DoesNotContain("Delete any", settings.RetentionReviewMessage, StringComparison.Ordinal);
    }

    /// <summary>Losing a Launcher fallback leaves the separate application rollback target intact.</summary>
    [Fact]
    public async Task LauncherRollbackWarningNamesOnlyItsOwnFallback()
    {
        VersionManagementSnapshot initial = Snapshot(retentionReviewDue: false);
        var experience = new RecordingVersionExperience(initial)
        {
            DeleteResult = new(new(ManagedVersionDeleteBlock.None, true),
                VersionDeleteOperationIssue.RollbackConfirmationRequired, null, initial),
        };
        SettingsViewModel settings = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", experience), ShellPreferenceSnapshot.Default).Settings;
        settings.ApplyVersionSnapshot(initial);
        settings.RequestDeleteVersionCommand.Execute(Assert.Single(settings.VersionRows, row => row.VersionLabel == "0.10.3"));

        await settings.ConfirmVersionActionCommand.ExecuteAsync(null);

        Assert.True(settings.IsVersionConfirmationOpen);
        Assert.True(settings.IsVersionConfirmationDestructive);
        Assert.Empty(settings.VersionOperationStatus);
        Assert.Equal("The Launcher will no longer be able to roll back to version 0.10.3. Cancel to keep it.",
            settings.VersionConfirmationDetail);
        Assert.Equal("0.10.4", Assert.Single(settings.VersionRows, row => row.IsLastKnownGood).VersionLabel);
        Assert.Equal([false], experience.DeleteConfirmations);
    }

    /// <summary>Discovery leaves the source editor in place until the user asks to install the same update.</summary>
    [AvaloniaFact]
    public async Task DiscoveryPreservesSourceFocusAndScrollUntilInstallIsRequested()
    {
        VersionManagementSnapshot update = AutomaticUpdate(Snapshot(false, @"C:\updates"));
        var experience = new RecordingVersionExperience(update with { ShouldPromptForUpdate = false });
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            PresentationTestHost.CreateServices("0.10.5", experience), ShellPreferenceSnapshot.Default);
        MainWindowViewModel shell = await ShowSmallWindowAsync(window);
        SettingsViewModel settings = shell.Settings;
        shell.OpenSettingsCommand.Execute(null);
        settings.SelectSectionCommand.Execute(SettingsSection.Version);
        await settings.WhenOperationsIdleAsync();
        settings.BeginEditUpdateSourceCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Border editor = Assert.Single(window.GetVisualDescendants().OfType<Border>(),
            border => border.Classes.Contains("versionSourceEditor"));
        TextBox source = Assert.Single(editor.GetVisualDescendants().OfType<TextBox>());
        ScrollViewer viewport = editor.GetVisualAncestors().OfType<ScrollViewer>().First();
        Assert.True(source.Focus(NavigationMethod.Tab));
        source.SelectAll();
        window.KeyTextInput(@"C:\draft");
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Vector offset = viewport.Offset;

        settings.ApplyVersionSnapshot(update);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Assert.True(settings.IsVersionConfirmationOpen);
        Assert.True(source.IsFocused);
        Assert.Equal(offset, viewport.Offset);
        Assert.Equal(@"C:\draft", settings.UpdateSourceDraft);

        settings.RequestVersionPrimaryActionCommand.Execute(settings.VerifiedCandidateRow);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Button cancel = Assert.Single(window.GetVisualDescendants().OfType<Button>(),
            button => button.Command == settings.CancelVersionConfirmationCommand);
        Assert.True(cancel.IsFocused);
        AssertInSettingsViewport(cancel);
        await ReportControlTestHost.CloseAndFlushAsync(window);
    }

    /// <summary>Each new question scrolls into the small window with Cancel focused, including the rollback warning.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task VersionQuestionsFocusCancelInsideTheViewport(bool discovery)
    {
        var experience = new RecordingVersionExperience(AutomaticUpdate(Snapshot(false, @"C:\updates")) with
        {
            ShouldPromptForUpdate = discovery,
        });
        _ = await experience.DeleteAsync(ManagedAppVersion.Parse("0.10.2"), false, TestContext.Current.CancellationToken);
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            PresentationTestHost.CreateServices("0.10.5", experience), ShellPreferenceSnapshot.Default);
        MainWindowViewModel shell = await ShowSmallWindowAsync(window);
        SettingsViewModel settings = shell.Settings;
        if (!discovery)
        {
            shell.OpenSettingsCommand.Execute(null);
            settings.SelectSectionCommand.Execute(SettingsSection.Version);
            await settings.WhenOperationsIdleAsync();
        }
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(new Size(940, 640), window.ClientSize);
        if (!discovery)
        {
            Button banner = Assert.Single(window.GetVisualDescendants().OfType<Button>(),
                button => button.Classes.Contains("versionInstallAction"));
            HexEditorDiscardConfirmationTests.Press(window, banner);
        }
        Button cancel = Assert.Single(window.GetVisualDescendants().OfType<Button>(),
            button => button.Command == settings.CancelVersionConfirmationCommand);
        Button confirm = Assert.Single(window.GetVisualDescendants().OfType<Button>(),
            button => button.Command == settings.ConfirmVersionActionCommand);
        AssertQuestionVisible();
        string installTitle = settings.VersionConfirmationTitle;
        cancel.GetVisualAncestors().OfType<ScrollViewer>().First().Offset = default;
        window.UpdateLayout();
        Button switchVersion = Assert.Single(window.GetVisualDescendants().OfType<Button>(), button =>
            button.Command == settings.RequestVersionPrimaryActionCommand &&
            button.DataContext is SettingsVersionRowViewModel { IsLastKnownGood: true });
        HexEditorDiscardConfirmationTests.Press(window, switchVersion);
        Assert.NotEqual(installTitle, settings.VersionConfirmationTitle);
        AssertQuestionVisible();
        HexEditorDiscardConfirmationTests.Press(window, cancel);

        Button delete = Assert.Single(window.GetVisualDescendants().OfType<Button>(), button =>
            button.Command == settings.RequestDeleteVersionCommand &&
            button.DataContext is SettingsVersionRowViewModel { IsLastKnownGood: true });
        HexEditorDiscardConfirmationTests.Press(window, delete);
        AssertQuestionVisible();
        string firstTitle = settings.VersionConfirmationTitle;
        HexEditorDiscardConfirmationTests.Press(window, confirm);
        Assert.NotEqual(firstTitle, settings.VersionConfirmationTitle);
        AssertQuestionVisible();
        await ReportControlTestHost.CloseAndFlushAsync(window);

        void AssertQuestionVisible()
        {
            window.UpdateLayout();
            Assert.True(cancel.IsFocused);
            AssertInSettingsViewport(cancel);
            AssertInSettingsViewport(confirm);
        }
    }

    private static async Task<MainWindowViewModel> ShowSmallWindowAsync(MainWindow window)
    {
        window.Show();
        window.WindowState = WindowState.Normal;
        window.Width = 940;
        window.Height = 640;
        await window.StartupWork;
        return Assert.IsType<MainWindowViewModel>(window.DataContext);
    }

    private static void AssertInSettingsViewport(Control control)
    {
        Assert.True(control.IsEffectivelyVisible);
        ScrollContentPresenter viewport = control.GetVisualAncestors().OfType<ScrollContentPresenter>().First();
        Point origin = control.TranslatePoint(default, viewport)!.Value;
        Assert.InRange(origin.X, 0, viewport.Bounds.Width - control.Bounds.Width);
        Assert.InRange(origin.Y, 0, viewport.Bounds.Height - control.Bounds.Height);
    }

    /// <summary>Opening Version from discovery keeps the automatic result until an explicit check.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DiscoveryOpensVersionWithoutRequestingManualResults(bool retentionOnly)
    {
        VersionManagementSnapshot initial = Snapshot(retentionOnly, @"C:\updates");
        VersionManagementSnapshot automatic = retentionOnly ? initial : AutomaticUpdate(initial);
        UpdateCatalogVersionSnapshot newer = CatalogVersion("0.10.7");
        VersionManagementSnapshot manual = initial with
        {
            Catalog = UpdateCatalogFixtures.Catalog([newer, CatalogVersion("0.10.6")]),
            VerifiedCandidate = new(newer.Version, newer.Identity, newer.ReleaseNotes),
            SourceStatus = VersionSourceStatus.Connected,
        };
        var experience = new RecordingVersionExperience(manual) { AutomaticCheckResult = automatic };
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            PresentationTestHost.CreateServices("0.10.5", experience), ShellPreferenceSnapshot.Default);
        MainWindowViewModel shell = Assert.IsType<MainWindowViewModel>(window.DataContext);

        await window.RunVersionDiscoveryAfterReadyAsync(TestContext.Current.CancellationToken);
        await shell.Settings.WhenOperationsIdleAsync();

        Assert.True(shell.IsSettingsModalOpen);
        Assert.True(shell.Settings.IsVersionSelected);
        Assert.Equal(1, experience.Checks);
        Assert.Equal(!retentionOnly, shell.Settings.IsVersionConfirmationOpen);
        Assert.DoesNotContain(shell.Settings.VersionRows, row => row.Version == newer.Version);

        await shell.Settings.CheckNowCommand.ExecuteAsync(null);

        Assert.Equal(2, experience.Checks);
        Assert.Equal(newer.Version, shell.Settings.VerifiedCandidateRow!.Version);
        shell.Settings.SelectSectionCommand.Execute(SettingsSection.Preferences);
        shell.Settings.SelectSectionCommand.Execute(SettingsSection.Version);
        await shell.Settings.WhenOperationsIdleAsync();
        Assert.Equal(3, experience.Checks);
    }

    /// <summary>Every fixed Version binding gets its translated text and a change notice.</summary>
    [Fact]
    public void LanguageChangeUpdatesAllVersionPageLabels()
    {
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel();
        shell.OpenDiscoveredVersion();
        SettingsViewModel page = shell.Settings;
        List<string?> changed = [];
        page.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        shell.SelectedLanguage = "Traditional Chinese";

        Check(nameof(page.VersionNavigationLabel), "版本", page.VersionNavigationLabel);
        Check(nameof(page.CurrentVersionHeading), "目前版本", page.CurrentVersionHeading);
        Check(nameof(page.UpdateSourceHeading), "更新來源", page.UpdateSourceHeading);
        Check(nameof(page.EditSourceLabel), "編輯", page.EditSourceLabel);
        Check(nameof(page.BrowseSourceLabel), "瀏覽", page.BrowseSourceLabel);
        Check(nameof(page.CheckNowLabel), "立即檢查", page.CheckNowLabel);
        Check(nameof(page.RunVersionSelfTestLabel), "執行自我測試", page.RunVersionSelfTestLabel);
        Check(nameof(page.ConfirmLabel), "確認", page.ConfirmLabel);
        Check(nameof(page.CancelLabel), "取消", page.CancelLabel);
        Check(nameof(page.AvailableVersionsHeading), "可用版本", page.AvailableVersionsHeading);
        Check(nameof(page.VersionColumnLabel), "版本", page.VersionColumnLabel);
        Check(nameof(page.StatusColumnLabel), "狀態", page.StatusColumnLabel);
        Check(nameof(page.PublishedColumnLabel), "發布日期", page.PublishedColumnLabel);
        Check(nameof(page.ActionColumnLabel), "動作", page.ActionColumnLabel);
        Check(nameof(page.KeepAllVersionsLabel), "全部保留", page.KeepAllVersionsLabel);
        Check(nameof(page.RetryPendingActivationLabel), "重試", page.RetryPendingActivationLabel);
        Check(nameof(page.ViewReleaseNotesLabel), "檢視版本說明", page.ViewReleaseNotesLabel);
        Check(nameof(page.InstallUpdateLabel), "安裝更新", page.InstallUpdateLabel);

        void Check(string property, string expected, string actual)
        {
            Assert.Contains(property, changed);
            Assert.Equal(expected, actual);
        }
    }

    /// <summary>Only fresh discovery can ask again after the user dismisses an update.</summary>
    [Fact]
    public async Task LanguageChangeKeepsUpdateDismissedUntilCheckNowFindsANewerVersion()
    {
        VersionManagementSnapshot initial = Snapshot(false, @"C:\updates");
        var experience = new RecordingVersionExperience(AutomaticUpdate(initial),
            manualCheckResult: AutomaticUpdate(initial, "0.10.7"));
        MainWindowViewModel shell = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", experience), ShellPreferenceSnapshot.Default);
        shell.Settings.ApplyVersionSnapshot(experience.Current);
        shell.OpenDiscoveredVersion();
        Assert.True(shell.Settings.IsVersionSelected);
        Assert.True(shell.Settings.IsVersionConfirmationOpen);
        shell.Settings.CancelVersionConfirmationCommand.Execute(null);

        shell.SelectedLanguage = "Traditional Chinese";

        Assert.False(shell.Settings.IsVersionConfirmationOpen);
        Assert.Equal("0.10.6", shell.Settings.VerifiedCandidateRow!.VersionLabel);
        await shell.Settings.CheckNowCommand.ExecuteAsync(null);
        Assert.True(shell.Settings.IsVersionConfirmationOpen);
        Assert.Equal("0.10.7", shell.Settings.VerifiedCandidateRow!.VersionLabel);
        Assert.Equal(shell.Text.Format("VersionInstallTitle", "0.10.7"), shell.Settings.VersionConfirmationTitle);
    }

    /// <summary>Translating a pending switch notice preserves the catalog returned after recovery.</summary>
    [Fact]
    public async Task LanguageChangeKeepsCheckNowRowsAfterDeferredRecovery()
    {
        VersionManagementSnapshot initial = Snapshot(false, @"C:\updates");
        initial = initial with
        {
            State = VersionActivationPolicy.BeginActivation(initial.State!, ManagedAppVersion.Parse("0.10.4")),
        };
        var experience = new RecordingVersionExperience(initial,
            manualCheckResult: AutomaticUpdate(initial) with { ShouldPromptForUpdate = false });
        MainWindowViewModel shell = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", experience), ShellPreferenceSnapshot.Default);
        shell.OpenSettingsCommand.Execute(null);
        bool mayPublish = false;
        shell.Settings.SetWindowPublication(() => mayPublish);
        _ = await shell.Settings.HandleLauncherHandoffFailureAsync(TestContext.Current.CancellationToken);
        Assert.Empty(shell.Settings.VersionRows);
        mayPublish = true;
        shell.Settings.PublishPendingRecoveryStatus();
        Assert.Contains(shell.Settings.VersionRows, row => row.IsActive);

        await shell.Settings.CheckNowCommand.ExecuteAsync(null);
        Assert.Equal("0.10.6", shell.Settings.VerifiedCandidateRow!.VersionLabel);
        string[] checkedVersions = [.. shell.Settings.VersionRows.Select(row => row.VersionLabel)];
        shell.SelectedLanguage = "Traditional Chinese";

        Assert.Equal(checkedVersions, shell.Settings.VersionRows.Select(row => row.VersionLabel));
        Assert.Equal("0.10.6", shell.Settings.VerifiedCandidateRow!.VersionLabel);
        Assert.Equal(shell.Text.Get("VersionPendingKept"), shell.Settings.PendingRecoveryMessage);
        Assert.True(shell.Settings.CanRetryPendingActivation);
    }

    /// <summary>Reopening Settings from the gear with a reminder due runs one manual check.</summary>
    [AvaloniaFact]
    public async Task GearReopensVersionWithOneManualCheckWhenRetentionIsDue()
    {
        VersionManagementSnapshot initial = Snapshot(retentionReviewDue: true, updateSource: @"C:\updates");
        var experience = new RecordingVersionExperience(AutomaticUpdate(initial) with { ShouldPromptForUpdate = false })
        {
            AutomaticCheckResult = initial,
        };
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            PresentationTestHost.CreateServices("0.10.5", experience), ShellPreferenceSnapshot.Default);
        window.Show();
        await window.StartupWork;
        MainWindowViewModel shell = Assert.IsType<MainWindowViewModel>(window.DataContext);
        Assert.True(shell.Settings.HasRetentionReview);
        Assert.Null(shell.Settings.VerifiedCandidateRow);
        Assert.Equal(1, experience.Checks);
        shell.CloseSettingsCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();

        HexEditorDiscardConfirmationTests.Press(window, window.FindControl<Button>("SettingsUtilityButton")!);
        await shell.Settings.WhenOperationsIdleAsync();

        Assert.True(shell.IsSettingsModalOpen);
        Assert.True(shell.Settings.IsVersionSelected);
        Assert.Equal(2, experience.Checks);
        Assert.Equal("0.10.6", shell.Settings.VerifiedCandidateRow!.VersionLabel);
        await ReportControlTestHost.CloseAndFlushAsync(window);
    }

    /// <summary>Check now keeps consent tied to the selected version and drops it when the package disappears.</summary>
    [Theory]
    [InlineData("0.10.7")]
    [InlineData(null)]
    public async Task WithdrawnPackageCancelsInstallConfirmation(string? replacement)
    {
        VersionManagementSnapshot initial = Snapshot(false, @"C:\updates");
        VersionManagementSnapshot refreshed = replacement is null ? initial with { SourceStatus = VersionSourceStatus.Offline }
            : initial with { Catalog = UpdateCatalogFixtures.Catalog([CatalogVersion(replacement)]), SourceStatus = VersionSourceStatus.Connected };
        var experience = new RecordingVersionExperience(refreshed);
        SettingsViewModel settings = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", experience), ShellPreferenceSnapshot.Default).Settings;
        VersionManagementSnapshot available = AutomaticUpdate(initial) with { ShouldPromptForUpdate = false };
        settings.ApplyVersionSnapshot(available);
        settings.RequestVersionPrimaryActionCommand.Execute(settings.VerifiedCandidateRow);
        settings.ApplyVersionSnapshot(available);
        Assert.True(settings.IsVersionConfirmationOpen);

        await settings.CheckNowCommand.ExecuteAsync(null);

        Assert.False(settings.IsVersionConfirmationOpen);
        await settings.ConfirmVersionActionCommand.ExecuteAsync(null);
        Assert.Empty(experience.Installations);
        Assert.Empty(experience.Activations);
    }

    /// <summary>Only a verification failure points to self-test. An unavailable package needs a fresh source check.</summary>
    [Theory]
    [InlineData("English", ManagedVersionInstallIssue.PackageUnavailable,
        "The update package is unavailable.\nVersion: 0.10.6 · a package is missing or unreadable\nCheck the update source, then select Check now.")]
    [InlineData("Traditional Chinese", ManagedVersionInstallIssue.PackageUnavailable,
        "無法取得更新套件。\n版本：0.10.6 · 套件遺失或無法讀取\n請確認更新來源，再按「立即檢查」。")]
    [InlineData("English", ManagedVersionInstallIssue.PackageMismatch,
        "Installation verification failed.\nVersion: 0.10.6 · the package contents do not match the version list\nSelect Run self-test.")]
    [InlineData("Traditional Chinese", ManagedVersionInstallIssue.PackageMismatch,
        "安裝驗證失敗。\n版本：0.10.6 · 套件內容與版本清單不符\n請按「執行自我測試」。")]
    public async Task InstallationFailureNamesThePackageProblem(string language, ManagedVersionInstallIssue issue, string expected)
    {
        VersionManagementSnapshot initial = AutomaticUpdate(Snapshot(false)) with { ShouldPromptForUpdate = false };
        RecordingVersionExperience experience = new(initial) { InstallIssue = issue };
        SettingsViewModel settings = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", experience),
            ShellPreferenceSnapshot.Default with { Language = language }).Settings;
        settings.ApplyVersionSnapshot(initial);
        settings.RequestVersionPrimaryActionCommand.Execute(settings.VerifiedCandidateRow);
        await settings.ConfirmVersionActionCommand.ExecuteAsync(null);

        Assert.Equal(expected, settings.VersionOperationStatus);
        Assert.Empty(experience.Activations);
    }

    /// <summary>A failed deletion names the selected version, even when it remains installed.</summary>
    [Fact]
    public async Task FailedDeletionNamesTheSelectedVersion()
    {
        VersionManagementSnapshot initial = Snapshot(false);
        RecordingVersionExperience experience = new(initial)
        {
            DeleteResult = new(new(ManagedVersionDeleteBlock.None, false), VersionDeleteOperationIssue.RepositoryFailure,
                ManagedVersionDeleteIssue.DeleteFailed, initial),
        };
        SettingsViewModel settings = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", experience), ShellPreferenceSnapshot.Default).Settings;
        settings.ApplyVersionSnapshot(initial);
        settings.RequestDeleteVersionCommand.Execute(Assert.Single(settings.VersionRows, row => row.VersionLabel == "0.10.3"));
        await settings.ConfirmVersionActionCommand.ExecuteAsync(null);

        Assert.Equal("The version could not be deleted.\nVersion: 0.10.3\nReopen Settings and retry the deletion.", settings.VersionOperationStatus);
    }

    /// <summary>A failed final save leaves installation and deletion unconfirmed until Version is reopened.</summary>
    [Theory]
    [InlineData("English",
        "Installation could not be confirmed.\nVersion: 0.10.6 · Status unavailable\nOpen Settings → Version before trying again.",
        "Deletion could not be confirmed.\nVersion: 0.10.3 · Status unavailable\nOpen Settings → Version before trying again.")]
    [InlineData("Traditional Chinese",
        "無法確認安裝是否完成。\n版本：0.10.6 · 無法取得狀態\n請先開啟設定 → 版本，再重試。",
        "無法確認是否已刪除版本。\n版本：0.10.3 · 無法取得狀態\n請先開啟設定 → 版本，再重試。")]
    public async Task UnconfirmedChangesPointToSettingsVersionBeforeRetry(
        string language, string expectedInstall, string expectedDelete)
    {
        VersionManagementSnapshot initial = AutomaticUpdate(Snapshot(false)) with { ShouldPromptForUpdate = false };
        var experience = new RecordingVersionExperience(initial)
        {
            InstallIssue = ManagedVersionInstallIssue.StateUnavailable,
            DeleteResult = new(new(ManagedVersionDeleteBlock.None, false), VersionDeleteOperationIssue.StateUnavailable,
                ManagedVersionDeleteIssue.None, initial),
        };
        SettingsViewModel settings = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", experience),
            ShellPreferenceSnapshot.Default with { Language = language }).Settings;
        settings.ApplyVersionSnapshot(initial);

        settings.RequestVersionPrimaryActionCommand.Execute(settings.VerifiedCandidateRow);
        await settings.ConfirmVersionActionCommand.ExecuteAsync(null);

        Assert.Equal(expectedInstall, settings.VersionOperationStatus);
        Assert.Empty(experience.Activations);
        settings.RequestDeleteVersionCommand.Execute(Assert.Single(settings.VersionRows, row => row.VersionLabel == "0.10.3"));
        await settings.ConfirmVersionActionCommand.ExecuteAsync(null);

        Assert.Equal(expectedDelete, settings.VersionOperationStatus);
        _ = Assert.Single(experience.Installations);
        Assert.Equal([false], experience.DeleteConfirmations);
    }

    /// <summary>A failed handoff reveals the recovery notice even if Escape closed Settings during installation.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedRestartReopensVersionWithRetryOnlyForConfirmedPendingState(bool unreadable)
    {
        VersionManagementSnapshot initial = AutomaticUpdate(Snapshot(false)) with { ShouldPromptForUpdate = false };
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var experience = new RecordingVersionExperience(initial) { InstallRelease = release.Task };
        var handoff = new RecordingStableLauncherHandoff(started: false);
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            PresentationTestHost.CreateServices("0.10.5", experience, handoff), ShellPreferenceSnapshot.Default);
        window.Show();
        await window.StartupWork;
        MainWindowViewModel shell = Assert.IsType<MainWindowViewModel>(window.DataContext);
        SettingsViewModel settings = shell.Settings;
        shell.OpenSettingsCommand.Execute(null);
        settings.SelectSectionCommand.Execute(SettingsSection.Version);
        await settings.WhenOperationsIdleAsync();
        settings.RequestVersionPrimaryActionCommand.Execute(settings.VerifiedCandidateRow);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Button confirm = Assert.Single(window.GetVisualDescendants().OfType<Button>(),
            button => button.Command == settings.ConfirmVersionActionCommand);
        HexEditorDiscardConfirmationTests.Press(window, confirm);
        Task install = settings.ConfirmVersionActionCommand.ExecutionTask!;
        Assert.False(install.IsCompleted);
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Assert.False(shell.IsSettingsModalOpen);
        if (unreadable)
        {
            experience.InitializeResult = initial with { State = null, StateIssue = VersionManagerStateLoadIssue.Unavailable };
        }
        release.SetResult();
        await install.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await window.CloseAttempt.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Assert.Equal(WindowClosePhase.Open, window.ClosePhase);
        Assert.Equal(1, handoff.Attempts);
        Assert.NotNull(experience.Current.State!.PendingActivation);
        Assert.Equal(unreadable ? PendingActivationRecoveryStatus.Unknown : PendingActivationRecoveryStatus.ConfirmedKept,
            settings.PendingRecoveryStatus);
        Assert.True(shell.IsSettingsModalOpen);
        Assert.True(settings.IsVersionSelected);
        Border notice = Assert.Single(window.GetVisualDescendants().OfType<Border>(), b => b.Name == "PendingRecoveryNotice");
        AssertInSettingsViewport(notice);
        Button retry = Assert.Single(notice.GetVisualDescendants().OfType<Button>());
        Assert.Equal(!unreadable, retry.IsEffectivelyVisible);
        Assert.Equal(!unreadable, settings.RetryPendingActivationCommand.CanExecute(null));
        if (!unreadable)
        {
            Assert.True(retry.IsEffectivelyEnabled);
            AssertInSettingsViewport(retry);
        }

        shell.CloseSettingsCommand.Execute(null);
        Assert.False(shell.IsSettingsModalOpen);
        shell.OpenSettingsCommand.Execute(null);
        await settings.WhenOperationsIdleAsync();
        Assert.True(shell.IsSettingsModalOpen);
        Assert.True(settings.IsVersionSelected);
        await ReportControlTestHost.CloseAndFlushAsync(window);
    }

    /// <summary>Only the repeated restart message is hidden while the pending switch notice is visible.</summary>
    [AvaloniaFact]
    public async Task FailedRestartKeepsNoticeAndShowsLaterSelfTestResult()
    {
        var experience = new RecordingVersionExperience(Snapshot(false));
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            PresentationTestHost.CreateServices("0.10.5", experience), ShellPreferenceSnapshot.Default);
        MainWindowViewModel shell = await ShowSmallWindowAsync(window);
        shell.OpenSettingsCommand.Execute(null);
        shell.Settings.SelectSectionCommand.Execute(SettingsSection.Version);
        await shell.Settings.WhenOperationsIdleAsync();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        ScrollViewer viewport = Assert.Single(window.GetVisualDescendants().OfType<ScrollViewer>(),
            scroll => scroll.Name == "SettingsContentViewport");
        viewport.ScrollToEnd();
        window.UpdateLayout();
        _ = await experience.PrepareActivationAsync(ManagedAppVersion.Parse("0.10.4"), TestContext.Current.CancellationToken);
        _ = await shell.Settings.HandleLauncherHandoffFailureAsync(TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Border notice = Assert.Single(window.GetVisualDescendants().OfType<Border>(), b => b.Name == "PendingRecoveryNotice");
        Assert.True(notice.IsEffectivelyVisible);
        AssertInSettingsViewport(notice);
        Assert.DoesNotContain(window.GetVisualDescendants().OfType<TextBlock>(),
            block => block.IsEffectivelyVisible && block.Text == shell.Settings.VersionOperationStatus);

        await shell.Settings.RunVersionSelfTestCommand.ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Assert.Contains("failed", shell.Settings.VersionOperationStatus, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(),
            block => block.IsEffectivelyVisible && block.Text == shell.Settings.VersionOperationStatus);
        Assert.True(notice.IsEffectivelyVisible);
        Assert.True(shell.Settings.CanRetryPendingActivation);

        shell.Settings.RequestVersionPrimaryActionCommand.Execute(
            Assert.Single(shell.Settings.VersionRows, row => row.IsLastKnownGood));
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Button cancel = Assert.Single(window.GetVisualDescendants().OfType<Button>(),
            button => button.Command == shell.Settings.CancelVersionConfirmationCommand);
        AssertInSettingsViewport(cancel);
        HexEditorDiscardConfirmationTests.Press(window, cancel);
        window.UpdateLayout();
        Assert.False(shell.Settings.IsVersionConfirmationOpen);
        Assert.True(notice.TranslatePoint(default, viewport)!.Value.Y < 0);

        shell.CloseSettingsCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        shell.OpenSettingsCommand.Execute(null);
        await shell.Settings.WhenOperationsIdleAsync();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        AssertInSettingsViewport(notice);
        await ReportControlTestHost.CloseAndFlushAsync(window);
    }

    /// <summary>A portable copy points to the folder that owns the settings without assuming a Launcher exists.</summary>
    [Theory]
    [InlineData("English", "Managed elsewhere",
        "Version settings belong to a copy in another folder. Run that copy, or its Launcher if it was installed.")]
    [InlineData("Traditional Chinese", "由另一份程式管理",
        "版本設定屬於另一個資料夾的程式。請改開那一份程式；如果它是安裝版，請開它的啟動器。")]
    public async Task PortableCopyPointsToTheCopyThatOwnsVersionSettings(
        string language, string expectedStatus, string expectedSummary)
    {
        var experience = new RecordingVersionExperience(Snapshot(false) with
        {
            State = null,
            StateIssue = VersionManagerStateLoadIssue.ManagedRootMismatch,
            Inventory = ManagedVersionInventory.Create([]),
        });
        SettingsViewModel settings = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", experience),
            ShellPreferenceSnapshot.Default with { Language = language }).Settings;

        await settings.RefreshVersionAsync(isAutomatic: false);

        Assert.Equal(expectedStatus, settings.CurrentStatusLabel);
        Assert.Equal(expectedSummary, settings.InventorySummary);
        Assert.Empty(settings.VersionRows);
        Assert.Empty(experience.Installations);
        Assert.Empty(experience.DeleteConfirmations);
        Assert.Empty(experience.Activations);
        Assert.Equal(0, experience.Checks);
    }

    /// <summary>The longest recovery status leaves the published date readable at the minimum window size.</summary>
    [AvaloniaTheory]
    [InlineData("English")]
    [InlineData("Traditional Chinese")]
    public async Task LongestStatusDoesNotOverlapPublishedDateAtMinimumSize(string language)
    {
        UpdateCatalogVersionSnapshot package = CatalogVersion("0.10.7");
        VersionManagementSnapshot initial = WithUnadmittedVersion(Snapshot(false, @"C:\updates"), package.Version) with
        {
            Catalog = UpdateCatalogFixtures.Catalog([package]),
            SourceStatus = VersionSourceStatus.Connected,
        };
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            PresentationTestHost.CreateServices("0.10.5", new RecordingVersionExperience(initial)),
            ShellPreferenceSnapshot.Default with { Language = language });
        window.Show();
        try
        {
            await window.StartupWork;
            window.WindowState = WindowState.Normal;
            window.Width = window.MinWidth;
            window.Height = window.MinHeight;
            MainWindowViewModel shell = Assert.IsType<MainWindowViewModel>(window.DataContext);
            shell.OpenSettingsCommand.Execute(null);
            shell.Settings.SelectSectionCommand.Execute(SettingsSection.Version);
            await shell.Settings.WhenOperationsIdleAsync();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.Equal(new Size(940, 640), window.ClientSize);
            Assert.Equal(language, shell.SelectedLanguage);
            SettingsVersionRowViewModel row = Assert.Single(shell.Settings.VersionRows, item => item.Version == package.Version);
            TextBlock status = VersionCell(window, row, "versionRowStatus");
            TextBlock published = VersionCell(window, row, "versionRowPublished");
            Assert.Equal(shell.Text.Get("VersionUnmanagedRecovery"), status.Text);
            Assert.Equal("2026-08-21", published.Text);
            Rect statusBounds = new(status.TranslatePoint(default, window)!.Value, status.Bounds.Size);
            Rect publishedBounds = new(published.TranslatePoint(default, window)!.Value, published.Bounds.Size);
            Assert.True(statusBounds.Right < publishedBounds.Left, $"Status {statusBounds}, Published {publishedBounds}");
            Assert.InRange(status.TextLayout.Width, 1, statusBounds.Width + 0.5);
            Assert.InRange(published.TextLayout.Width, 1, publishedBounds.Width + 0.5);

            Grid header = Assert.Single(window.GetVisualDescendants().OfType<Grid>(),
                grid => grid.Classes.Contains("versionTableHeader"));
            Grid rowGrid = Assert.IsType<Grid>(published.Parent);
            var expectedColumns = new ColumnDefinitions("1.1*,1.4*,1*,Auto,32,32");
            Assert.All([header, rowGrid], grid => Assert.Equal(
                expectedColumns.Select(column => column.Width), grid.ColumnDefinitions.Select(column => column.Width)));
        }
        finally
        {
            await ReportControlTestHost.CloseAndFlushAsync(window);
        }
    }

    /// <summary>After rollback the failed row stays aligned without a second Current button.</summary>
    [AvaloniaTheory]
    [InlineData("English", "Failed to start", "This version failed to start.\nVersion: 0.10.3\nUse a working version.",
        "Damaged", "This version is damaged.\nVersion: 0.10.2\nUse a working version.", "Current", "2 healthy · 2 with problems")]
    [InlineData("Traditional Chinese", "啟動失敗", "此版本啟動失敗。\n版本：0.10.3\n請改用其他正常版本。",
        "已損壞", "版本已損壞。\n版本：0.10.2\n請改用其他正常版本。", "目前版本", "2 個正常 · 2 個有問題")]
    public async Task FailedActivationDoesNotDisplayASecondCurrentButton(
        string language, string failedLabel, string failedTip, string damagedLabel, string damagedTip, string currentLabel, string summary)
    {
        VersionManagementSnapshot initial = Snapshot(false, @"C:\updates");
        ManagedAppVersion failed = ManagedAppVersion.Parse("0.10.3");
        ManagedAppVersion missing = ManagedAppVersion.Parse("0.10.2");
        var inventory = ManagedVersionInventory.Create(initial.Inventory.Versions.Select(row => row.Version == failed
            ? row with { Integrity = ManagedVersionIntegrity.Damaged, DamageReason = ManagedVersionDamageReason.FailedActivation }
            : row.Version == missing
                ? row with { Integrity = ManagedVersionIntegrity.Damaged, DamageReason = ManagedVersionDamageReason.MissingFile }
                : row));
        var experience = new RecordingVersionExperience(initial with
        {
            Inventory = inventory,
            Catalog = UpdateCatalogFixtures.Catalog([CatalogVersion("0.10.5"), CatalogVersion("0.10.3")]),
            SourceStatus = VersionSourceStatus.Connected,
        });
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            PresentationTestHost.CreateServices("0.10.5", experience), ShellPreferenceSnapshot.Default with { Language = language });
        window.Show();
        await window.StartupWork;
        MainWindowViewModel shell = Assert.IsType<MainWindowViewModel>(window.DataContext);
        shell.OpenSettingsCommand.Execute(null);
        shell.Settings.SelectSectionCommand.Execute(SettingsSection.Version);
        await shell.Settings.WhenOperationsIdleAsync();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Assert.Equal(summary, shell.Settings.InventorySummary);
        Button[] buttons = [.. window.GetVisualDescendants().OfType<Button>().Where(button =>
            button.Command == shell.Settings.RequestVersionPrimaryActionCommand && button.DataContext is SettingsVersionRowViewModel)];
        Button current = Assert.Single(buttons, button => button.IsEffectivelyVisible && button.Content is string label && label == currentLabel);
        SettingsVersionRowViewModel active = Assert.IsType<SettingsVersionRowViewModel>(current.DataContext);
        Assert.True(active.IsActive);
        Assert.False(current.IsEnabled);
        AssertBlocked(failed, failedLabel, failedTip);
        AssertBlocked(missing, damagedLabel, damagedTip);

        void AssertBlocked(ManagedAppVersion version, string label, string tip)
        {
            SettingsVersionRowViewModel damaged = Assert.Single(shell.Settings.VersionRows, row => row.Version == version);
            Assert.True(damaged.IsDamaged);
            Assert.Equal(label, damaged.StatusLabel);
            TextBlock status = Assert.Single(window.GetVisualDescendants().OfType<TextBlock>(), block =>
                ReferenceEquals(block.DataContext, damaged) && block.Classes.Contains("versionRowStatus"));
            Assert.Equal(label, status.Text);
            Assert.Equal(tip, ToolTip.GetTip(status));
            Assert.Empty(damaged.PrimaryActionLabel);
            Assert.False(damaged.HasPrimaryAction);
            Assert.False(Assert.Single(buttons, button => ReferenceEquals(button.DataContext, damaged)).IsVisible);
            Assert.Equal(Left(active, "versionRowStatus"), Left(damaged, "versionRowStatus"), 0.5);
            Assert.Equal(Left(active, "versionRowPublished"), Left(damaged, "versionRowPublished"), 0.5);
        }

        double Left(SettingsVersionRowViewModel row, string column)
        {
            return VersionCell(window, row, column).TranslatePoint(default, window)!.Value.X;
        }

        await ReportControlTestHost.CloseAndFlushAsync(window);
    }

    private static TextBlock VersionCell(Window window, SettingsVersionRowViewModel row, string column)
    {
        return Assert.Single(window.GetVisualDescendants().OfType<TextBlock>(), block =>
            ReferenceEquals(block.DataContext, row) && block.Classes.Contains(column) && block.IsEffectivelyVisible);
    }
}
