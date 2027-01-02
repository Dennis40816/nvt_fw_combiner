using NvtFwCombiner.TestSupport;
using UpdateSourceRegistryLoadIssue = Nvt.Core.Launcher.Integration.UpdateSourceRegistryLoadIssue;
using VersionEnvironmentSelfTestResult = Nvt.Core.Launcher.Integration.VersionEnvironmentSelfTestResult;
using VersionSourceStatus = Nvt.Core.Launcher.Integration.VersionSourceStatus;
using VersionManagementSnapshot = Nvt.Core.Launcher.Integration.VersionManagementSnapshot;
using VersionInstallOperationResult = Nvt.Core.Launcher.Integration.VersionInstallOperationResult;
using VersionDeleteOperationResult = Nvt.Core.Launcher.Integration.VersionDeleteOperationResult;
using IVersionManagementExperience = Nvt.Core.Launcher.Integration.IVersionManagementExperience;
using VersionDeleteOperationIssue = Nvt.Core.Launcher.Coordination.VersionDeleteOperationIssue;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Transport;
using InstalledVersionSnapshot = Nvt.Core.Launcher.Activation.InstalledVersionSnapshot;
using ManagedAppVersion = Nvt.Core.Launcher.Contracts.ManagedAppVersion;
using ManagedVersionAdmission = Nvt.Core.Launcher.Contracts.ManagedVersionAdmission;
using ManagedVersionAdmissionState = Nvt.Core.Launcher.Activation.ManagedVersionAdmissionState;
using ManagedVersionDamageReason = Nvt.Core.Launcher.Activation.ManagedVersionDamageReason;
using ManagedVersionDeleteBlock = Nvt.Core.Launcher.Activation.ManagedVersionDeleteBlock;
using ManagedVersionDeleteIssue = Nvt.Core.Launcher.Activation.ManagedVersionDeleteIssue;
using ManagedVersionInstallIssue = Nvt.Core.Launcher.Contracts.ManagedVersionInstallIssue;
using ManagedVersionIntegrity = Nvt.Core.Launcher.Activation.ManagedVersionIntegrity;
using ManagedVersionInventory = Nvt.Core.Launcher.Activation.ManagedVersionInventory;
using UpdateCatalogLoadIssue = Nvt.Core.Launcher.Integration.UpdateCatalogLoadIssue;
using UpdateCatalogVersionSnapshot = Nvt.Core.Launcher.Contracts.UpdateCatalogVersionSnapshot;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Exercises the Settings projection and consent flow for managed versions.</summary>
[Collection(UiAvaloniaRuntimeCollection.Name)]
public sealed partial class VersionManagementSettingsTests
{
    private const string Hash =
        "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    /// <summary>Refreshing the list never submits an in-progress source edit.</summary>
    [Fact]
    public async Task CheckNowPreservesDraftAndSourceUntilExplicitConfirmation()
    {
        var experience = new RecordingVersionExperience(Snapshot(false, "saved-source"));
        MainWindowViewModel vm = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", experience), ShellPreferenceSnapshot.Default);
        vm.Settings.ApplyVersionSnapshot(experience.Current);
        vm.Settings.BeginEditUpdateSourceCommand.Execute(null);
        vm.Settings.UpdateSourceDraft = "unsaved-source";

        await vm.Settings.CheckNowCommand.ExecuteAsync(null);

        Assert.Equal(1, experience.Checks);
        Assert.Null(experience.LastCommittedUpdateSource);
        Assert.Equal("saved-source", vm.Settings.UpdateSourcePath);
        Assert.Equal("unsaved-source", vm.Settings.UpdateSourceDraft);
        Assert.True(vm.Settings.IsUpdateSourceEditing);
        Assert.False(vm.Settings.IsVersionBusy);
        vm.Settings.CancelEditUpdateSourceCommand.Execute(null);
        Assert.Equal("saved-source", vm.Settings.UpdateSourceDraft);
        Assert.Null(experience.LastCommittedUpdateSource);
        vm.Settings.BeginEditUpdateSourceCommand.Execute(null);
        vm.Settings.UpdateSourceDraft = "  ";
        Assert.False(vm.Settings.ConfirmUpdateSourceCommand.CanExecute(null));
        vm.Settings.UpdateSourceDraft = "confirmed-source";
        Assert.True(vm.Settings.ConfirmUpdateSourceCommand.CanExecute(null));
        await vm.Settings.ConfirmUpdateSourceCommand.ExecuteAsync(null);
        Assert.Equal("confirmed-source", experience.LastCommittedUpdateSource);
        Assert.False(vm.Settings.IsUpdateSourceEditing);
    }

    /// <summary>Retention opens Version and Keep all clears only the reminder.</summary>
    [Fact]
    public async Task RetentionReminderOpensVersionAndKeepsEveryInstalledVersion()
    {
        var experience = new RecordingVersionExperience(Snapshot(retentionReviewDue: true));
        MainWindowViewModel viewModel = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", experience),
            ShellPreferenceSnapshot.Default);
        viewModel.Settings.ApplyVersionSnapshot(experience.Current);

        viewModel.OpenSettingsCommand.Execute(null);

        Assert.True(viewModel.IsSettingsModalOpen);
        Assert.True(viewModel.Settings.IsVersionSelected);
        Assert.True(viewModel.Settings.HasRetentionReview);
        Assert.Equal(4, viewModel.Settings.VersionRows.Count(row => row.IsInstalled));

        await viewModel.Settings.KeepAllVersionsCommand.ExecuteAsync(null);

