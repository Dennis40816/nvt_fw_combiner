using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Coordination;
using Nvt.Core.Launcher.Integration;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using static NvtFwCombiner.UiSmoke.Tests.VersionManagementSettingsTests;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Checks Version page navigation, confirmations and results against typed service responses.</summary>
[Collection(UiAvaloniaRuntimeCollection.Name)]
public sealed class VersionPageTests
{
    /// <summary>An active Launcher blocks deletion even for an older application version.</summary>
    [Fact]
    public async Task LauncherOwnerExplainsWhyDeletionIsBlocked()
    {
        VersionManagementSnapshot initial = Snapshot(retentionReviewDue: true);
        var experience = new RecordingVersionExperience(initial)
        {
            DeleteResult = new(new(ManagedVersionDeleteBlock.LauncherOwner, false),
                VersionDeleteOperationIssue.PolicyBlocked, null, initial),
        };
        SettingsViewModel settings = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", experience), ShellPreferenceSnapshot.Default).Settings;
        settings.ApplyVersionSnapshot(initial);
        settings.RequestDeleteVersionCommand.Execute(Assert.Single(settings.VersionRows, row => row.VersionLabel == "0.10.3"));

        await settings.ConfirmVersionActionCommand.ExecuteAsync(null);

        Assert.False(settings.IsVersionConfirmationOpen);
        Assert.Equal("The Launcher still needs this version.\nReopen NVT FW Combiner through the Launcher.",
            settings.VersionOperationStatus);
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
        Assert.Equal("The Launcher will no longer be able to roll back to version 0.10.3. Cancel to keep it.",
            settings.VersionConfirmationDetail);
        Assert.Equal("0.10.4", Assert.Single(settings.VersionRows, row => row.IsLastKnownGood).VersionLabel);
        Assert.Equal([false], experience.DeleteConfirmations);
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

    /// <summary>A failed final save leaves installation and deletion unconfirmed until Version is reopened.</summary>
    [Fact]
    public async Task UnconfirmedChangesPointToSettingsVersionBeforeRetry()
    {
        VersionManagementSnapshot initial = AutomaticUpdate(Snapshot(false)) with { ShouldPromptForUpdate = false };
        var experience = new RecordingVersionExperience(initial)
        {
            InstallIssue = ManagedVersionInstallIssue.StateUnavailable,
            DeleteResult = new(new(ManagedVersionDeleteBlock.None, false), VersionDeleteOperationIssue.StateUnavailable,
                ManagedVersionDeleteIssue.None, initial),
        };
        SettingsViewModel settings = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", experience), ShellPreferenceSnapshot.Default).Settings;
        settings.ApplyVersionSnapshot(initial);

        settings.RequestVersionPrimaryActionCommand.Execute(settings.VerifiedCandidateRow);
        await settings.ConfirmVersionActionCommand.ExecuteAsync(null);

        Assert.Equal("Installation could not be confirmed.\nOpen Settings → Version before trying again.",
            settings.VersionOperationStatus);
        Assert.Empty(experience.Activations);
        settings.RequestDeleteVersionCommand.Execute(Assert.Single(settings.VersionRows, row => row.VersionLabel == "0.10.3"));
        await settings.ConfirmVersionActionCommand.ExecuteAsync(null);

        Assert.Equal("Deletion could not be confirmed.\nOpen Settings → Version before trying again.",
            settings.VersionOperationStatus);
        Assert.Single(experience.Installations);
        Assert.Equal([false], experience.DeleteConfirmations);
    }

    /// <summary>Only the repeated restart message is hidden while the pending switch notice is visible.</summary>
    [AvaloniaFact]
    public async Task FailedRestartKeepsNoticeAndShowsLaterSelfTestResult()
    {
        var experience = new RecordingVersionExperience(Snapshot(false));
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            PresentationTestHost.CreateServices("0.10.5", experience), ShellPreferenceSnapshot.Default);
        window.Show();
        await window.StartupWork;
        MainWindowViewModel shell = Assert.IsType<MainWindowViewModel>(window.DataContext);
        shell.OpenSettingsCommand.Execute(null);
        shell.Settings.SelectSectionCommand.Execute(SettingsSection.Version);
        await shell.Settings.WhenOperationsIdleAsync();
        _ = await experience.PrepareActivationAsync(ManagedAppVersion.Parse("0.10.4"), TestContext.Current.CancellationToken);
        _ = await shell.Settings.HandleLauncherHandoffFailureAsync(TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Border notice = Assert.Single(window.GetVisualDescendants().OfType<Border>(), b => b.Name == "PendingRecoveryNotice");
        Assert.True(notice.IsEffectivelyVisible);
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
        await ReportControlTestHost.CloseAndFlushAsync(window);
    }

    /// <summary>A portable copy directs users to the other installation without offering repairs or mutations.</summary>
    [Fact]
    public async Task PortableCopyPointsToTheOtherLauncher()
    {
        var experience = new RecordingVersionExperience(Snapshot(false) with
        {
            State = null,
            StateIssue = VersionManagerStateLoadIssue.ManagedRootMismatch,
            Inventory = ManagedVersionInventory.Create([]),
        });
        SettingsViewModel settings = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", experience), ShellPreferenceSnapshot.Default).Settings;

        await settings.RefreshVersionAsync(isAutomatic: false);

        Assert.Equal("Managed elsewhere", settings.CurrentStatusLabel);
        Assert.Equal("Open the Launcher in the other installation folder to manage versions.", settings.InventorySummary);
        Assert.Empty(settings.VersionRows);
        Assert.Empty(experience.Installations);
        Assert.Empty(experience.DeleteConfirmations);
        Assert.Empty(experience.Activations);
        Assert.Equal(0, experience.Checks);
    }

    /// <summary>After rollback only the active row shows Current and the failed version has no switch button.</summary>
    [AvaloniaFact]
    public async Task FailedActivationDoesNotDisplayASecondCurrentButton()
    {
        VersionManagementSnapshot initial = Snapshot(false);
        ManagedAppVersion failed = ManagedAppVersion.Parse("0.10.3");
        var inventory = ManagedVersionInventory.Create(initial.Inventory.Versions.Select(row => row.Version == failed
            ? row with { Integrity = ManagedVersionIntegrity.Damaged, DamageReason = ManagedVersionDamageReason.FailedActivation }
            : row));
        var experience = new RecordingVersionExperience(initial with { Inventory = inventory });
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            PresentationTestHost.CreateServices("0.10.5", experience), ShellPreferenceSnapshot.Default);
        window.Show();
        await window.StartupWork;
        MainWindowViewModel shell = Assert.IsType<MainWindowViewModel>(window.DataContext);
        shell.OpenSettingsCommand.Execute(null);
        shell.Settings.SelectSectionCommand.Execute(SettingsSection.Version);
        await shell.Settings.WhenOperationsIdleAsync();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        SettingsVersionRowViewModel damaged = Assert.Single(shell.Settings.VersionRows, row => row.Version == failed);
        Assert.Equal("Damaged", damaged.StatusLabel);
        Assert.Empty(damaged.PrimaryActionLabel);
        Button[] buttons = [.. window.GetVisualDescendants().OfType<Button>().Where(button =>
            button.Command == shell.Settings.RequestVersionPrimaryActionCommand && button.DataContext is SettingsVersionRowViewModel)];
        Button current = Assert.Single(buttons, button => button.IsEffectivelyVisible && button.Content is "Current");
        Assert.True(Assert.IsType<SettingsVersionRowViewModel>(current.DataContext).IsActive);
        Assert.False(current.IsEnabled);
        Assert.False(Assert.Single(buttons, button => ReferenceEquals(button.DataContext, damaged)).IsVisible);
        await ReportControlTestHost.CloseAndFlushAsync(window);
    }
}
