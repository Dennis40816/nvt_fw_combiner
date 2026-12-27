using Avalonia;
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
        "Installation verification failed.\nVersion: 0.10.6 · a package hash does not match the catalog\nSelect Run self-test.")]
    [InlineData("Traditional Chinese", ManagedVersionInstallIssue.PackageMismatch,
        "安裝驗證失敗。\n版本：0.10.6 · 套件雜湊與 Catalog 不符\n請按「執行自我測試」。")]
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
            TextBlock cell = Assert.Single(window.GetVisualDescendants().OfType<TextBlock>(), block =>
                ReferenceEquals(block.DataContext, row) && block.Classes.Contains(column) && block.IsEffectivelyVisible);
            return cell.TranslatePoint(default, window)!.Value.X;
        }

        await ReportControlTestHost.CloseAndFlushAsync(window);
    }
}