        Assert.False(viewModel.Settings.HasRetentionReview);
        Assert.Equal(1, experience.Acknowledgements);
        Assert.Equal(4, viewModel.Settings.VersionRows.Count(row => row.IsInstalled));
        Assert.Empty(experience.DeleteConfirmations);
    }

    /// <summary>An unavailable source commit keeps the last visible source and always clears busy state.</summary>
    [Fact]
    public async Task UnavailableSourceCommitDoesNotAdoptDraftOrLeaveBusyState()
    {
        VersionManagementSnapshot initial = Snapshot(
            retentionReviewDue: false,
            updateSource: "source-root");
        VersionManagementSnapshot unavailable = initial with
        {
            StateIssue = VersionManagerStateLoadIssue.Unavailable,
        };
        var experience = new RecordingVersionExperience(initial)
        {
            UpdateSourceCommitResult = unavailable,
        };
        MainWindowViewModel viewModel = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", experience),
            ShellPreferenceSnapshot.Default);
        viewModel.Settings.ApplyVersionSnapshot(initial);
        viewModel.Settings.BeginEditUpdateSourceCommand.Execute(null);
        viewModel.Settings.UpdateSourceDraft = "candidate-source-root";

        await viewModel.Settings.ConfirmUpdateSourceCommand.ExecuteAsync(null);

        Assert.Equal("candidate-source-root", experience.LastCommittedUpdateSource);
        Assert.Equal("source-root", viewModel.Settings.UpdateSourcePath);
        Assert.Equal("source-root", viewModel.Settings.UpdateSourceDraft);
        Assert.False(viewModel.Settings.IsUpdateSourceEditing);
        Assert.False(viewModel.Settings.IsSourceChecking);
        Assert.False(viewModel.Settings.IsVersionBusy);
        Assert.Equal("Recovery required", viewModel.Settings.CurrentStatusLabel);
    }

    /// <summary>An unavailable retention result hides stale actions and cannot report success.</summary>
    [Fact]
    public async Task UnavailableRetentionAcknowledgementHidesReviewAndDoesNotReportSuccess()
    {
        VersionManagementSnapshot initial = Snapshot(retentionReviewDue: true);
        VersionManagementSnapshot unavailable = initial with
        {
            StateIssue = VersionManagerStateLoadIssue.Unavailable,
        };
        var experience = new RecordingVersionExperience(initial)
        {
            RetentionAcknowledgementResult = unavailable,
        };
        MainWindowViewModel viewModel = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", experience),
            ShellPreferenceSnapshot.Default);
        viewModel.Settings.ApplyVersionSnapshot(initial);

        await viewModel.Settings.KeepAllVersionsCommand.ExecuteAsync(null);

        Assert.False(viewModel.Settings.HasRetentionReview);
        Assert.Empty(viewModel.Settings.VersionRows);
        Assert.Contains("unavailable", viewModel.Settings.VersionOperationStatus, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("were kept", viewModel.Settings.VersionOperationStatus, StringComparison.Ordinal);
        Assert.False(viewModel.Settings.IsVersionBusy);
    }

    /// <summary>The last-known-good trash action requires two confirmations and passes explicit consent.</summary>
    [Fact]
    public async Task LastKnownGoodTrashRequiresSecondRollbackWarning()
    {
        var experience = new RecordingVersionExperience(Snapshot(retentionReviewDue: false));
        MainWindowViewModel viewModel = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", experience),
            ShellPreferenceSnapshot.Default);
        viewModel.Settings.ApplyVersionSnapshot(experience.Current);
        SettingsVersionRowViewModel rollback = Assert.Single(
            viewModel.Settings.VersionRows,
            row => row.IsLastKnownGood);

        viewModel.Settings.RequestDeleteVersionCommand.Execute(rollback);
        Assert.True(viewModel.Settings.IsVersionConfirmationOpen);
        Assert.DoesNotContain("rollback", viewModel.Settings.VersionConfirmationTitle, StringComparison.OrdinalIgnoreCase);

        await viewModel.Settings.ConfirmVersionActionCommand.ExecuteAsync(null);

        Assert.True(viewModel.Settings.IsVersionConfirmationOpen);
        Assert.True(viewModel.Settings.IsVersionConfirmationDestructive);
        Assert.Contains("rollback", viewModel.Settings.VersionConfirmationTitle, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(experience.DeleteConfirmations);

        await viewModel.Settings.ConfirmVersionActionCommand.ExecuteAsync(null);

        Assert.Equal([true], experience.DeleteConfirmations);
        Assert.DoesNotContain(viewModel.Settings.VersionRows, row => row.Version == rollback.Version);
    }

    /// <summary>Permission denial has distinct icon and text instead of collapsing into Offline.</summary>
    [Fact]
    public void PermissionDeniedSourceHasDistinctVisibleProjection()
    {
        VersionManagementSnapshot permissionDenied = Snapshot(retentionReviewDue: false) with
        {
            SourceStatus = VersionSourceStatus.PermissionDenied,
            CatalogIssue = UpdateCatalogLoadIssue.PermissionDenied,
        };
        MainWindowViewModel viewModel = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", new RecordingVersionExperience(permissionDenied)),
            ShellPreferenceSnapshot.Default);

        viewModel.Settings.ApplyVersionSnapshot(permissionDenied);

        Assert.True(viewModel.Settings.IsSourceDisconnected);
        Assert.Equal("You do not have permission to read the update source.\nGet read access, then select Check now.", viewModel.Settings.SourceStatusText);
        Assert.NotEqual("The update source could not be reached.\nCheck the connection, then select Check now.", viewModel.Settings.SourceStatusText);
    }

    /// <summary>The source message names the checked folder without exposing its parent path.</summary>
    [Fact]
    public void InvalidSourceNamesOnlyTheCheckedFolder()
    {
        VersionManagementSnapshot invalid = Snapshot(false, @"\\server\share\releases\") with { SourceStatus = VersionSourceStatus.Invalid };
        MainWindowViewModel shell = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", new RecordingVersionExperience(invalid)), ShellPreferenceSnapshot.Default);
        shell.OpenSettingsCommand.Execute(null);
        shell.Settings.ApplyVersionSnapshot(invalid);
        Assert.Equal("The update source could not be verified.\nSource: releases\nSelect Edit to choose another source.", shell.Settings.SourceStatusText);
        shell.SelectedLanguage = "Traditional Chinese";
        Assert.Equal("更新來源驗證失敗。\n來源：releases\n請按「編輯」選擇其他來源。", shell.Settings.SourceStatusText);
    }

    /// <summary>An unknown version directory is shown as recovery state, never as installed or deletable.</summary>
    [Fact]
    public void UnadmittedDirectoryCannotAppearAsOrdinaryInstalledVersion()
    {
        ManagedAppVersion unknownVersion = ManagedAppVersion.Parse("0.10.7");
        VersionManagementSnapshot initial = WithUnadmittedVersion(Snapshot(retentionReviewDue: false), unknownVersion);
        MainWindowViewModel viewModel = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", new RecordingVersionExperience(initial)),
            ShellPreferenceSnapshot.Default);

        viewModel.Settings.ApplyVersionSnapshot(initial);

        SettingsVersionRowViewModel row = Assert.Single(
            viewModel.Settings.VersionRows,
            candidate => candidate.Version == unknownVersion);
        Assert.False(row.IsInstalled);
        Assert.False(row.IsAvailable);
        Assert.False(row.CanDelete);
        Assert.False(row.HasPrimaryAction);
        Assert.Contains("Recovery required", row.StatusLabel, StringComparison.Ordinal);
        Assert.Contains("1 need recovery", viewModel.Settings.InventorySummary, StringComparison.Ordinal);
        Assert.Equal("An unmanaged folder needs recovery.\nFolder: 0.10.7\nCheck the managed application folder.", row.StatusTip);
        Assert.Equal("Recovery is required.\nAffected versions: 1\nReview the rows marked for recovery.", viewModel.Settings.InventorySummaryTip);
    }

    /// <summary>The recovery tip identifies the pending version, even when another version is active.</summary>
    [Fact]
    public void PendingRecoveryNamesTheAffectedVersion()
    {
        VersionManagementSnapshot initial = Snapshot(false);
        ManagedVersionAdmission pending = Admission("0.10.7");
        InstalledVersionSnapshot row = new(pending.Version, pending.AdmissionIdentity, ManagedVersionIntegrity.Healthy,
            null, false, false, ManagedVersionAdmissionState.RecoveryCandidate, pending);
        SettingsViewModel settings = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", new RecordingVersionExperience(initial)), ShellPreferenceSnapshot.Default).Settings;
        settings.ApplyVersionSnapshot(initial with { Inventory = ManagedVersionInventory.Create([.. initial.Inventory.Versions, row]) });

        Assert.Equal("This version is awaiting recovery.\nVersion: 0.10.7\nReopen Settings → Version to check the status.",
            Assert.Single(settings.VersionRows, candidate => candidate.Version == pending.Version).StatusTip);
    }

    /// <summary>Delete icon names include the target version and follow the selected language.</summary>
    [Fact]
    public void DeleteActionAccessibleLabelIsVersionSpecificAndLocalized()
    {
        var experience = new RecordingVersionExperience(Snapshot(retentionReviewDue: false));
        MainWindowViewModel viewModel = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", experience),
            ShellPreferenceSnapshot.Default);
        viewModel.Settings.ApplyVersionSnapshot(experience.Current);
        viewModel.OpenSettingsCommand.Execute(null);

        SettingsVersionRowViewModel english = Assert.Single(
            viewModel.Settings.VersionRows,
            row => row.Version == ManagedAppVersion.Parse("0.10.4"));
        Assert.Equal("Delete installed version 0.10.4", english.DeleteActionLabel);

        viewModel.SelectedLanguage = "Traditional Chinese";

        SettingsVersionRowViewModel chinese = Assert.Single(
            viewModel.Settings.VersionRows,
            row => row.Version == ManagedAppVersion.Parse("0.10.4"));
        Assert.Equal("刪除已安裝版本 0.10.4", chinese.DeleteActionLabel);
    }

    /// <summary>A background update prompt never replaces an existing destructive confirmation.</summary>
    [Fact]
    public void AutomaticUpdatePromptDoesNotStackOverDeleteConfirmation()
    {
        var experience = new RecordingVersionExperience(Snapshot(retentionReviewDue: false));
        MainWindowViewModel viewModel = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", experience),
            ShellPreferenceSnapshot.Default);
        viewModel.Settings.ApplyVersionSnapshot(experience.Current);
        SettingsVersionRowViewModel rollback = Assert.Single(
            viewModel.Settings.VersionRows,
            row => row.IsLastKnownGood);
        viewModel.Settings.RequestDeleteVersionCommand.Execute(rollback);
        string title = viewModel.Settings.VersionConfirmationTitle;

        viewModel.Settings.ApplyVersionSnapshot(AutomaticUpdate(experience.Current));

        Assert.True(viewModel.Settings.IsVersionConfirmationOpen);
        Assert.True(viewModel.Settings.IsVersionConfirmationDestructive);
        Assert.Equal(title, viewModel.Settings.VersionConfirmationTitle);
    }

    /// <summary>Startup discovery localizes the confirmation before Settings first refreshes its labels.</summary>
    [AvaloniaFact]
    public async Task StartupUpdateShowsTraditionalChineseInstallButtonOnFirstSettingsOpen()
    {
        VersionManagementSnapshot initial = Snapshot(false, @"C:\updates");
        var experience = new RecordingVersionExperience(initial) { AutomaticCheckResult = AutomaticUpdate(initial) };
        using var window = new MainWindow(
            UiLaunchOptions.Empty, StartupTraceSession.Disabled, PresentationTestHost.CreateServices("0.10.5", experience),
            ShellPreferenceSnapshot.Default with { Language = "Traditional Chinese" });
        MainWindowViewModel shell = Assert.IsType<MainWindowViewModel>(window.DataContext);
        Assert.False(shell.IsSettingsModalOpen);

        window.Show();
        try
        {
            await window.StartupWork;
            window.UpdateLayout();

            Assert.True(shell.IsSettingsModalOpen);
            Button confirm = Assert.Single(window.GetVisualDescendants().OfType<Button>(),
                button => button.IsEffectivelyVisible && button.Command == shell.Settings.ConfirmVersionActionCommand);
            Assert.Equal("安裝更新", confirm.Content);
        }
        finally
        {
            await ReportControlTestHost.CloseAndFlushAsync(window);
        }
    }

    internal static VersionManagementSnapshot AutomaticUpdate(VersionManagementSnapshot initial, string version = "0.10.6")
    {
        UpdateCatalogVersionSnapshot available = CatalogVersion(version);
        return initial with
        {
            Catalog = UpdateCatalogFixtures.Catalog([available]),
            VerifiedCandidate = new(available.Version, available.Identity, available.ReleaseNotes),
            ShouldPromptForUpdate = true,
            SourceStatus = VersionSourceStatus.Connected,
        };
    }

    /// <summary>A verified update performs no install or activation until the user confirms the named version.</summary>
    [Fact]
    public async Task VerifiedUpdateRequiresExplicitInstallConsentBeforeActivation()
    {
        VersionManagementSnapshot initial = Snapshot(retentionReviewDue: false);
        UpdateCatalogVersionSnapshot available = CatalogVersion("0.10.6");
        initial = initial with
        {
            Catalog = UpdateCatalogFixtures.Catalog([available]),
            VerifiedCandidate = new(available.Version, available.Identity, available.ReleaseNotes),
            SourceStatus = VersionSourceStatus.Connected,
        };
        var experience = new RecordingVersionExperience(initial);
        MainWindowViewModel viewModel = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", experience),
            ShellPreferenceSnapshot.Default);
        viewModel.Settings.ApplyVersionSnapshot(initial);
        bool activationRequested = false;
        viewModel.Settings.ActivationRequested += (_, _) => activationRequested = true;
        SettingsVersionRowViewModel update = Assert.Single(
            viewModel.Settings.VersionRows,
            row => row.Version == available.Version);

        viewModel.Settings.ShowVerifiedReleaseNotesCommand.Execute(null);

        Assert.True(viewModel.Settings.IsVerifiedReleaseNotesVisible);
        Assert.False(viewModel.Settings.IsVersionConfirmationOpen);
        Assert.Empty(experience.Installations);

        viewModel.Settings.RequestVersionPrimaryActionCommand.Execute(update);

        Assert.True(viewModel.Settings.IsVersionConfirmationOpen);
        Assert.Empty(experience.Installations);
        Assert.Empty(experience.Activations);

        await viewModel.Settings.ConfirmVersionActionCommand.ExecuteAsync(null);

        Assert.Equal([available.Version], experience.Installations);
        Assert.Equal([available.Version], experience.Activations);
        Assert.True(activationRequested);
    }

    /// <summary>Each slow change names its target, blocks competing actions and yields to its own result.</summary>
    [AvaloniaTheory]
    [InlineData("English", "0.10.6", "Installing version 0.10.6…", "The update package is unavailable.")]
    [InlineData("English", "0.10.3", "Deleting version 0.10.3…", "Version 0.10.3 deleted.")]
    [InlineData("English", "0.10.4", "Preparing to switch to version 0.10.4…", "Version activation could not be prepared.")]
    [InlineData("Traditional Chinese", "0.10.6", "正在安裝版本 0.10.6…", "無法取得更新套件。")]
    [InlineData("Traditional Chinese", "0.10.3", "正在刪除版本 0.10.3…", "版本 0.10.3 已刪除。")]
    [InlineData("Traditional Chinese", "0.10.4", "正在準備切換至版本 0.10.4…", "無法準備啟用版本。")]
    public async Task VersionChangeShowsProgressUntilCompletion(string language, string version, string pending, string result)
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var experience = new RecordingVersionExperience(AutomaticUpdate(Snapshot(false)) with { ShouldPromptForUpdate = false })
        {
            ChangeGate = release.Task,
            InstallIssue = ManagedVersionInstallIssue.PackageUnavailable,
            FailActivationPreparation = true,
        };
        using var window = new MainWindow(UiLaunchOptions.Empty, StartupTraceSession.Disabled,
            PresentationTestHost.CreateServices("0.10.5", experience), ShellPreferenceSnapshot.Default with { Language = language });
        window.Classes.Add("reducedMotion");
        window.Show();
        await window.StartupWork;
        MainWindowViewModel shell = Assert.IsType<MainWindowViewModel>(window.DataContext);
        shell.OpenSettingsCommand.Execute(null);
        SettingsViewModel settings = shell.Settings;
        settings.SelectSectionCommand.Execute(SettingsSection.Version);
        await settings.WhenOperationsIdleAsync();
        SettingsVersionRowViewModel target = Assert.Single(settings.VersionRows, row => row.VersionLabel == version);
        if (version == "0.10.3") { settings.RequestDeleteVersionCommand.Execute(target); }
        else { settings.RequestVersionPrimaryActionCommand.Execute(target); }

        Task change = settings.ConfirmVersionActionCommand.ExecuteAsync(null);
        try
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.False(change.IsCompleted);
            Assert.False(settings.IsVersionConfirmationOpen);
            Assert.True(settings.IsVersionBusy);
            Assert.Equal(pending, settings.VersionOperationStatus);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.IsEffectivelyVisible && block.Text == pending);
            _ = Assert.Single(window.GetVisualDescendants().OfType<VersionCheckingIndicator>(), ring => ring.IsEffectivelyVisible);
            Button[] actions = [.. window.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible &&
                (button.Command == settings.RequestVersionPrimaryActionCommand || button.Command == settings.RequestDeleteVersionCommand))];
            Assert.Contains(actions, button => button.Classes.Contains("versionInstallAction"));
            Assert.Contains(actions, button => button.DataContext is SettingsVersionRowViewModel { HasPrimaryAction: true });
            Assert.Contains(actions, button => button.Command == settings.RequestDeleteVersionCommand);
            Assert.All(actions, button => Assert.False(button.IsEffectivelyEnabled));
            Assert.Contains(window.GetVisualDescendants().OfType<ToggleButton>(),
                toggle => toggle.Name == "VersionNotesToggle" && toggle.IsEffectivelyVisible && toggle.IsEffectivelyEnabled);
            Button installButton = Assert.Single(actions, button => button.Classes.Contains("versionInstallAction"));
            installButton.Classes.Add("reducedMotion");
            Border install = XamlControlStyleContractTests.CoreButtonFrame(installButton);
            Assert.True(install.TryFindResource("NfcTextDisabledBrush", install.ActualThemeVariant, out object? disabledText));
            Assert.Same(disabledText, installButton.Foreground);
            Assert.Equal(Colors.Transparent, Assert.IsType<ISolidColorBrush>(install.Background, exactMatch: false).Color);
            AssertDeleteIconStroke(actions.Where(button => button.Command == settings.RequestDeleteVersionCommand),
                "NfcTextDisabledBrush");
        }
        finally
        {
            release.SetResult();
            await change;
        }

        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Assert.False(settings.IsVersionBusy);
        Assert.StartsWith(result, settings.VersionOperationStatus, StringComparison.Ordinal);
        Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(),
            block => block.IsEffectivelyVisible && block.Text == settings.VersionOperationStatus);
        Assert.DoesNotContain(window.GetVisualDescendants().OfType<VersionCheckingIndicator>(), ring => ring.IsEffectivelyVisible);
        Assert.Contains(window.GetVisualDescendants().OfType<Button>(),
            button => button.Classes.Contains("versionInstallAction") && button.IsEffectivelyEnabled);
        Button[] deletes = [.. window.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible &&
            button.Command == settings.RequestDeleteVersionCommand)];
        Assert.NotEmpty(deletes);
        Assert.All(deletes, button => Assert.True(button.IsEffectivelyEnabled));
        AssertDeleteIconStroke(deletes, "NfcDangerTextBrush");
        await ReportControlTestHost.CloseAndFlushAsync(window);
    }

    private static void AssertDeleteIconStroke(IEnumerable<Button> buttons, string role)
    {
        Assert.All(buttons, button =>
        {
            Avalonia.Controls.Shapes.Path icon =
                Assert.Single(button.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>());
            Assert.True(icon.TryFindResource(role, icon.ActualThemeVariant, out object? expected));
            Assert.Same(expected, icon.Stroke);
        });
    }

    /// <summary>Keeping unsaved edits defers the restart but leaves the completed installation visible.</summary>
    [Theory]
    [InlineData(false, "Version 0.10.6 installed.")]
    [InlineData(true, "已安裝版本 0.10.6。")]
    public async Task DecliningRestartKeepsInstalledResult(bool chinese, string expected)
    {
        var experience = new RecordingVersionExperience(AutomaticUpdate(Snapshot(false)) with { ShouldPromptForUpdate = false });
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        var settings = new SettingsViewModel("0.10.5", PresentationTestHost.CreateServices("0.10.5").SupportMatrix, () => text, experience)
        {
            ConfirmRestartAsync = static () => Task.FromResult(false),
        };
        settings.ApplyVersionSnapshot(experience.Current);
        settings.RequestVersionPrimaryActionCommand.Execute(settings.VerifiedCandidateRow);
        await settings.ConfirmVersionActionCommand.ExecuteAsync(null);

        Assert.Equal(expected, settings.VersionOperationStatus);
        Assert.True(Assert.Single(settings.VersionRows, row => row.VersionLabel == "0.10.6").IsInstalled);
        Assert.Empty(experience.Activations);
        Assert.False(settings.IsVersionBusy);
    }

    /// <summary>Incomplete exact cleanup is shown as recovery, not generic verification failure.</summary>
    [Fact]
    public async Task CleanupIncompleteInstallShowsRecoveryRequired()
    {
        VersionManagementSnapshot initial = Snapshot(retentionReviewDue: false);
        UpdateCatalogVersionSnapshot available = CatalogVersion("0.10.6");
        initial = initial with
        {
            Catalog = UpdateCatalogFixtures.Catalog([available]),
            VerifiedCandidate = new(available.Version, available.Identity, available.ReleaseNotes),
            SourceStatus = VersionSourceStatus.Connected,
        };
        var experience = new RecordingVersionExperience(initial)
        {
            InstallIssue = ManagedVersionInstallIssue.CleanupIncomplete,
        };
        MainWindowViewModel viewModel = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", experience),
            ShellPreferenceSnapshot.Default);
        viewModel.Settings.ApplyVersionSnapshot(initial);
        SettingsVersionRowViewModel update = Assert.Single(
            viewModel.Settings.VersionRows,
            row => row.Version == available.Version);

        viewModel.Settings.RequestVersionPrimaryActionCommand.Execute(update);
        await viewModel.Settings.ConfirmVersionActionCommand.ExecuteAsync(null);

        Assert.Equal("Installation cleanup is incomplete.\nVersion: 0.10.6\nRestart the launcher before retrying installation.", viewModel.Settings.VersionOperationStatus);
        Assert.Empty(experience.Activations);
    }

    /// <summary>An active damaged installation is never presented as verified or unmanaged.</summary>
    [Fact]
    public void ActiveDamagedVersionIsReportedAsDamaged()
    {
        VersionManagementSnapshot initial = Snapshot(retentionReviewDue: false);
        ManagedVersionInventory damagedInventory = ManagedVersionInventory.Create(
            initial.Inventory.Versions.Select(version => version.IsActive
                ? version with
                {
                    Integrity = ManagedVersionIntegrity.Damaged,
                    DamageReason = ManagedVersionDamageReason.ContentMismatch,
                }
                : version));
        initial = initial with { Inventory = damagedInventory };
        MainWindowViewModel viewModel = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", new RecordingVersionExperience(initial)),
            ShellPreferenceSnapshot.Default);

        viewModel.Settings.ApplyVersionSnapshot(initial);

        Assert.False(viewModel.Settings.HasManagedCurrentVersion);
        Assert.Equal("Active · Damaged", viewModel.Settings.CurrentStatusLabel);
        SettingsVersionRowViewModel active = Assert.Single(viewModel.Settings.VersionRows, row => row.IsActive);
        Assert.Equal("Active · Damaged", active.StatusLabel);
        Assert.Equal("The active version is damaged.\nVersion: 0.10.5\nSwitch to a working version.", active.StatusTip);
        Assert.Equal(active.StatusTip, viewModel.Settings.CurrentStatusTip);
        Assert.True(active.IsDamaged);
    }

    /// <summary>Unavailable launcher state suppresses stale healthy Active/Verified badges.</summary>
    [Fact]
    public void UnavailableStateShowsRecoveryInsteadOfStaleVerifiedStatus()
    {
        VersionManagementSnapshot unavailable = Snapshot(retentionReviewDue: false) with
        {
            StateIssue = VersionManagerStateLoadIssue.Unavailable,
        };
        MainWindowViewModel viewModel = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", new RecordingVersionExperience(unavailable)),
            ShellPreferenceSnapshot.Default);

        viewModel.Settings.ApplyVersionSnapshot(unavailable);

        Assert.False(viewModel.Settings.HasManagedCurrentVersion);
        Assert.Equal("Recovery required", viewModel.Settings.CurrentStatusLabel);
        Assert.Equal("Version recovery is required.\nVersion: 0.10.5\nReopen Settings → Version to check the status.", viewModel.Settings.CurrentStatusTip);
    }

    /// <summary>A valid managed 0.0.0 identity is not mistaken for missing launcher state.</summary>
    [Fact]
    public void ZeroVersionRemainsAValidManagedActiveVersion()
    {
        ManagedVersionAdmission admission = Admission("0.0.0");
        VersionManagerState state = VersionManagerState.Create(
            updateSource: null,
            activeVersion: admission.Version,
            lastKnownGoodVersion: null,
            admissions: [admission],
            pendingActivation: null,
            failedActivationVersion: null,
            retentionReviewDue: false);
        var installed = new InstalledVersionSnapshot(
            admission.Version,
            admission.AdmissionIdentity,
            ManagedVersionIntegrity.Healthy,
            DamageReason: null,
            IsActive: true,
            IsLastKnownGood: false);
        var snapshot = new VersionManagementSnapshot(
            state,
            ManagedVersionInventory.Create([installed]),
            Catalog: null,
            VerifiedCandidate: null,
            SourceStatus: VersionSourceStatus.NotConfigured,
            CatalogIssue: null,
            Generation: 0,
            ShouldPromptForUpdate: false,
            VersionManagerStateLoadIssue.None);
        MainWindowViewModel viewModel = MainWindow.CreateStartupViewModel(
            PresentationTestHost.CreateServices("0.10.5", new RecordingVersionExperience(snapshot)),
            ShellPreferenceSnapshot.Default);

        viewModel.Settings.ApplyVersionSnapshot(snapshot);

        Assert.Equal("NVT FW Combiner 0.0.0", viewModel.Settings.CurrentVersionLabel);
        Assert.True(viewModel.Settings.HasManagedCurrentVersion);
        Assert.Equal("Active · Verified", viewModel.Settings.CurrentStatusLabel);
    }

    internal static VersionManagementSnapshot Snapshot(
        bool retentionReviewDue,
        string? updateSource = null)
    {
        ManagedVersionAdmission[] admissions =
        [
            Admission("0.10.5"),
            Admission("0.10.4"),
            Admission("0.10.3"),
            Admission("0.10.2"),
        ];
        ManagedAppVersion active = ManagedAppVersion.Parse("0.10.5");
        ManagedAppVersion lastKnownGood = ManagedAppVersion.Parse("0.10.4");
        VersionManagerState state = VersionManagerState.Create(
            updateSource,
            activeVersion: active,
            lastKnownGoodVersion: lastKnownGood,
            admissions: admissions,
            pendingActivation: null,
            failedActivationVersion: null,
            retentionReviewDue);
        ManagedVersionInventory inventory = ManagedVersionInventory.Create(admissions.Select(admission =>
            new InstalledVersionSnapshot(
                admission.Version,
                admission.AdmissionIdentity,
                ManagedVersionIntegrity.Healthy,
                DamageReason: null,
                IsActive: admission.Version == active,
                IsLastKnownGood: admission.Version == lastKnownGood)));
        return new(
            state,
            inventory,
            Catalog: null,
            VerifiedCandidate: null,
            SourceStatus: VersionSourceStatus.NotConfigured,
            CatalogIssue: null,
            Generation: 0,
            ShouldPromptForUpdate: false,
            VersionManagerStateLoadIssue.None);
    }

    internal static VersionManagementSnapshot WithUnadmittedVersion(VersionManagementSnapshot initial, ManagedAppVersion version)
    {
        return initial with
        {
            Inventory = ManagedVersionInventory.Create(
            [
                .. initial.Inventory.Versions,
                new InstalledVersionSnapshot(
                    version,
                    "unadmitted-directory",
                    ManagedVersionIntegrity.Damaged,
                    ManagedVersionDamageReason.UnexpectedPath,
                    IsActive: false,
                    IsLastKnownGood: false,
                    ManagedVersionAdmissionState.Unadmitted),
            ]),
        };
    }

    private static ManagedVersionAdmission Admission(string version)
    {
        return new(ManagedAppVersion.Parse(version), $"identity-{version}", Hash);
    }

    internal static UpdateCatalogVersionSnapshot CatalogVersion(string version)
    {
        return UpdateCatalogFixtures.Version(
            ManagedAppVersion.Parse(version),
            DateTimeOffset.Parse("2026-08-21T00:00:00Z", System.Globalization.CultureInfo.InvariantCulture),
            new($"packages/NvtFwCombiner-v{version}-win-x64.zip"),
            42,
            Hash,
            Hash,
            $"Release {version}");
    }

    internal sealed class RecordingVersionExperience(VersionManagementSnapshot initial, VersionManagementSnapshot? manualCheckResult = null)
        : IVersionManagementExperience
    {
        internal VersionManagementSnapshot Current { get; private set; } = initial;

        internal int Acknowledgements { get; private set; }

        internal List<bool> DeleteConfirmations { get; } = [];

        internal List<ManagedAppVersion> Installations { get; } = [];

        internal Task InstallRelease { get; init; } = Task.CompletedTask;

        internal VersionManagementSnapshot? InitializeResult { get; set; }

        internal List<ManagedAppVersion> Activations { get; } = [];

        internal bool FailActivationPreparation { get; init; }

        internal Task ChangeGate { get; init; } = Task.CompletedTask;

        internal bool FailPendingActivationCancellation { get; init; }

        internal ManagedVersionInstallIssue InstallIssue { get; init; }

        internal VersionDeleteOperationResult? DeleteResult { get; init; }

        internal string? LastCommittedUpdateSource { get; private set; }

        internal VersionManagementSnapshot? RetentionAcknowledgementResult { get; init; }

        internal VersionManagementSnapshot? UpdateSourceCommitResult { get; init; }

        internal VersionEnvironmentSelfTestResult? SelfTestResult { get; init; }

        internal TaskCompletionSource? SelfTestGate { get; init; }

        internal TaskCompletionSource? SelfTestStarted { get; init; }

        internal SynchronizationContext? SelfTestSynchronizationContext { get; private set; }

        internal int SelfTests { get; private set; }

        internal int Checks { get; private set; }
        internal VersionManagementSnapshot? AutomaticCheckResult { get; init; }

        public ValueTask<VersionManagementSnapshot> InitializeAsync(CancellationToken cancellationToken, bool isReadOnly = false)
        {
            return ValueTask.FromResult(InitializeResult ?? Current);
        }

        public ValueTask<VersionManagementSnapshot> InitializeAfterManagedReadyAsync(
            CancellationToken cancellationToken)
        {
            return InitializeAsync(cancellationToken);
        }

        public ValueTask<VersionManagementSnapshot> CheckAsync(
            bool isAutomatic,
            CancellationToken cancellationToken)
        {
            Checks++;
            return ValueTask.FromResult((isAutomatic ? AutomaticCheckResult : manualCheckResult) ?? Current);
        }

        public ValueTask<VersionManagementSnapshot> ResumeRegistryAsync(
            CancellationToken cancellationToken)
        {
            return CheckAsync(isAutomatic: false, cancellationToken);
        }

        public async ValueTask<VersionEnvironmentSelfTestResult> RunEnvironmentSelfTestAsync(
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SelfTests++;
            SelfTestSynchronizationContext = SynchronizationContext.Current;
            _ = SelfTestStarted?.TrySetResult();
            if (SelfTestGate is not null)
            {
                await SelfTestGate.Task.WaitAsync(cancellationToken);
            }
            return SelfTestResult ?? await VersionSelfTestCases.FailureAsync(UpdateSourceRegistryLoadIssue.NotConfigured);
        }

        public ValueTask<VersionManagementSnapshot> CommitUpdateSourceAsync(
            string sourceRoot,
            CancellationToken cancellationToken)
        {
            LastCommittedUpdateSource = sourceRoot;
            Current = UpdateSourceCommitResult ?? Current;
            return ValueTask.FromResult(Current);
        }

        public async ValueTask<VersionInstallOperationResult> InstallAsync(
            ManagedAppVersion version,
            CancellationToken cancellationToken)
        {
            await ChangeGate;
            Installations.Add(version);
            await InstallRelease;
            if (InstallIssue != ManagedVersionInstallIssue.None)
            {
                return new VersionInstallOperationResult(
                    new(null, InstallIssue, WasAlreadyInstalled: false),
                    Current);
            }
            VersionManagerState state = Current.State!;
            ManagedVersionAdmission admission = Admission(version.ToString());
            state = VersionManagerState.Create(
                state.UpdateSource,
                state.ActiveVersion,
                state.LastKnownGoodVersion,
                [.. state.Admissions, admission],
                state.PendingActivation,
                failedActivationVersion: null,
                state.RetentionReviewDue);
            ManagedVersionInventory inventory = ManagedVersionInventory.Create(
                [.. Current.Inventory.Versions, new(
                    admission.Version,
                    admission.AdmissionIdentity,
                    ManagedVersionIntegrity.Healthy,
                    DamageReason: null,
                    IsActive: false,
                    IsLastKnownGood: false)]);
            Current = Current with { State = state, Inventory = inventory };
            return new VersionInstallOperationResult(
                new(admission, ManagedVersionInstallIssue.None, WasAlreadyInstalled: false),
                Current);
        }

        public async ValueTask<VersionDeleteOperationResult> DeleteAsync(
            ManagedAppVersion version,
            bool rollbackLossConfirmed,
            CancellationToken cancellationToken)
        {
            await ChangeGate;
            DeleteConfirmations.Add(rollbackLossConfirmed);
            if (DeleteResult is { } result) { return result; }
            VersionManagerState state = Current.State!;
            ManagedVersionAdmission[] remaining = [.. state.Admissions.Where(item => item.Version != version)];
            state = VersionManagerState.Create(
                state.UpdateSource,
                state.ActiveVersion,
                state.LastKnownGoodVersion == version ? null : state.LastKnownGoodVersion,
                remaining,
                state.PendingActivation,
                state.FailedActivationVersion == version ? null : state.FailedActivationVersion,
                state.RetentionReviewDue);
            ManagedVersionInventory inventory = ManagedVersionInventory.Create(
                Current.Inventory.Versions.Where(row => row.Version != version));
            Current = Current with { State = state, Inventory = inventory };
            return new VersionDeleteOperationResult(
                new(ManagedVersionDeleteBlock.None, RequiresRollbackLossWarning: true),
                VersionDeleteOperationIssue.None, ManagedVersionDeleteIssue.None, Current);
        }

        public ValueTask<VersionManagementSnapshot> AcknowledgeRetentionReviewAsync(
            CancellationToken cancellationToken)
        {
            Acknowledgements++;
            if (RetentionAcknowledgementResult is { } result)
            {
                Current = result;
                return ValueTask.FromResult(Current);
            }
            VersionManagerState state = Current.State!;
            Current = Current with
            {
                State = VersionManagerState.Create(
                    state.UpdateSource,
                    state.ActiveVersion,
                    state.LastKnownGoodVersion,
                    state.Admissions,
                    state.PendingActivation,
                    state.FailedActivationVersion,
                    retentionReviewDue: false),
            };
            return ValueTask.FromResult(Current);
        }

        public async ValueTask<VersionManagerState> PrepareActivationAsync(
            ManagedAppVersion version,
            CancellationToken cancellationToken)
        {
            await ChangeGate;
            if (FailActivationPreparation)
            {
                throw new InvalidOperationException("Injected state failure.");
            }
            Activations.Add(version);
            VersionManagerState state = VersionActivationPolicy.BeginActivation(Current.State!, version);
            Current = Current with { State = state };
            return state;
        }

        public ValueTask<VersionManagementSnapshot> CancelPendingActivationAsync(
            CancellationToken cancellationToken)
        {
            if (FailPendingActivationCancellation)
            {
                throw new InvalidOperationException("Injected pending-activation clear failure.");
            }
            VersionManagerState state = VersionActivationPolicy.CancelRequestedActivation(Current.State!);
            Current = Current with { State = state };
            return ValueTask.FromResult(Current);
        }
    }

    internal sealed class RecordingStableLauncherHandoff(bool started) : IStableLauncherHandoff
    {
        internal int Attempts { get; private set; }

        public ValueTask<StableLauncherStartResult> TryStartLauncherAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Attempts++;
            return ValueTask.FromResult(new StableLauncherStartResult(started
                ? StableLauncherStartOutcome.Started
                : StableLauncherStartOutcome.HandoffFailed));
        }
    }
}
