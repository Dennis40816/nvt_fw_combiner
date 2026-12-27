using VersionSourceStatus = Nvt.Core.Launcher.Integration.VersionSourceStatus;
using VersionManagementSnapshot = Nvt.Core.Launcher.Integration.VersionManagementSnapshot;
using VersionInstallOperationResult = Nvt.Core.Launcher.Integration.VersionInstallOperationResult;
using VersionDeleteOperationResult = Nvt.Core.Launcher.Integration.VersionDeleteOperationResult;
using VersionDeleteOperationIssue = Nvt.Core.Launcher.Coordination.VersionDeleteOperationIssue;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.VersionManagement;
using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal enum PendingActivationRecoveryStatus
{
    Cleared,
    ConfirmedKept,
    Unknown,
}

internal sealed partial class SettingsViewModel
{
    private VersionManagementSnapshot? _versionSnapshot;
    private SettingsVersionRowViewModel? _pendingVersionRow;
    private VersionConfirmationAction _pendingConfirmation;
    private long _updateSourceBrowseGeneration;
    private VersionManagementSnapshot? _pendingDurableSnapshot;
    private bool _hasFailedStableLauncherHandoff;
    private long _handoffFailureGeneration;
    private Func<bool> _windowMayPublish = static () => true;
    internal Func<TimeSpan, CancellationTokenSource> RetryReadCancellationFactory { get; set; } =
        static duration => new CancellationTokenSource(duration);

    internal PendingActivationRecoveryStatus PendingRecoveryStatus { get; private set; } =
        PendingActivationRecoveryStatus.Cleared;
    public bool CanRetryPendingActivation =>
        PendingRecoveryStatus == PendingActivationRecoveryStatus.ConfirmedKept;
    /// <summary>The last published status still has a pending activation, or could not be read.</summary>
    internal bool HasUnsettledActivation { get; private set; }
    [ObservableProperty]
    public partial bool HasPendingRecoveryNotice { get; private set; }

    [ObservableProperty]
    public partial string PendingRecoveryMessage { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string RetryPendingActivationLabel { get; private set; } = ShellTextResources.Neutral.Get("RetryLabel");

    internal void SetWindowPublication(Func<bool> mayPublish)
    {
        _windowMayPublish = mayPublish ?? throw new ArgumentNullException(nameof(mayPublish));
    }

    internal void PublishPendingRecoveryStatus()
    {
        if (!_windowMayPublish())
        {
            return;
        }
        HasPendingRecoveryNotice = _hasFailedStableLauncherHandoff;
        if (_pendingDurableSnapshot is { } durable)
        {
            _pendingDurableSnapshot = null;
            ApplyVersionSnapshot(durable);
        }
        RefreshRecoveryLabels(_textProvider());
        OnPropertyChanged(nameof(CanRetryPendingActivation));
        RetryPendingActivationCommand.NotifyCanExecuteChanged();
    }

    private void RefreshRecoveryLabels(ShellTextResources text)
    {
        VersionOperationStatus = PendingRecoveryStatus switch
        {
            PendingActivationRecoveryStatus.Cleared => text.Get("VersionRecoveryCleared"),
            PendingActivationRecoveryStatus.ConfirmedKept => text.Get("VersionRecoveryKept"),
            PendingActivationRecoveryStatus.Unknown => text.Get("VersionRecoveryUnknown"),
            _ => throw new InvalidOperationException("Unknown pending activation recovery status."),
        };
        (PendingRecoveryMessage, HasUnsettledActivation) = PendingRecoveryStatus switch
        {
            PendingActivationRecoveryStatus.ConfirmedKept => (text.Get("VersionPendingKept"), true),
            PendingActivationRecoveryStatus.Unknown => (text.Get("VersionPendingUnknown"), true),
            PendingActivationRecoveryStatus.Cleared => (VersionOperationStatus, false),
            _ => throw new InvalidOperationException("Unknown pending activation recovery status."),
        };
        IsVersionOperationStatusVisible = !HasPendingRecoveryNotice;
    }

    internal void MarkPendingRecoveryUnknown()
    {
        PendingRecoveryStatus = PendingActivationRecoveryStatus.Unknown;
        _pendingDurableSnapshot = null;
        PublishPendingRecoveryStatus();
    }

    [RelayCommand(CanExecute = nameof(CanRetryPendingActivation))]
    private async Task RetryPendingActivationAsync()
    {
        int closeQuestions = CloseQuestionCount;
        if (!CanRetryPendingActivation || !await CanRestartAsync())
        {
            return;
        }
        using WindowOperationRegistration windowOperation = BeginWindowOperation();
        if (await RecheckPendingActivationWithDeadlineAsync() != PendingActivationRecoveryStatus.ConfirmedKept ||
            !CanRetryPendingActivation || !_windowMayPublish() || closeQuestions != CloseQuestionCount)
        {
            return;
        }
        VersionOperationStatus = _textProvider().Get("VersionRetrying");
        _hasFailedStableLauncherHandoff = false;
        HasPendingRecoveryNotice = false;
        ActivationRequested?.Invoke(this, EventArgs.Empty);
    }

    internal event EventHandler? UpdateSourceBrowseRequested;

    internal event Action<bool>? VersionConfirmationRequested;

    internal event EventHandler? ActivationRequested;

    /// <summary>Asked before a version change restarts the app; false keeps the app and its current version.</summary>
    internal Func<Task<bool>>? ConfirmRestartAsync { get; init; }

    /// <summary>A close that asks about unsaved edits wins over a restart already on its way (ADR 0082).</summary>
    internal int CloseQuestionCount { get; set; }

    private async Task<bool> CanRestartAsync()
    {
        // A closing window cannot be answered. Exit is already confirmed, so the activation goes on (ADR 0082).
        return !_windowMayPublish() ||
            (CanLeaveSettingsDrafts(restarting: true) && (ConfirmRestartAsync is null || await ConfirmRestartAsync()));
    }

    public ObservableCollection<SettingsVersionRowViewModel> VersionRows { get; } = [];

    [ObservableProperty]
    public partial string VersionNavigationLabel { get; private set; } = ShellTextResources.Neutral.Get("VersionLabel");

    [ObservableProperty]
    public partial string VersionPageSubtitle { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string CurrentVersionHeading { get; private set; } = ShellTextResources.Neutral.Get("CurrentVersionHeading");

    [ObservableProperty]
    public partial string CurrentVersionLabel { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string CurrentStatusLabel { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string? CurrentStatusTip { get; private set; }

    [ObservableProperty]
    public partial bool HasManagedCurrentVersion { get; private set; }

    [ObservableProperty]
    public partial string CurrentActivityLabel { get; private set; } = ShellTextResources.Neutral.Get("VersionActive");

    [ObservableProperty]
    public partial string CurrentIntegrityLabel { get; private set; } = ShellTextResources.Neutral.Get("VerifiedLabel");

    [ObservableProperty]
    public partial string UpdateSourceHeading { get; private set; } = ShellTextResources.Neutral.Get("UpdateSourceHeading");

    [ObservableProperty]
    public partial string UpdateSourcePath { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string UpdateSourceDraft { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsUpdateSourceEditing { get; private set; }

    partial void OnUpdateSourceDraftChanged(string value) => InvalidateUpdateSourceBrowse();

    partial void OnIsUpdateSourceEditingChanged(bool value) => InvalidateUpdateSourceBrowse();

    [ObservableProperty]
    public partial bool IsVersionBusy { get; private set; }

    [ObservableProperty]
    public partial bool IsVersionSelfTestRunning { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSourceStatusIconVisible))]
    public partial bool IsSourceChecking { get; private set; }

    [ObservableProperty]
    public partial string SourceStatusText { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSourceDisconnected))]
    public partial bool IsSourceConnected { get; private set; }

    public bool IsSourceStatusIconVisible => !IsSourceChecking;

    public bool IsSourceDisconnected => !IsSourceConnected;

    [ObservableProperty]
    public partial string EditSourceLabel { get; private set; } = ShellTextResources.Neutral.Get("EditSourceLabel");

    [ObservableProperty]
    public partial string BrowseSourceLabel { get; private set; } = ShellTextResources.Neutral.Get("BrowseLabel");

    [ObservableProperty]
    public partial string CheckNowLabel { get; private set; } = ShellTextResources.Neutral.Get("CheckNowLabel");

    [ObservableProperty]
    public partial string RunVersionSelfTestLabel { get; private set; } = ShellTextResources.Neutral.Get("RunVersionSelfTestLabel");

    [ObservableProperty]
    public partial string ConfirmLabel { get; private set; } = ShellTextResources.Neutral.Get("ConfirmLabel");

    [ObservableProperty]
    public partial string CancelLabel { get; private set; } = ShellTextResources.Neutral.Get("CancelLabel");

    [ObservableProperty]
    public partial string AvailableVersionsHeading { get; private set; } = ShellTextResources.Neutral.Get("AvailableVersionsHeading");

    [ObservableProperty]
    public partial string VersionColumnLabel { get; private set; } = ShellTextResources.Neutral.Get("VersionLabel");

    [ObservableProperty]
    public partial string StatusColumnLabel { get; private set; } = ShellTextResources.Neutral.Get("StatusLabel");

    [ObservableProperty]
    public partial string PublishedColumnLabel { get; private set; } = ShellTextResources.Neutral.Get("PublishedColumnLabel");

    [ObservableProperty]
    public partial string ActionColumnLabel { get; private set; } = ShellTextResources.Neutral.Get("ActionColumnLabel");

    [ObservableProperty]
    public partial string InventorySummary { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string? InventorySummaryTip { get; private set; }

    [ObservableProperty]
    public partial bool IsVersionConfirmationOpen { get; private set; }

    [ObservableProperty]
    public partial string VersionConfirmationTitle { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string VersionConfirmationDetail { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string VersionConfirmationActionLabel { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsVersionConfirmationDestructive { get; private set; }

    [ObservableProperty]
    public partial bool HasVerifiedUpdate { get; private set; }

    [ObservableProperty]
    public partial string VerifiedUpdateMessage { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial SettingsVersionRowViewModel? VerifiedCandidateRow { get; private set; }

    [ObservableProperty]
    public partial bool IsVerifiedReleaseNotesVisible { get; private set; }

    [ObservableProperty]
    public partial string ViewReleaseNotesLabel { get; private set; } = ShellTextResources.Neutral.Get("ViewReleaseNotesLabel");

    [ObservableProperty]
    public partial string InstallUpdateLabel { get; private set; } = ShellTextResources.Neutral.Get("InstallUpdateLabel");

    [ObservableProperty]
    public partial string OfflineVersionHint { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string VersionOperationStatus { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsVersionOperationStatusVisible { get; private set; } = true;

    partial void OnVersionOperationStatusChanged(string value) => IsVersionOperationStatusVisible = true;

    [ObservableProperty]
    public partial bool HasRetentionReview { get; private set; }

    [ObservableProperty]
    public partial string RetentionReviewMessage { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string KeepAllVersionsLabel { get; private set; } = ShellTextResources.Neutral.Get("KeepAllVersionsLabel");

    internal Task RefreshVersionAsync(bool isAutomatic)
    {
        return CheckVersionsAsync(isAutomatic, initialize: true);
    }

    [RelayCommand]
    private Task CheckNowAsync()
    {
        return CheckVersionsAsync(isAutomatic: false, initialize: false);
    }

    private async Task CheckVersionsAsync(bool isAutomatic, bool initialize)
    {
        if (_versionManagement is null || (initialize && IsVersionBusy)) { return; }

        using WindowOperationRegistration windowOperation = BeginWindowOperation();
        IsVersionBusy = true;
        if (!initialize) { IsSourceChecking = true; }
        try
        {
            VersionManagementSnapshot? initial = null;
            if (PendingRecoveryStatus == PendingActivationRecoveryStatus.Unknown)
            {
                if (await RecheckPendingActivationWithDeadlineAsync() == PendingActivationRecoveryStatus.Unknown)
                {
                    return;
                }
            }
            else if (initialize)
            {
                initial = await _versionManagement.InitializeAsync(CancellationToken.None);
            }
            if (initialize)
            {
                if (!await WaitForWindowPublicationAsync()) { return; }
                if (initial is not null) { ApplyVersionSnapshot(initial); }
                if (_versionSnapshot?.State?.UpdateSource is null) { return; }
                IsSourceChecking = true;
            }
            await PublishSourceAsync(_versionManagement.CheckAsync(isAutomatic, CancellationToken.None));
        }
        finally
        {
            CompleteSourceBusy();
        }
    }

    private async Task PublishSourceAsync(ValueTask<VersionManagementSnapshot> operation)
    {
        VersionManagementSnapshot snapshot = await operation;
        if (await WaitForWindowPublicationAsync())
        {
            ApplyVersionSnapshot(snapshot);
        }
    }

    internal static bool HasVersionInventory(VersionManagementSnapshot snapshot)
    {
        return snapshot.StateIssue == VersionManagerStateLoadIssue.None && snapshot.InventoryIssue == ManagedVersionInventoryReadIssue.None;
    }

    internal void ApplyVersionSnapshot(VersionManagementSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        _versionSnapshot = snapshot;
        UpdateSourcePath = snapshot.State?.UpdateSource ?? string.Empty;
        if (!IsUpdateSourceEditing) { UpdateSourceDraft = UpdateSourcePath; }
        bool inventoryAvailable = HasVersionInventory(snapshot);
        ProjectVersionSnapshot(snapshot, _textProvider(), inventoryAvailable);
        if (!inventoryAvailable || (_pendingConfirmation == VersionConfirmationAction.Install &&
            snapshot.Catalog?.Versions.Any(package => package.Version == _pendingVersionRow?.Version) != true))
        {
            CancelVersionConfirmation();
        }
        if (!IsVersionConfirmationOpen && snapshot.ShouldPromptForUpdate && VerifiedCandidateRow is { } row)
        {
            BeginConfirmation(row, VersionConfirmationAction.Install, isAutomatic: true);
        }
    }

    private void ProjectVersionSnapshot(VersionManagementSnapshot snapshot, ShellTextResources text, bool inventoryAvailable)
    {
        ProjectCurrentVersion(snapshot, text, inventoryAvailable);
        ProjectVersionSource(snapshot, text);
        ProjectVersionList(snapshot, text, inventoryAvailable);
        ProjectVerifiedUpdate(snapshot, text, inventoryAvailable);
    }

    private void ProjectCurrentVersion(VersionManagementSnapshot snapshot, ShellTextResources text, bool inventoryAvailable)
    {
        ManagedAppVersion? activeVersion = snapshot.State?.ActiveVersion;
        string version = activeVersion?.ToString() ?? _appVersion;
        CurrentVersionLabel = $"{text.ProductTitle} {version}";
        InstalledVersionSnapshot? activeInstallation = activeVersion is { } managedVersion
            ? snapshot.Inventory.Find(managedVersion)
            : null;
        HasManagedCurrentVersion = inventoryAvailable &&
            activeInstallation?.AdmissionState == ManagedVersionAdmissionState.Admitted &&
            activeInstallation.Integrity == ManagedVersionIntegrity.Healthy;
        CurrentActivityLabel = text.Get("VersionActive");
        CurrentIntegrityLabel = text.Get("VerifiedLabel");
        string status = snapshot.StateIssue != VersionManagerStateLoadIssue.None
            ? snapshot.StateIssue == VersionManagerStateLoadIssue.ManagedRootMismatch
                ? "VersionManagedElsewhere" : "VersionRecoveryRequired"
            : snapshot.InventoryIssue != ManagedVersionInventoryReadIssue.None
                ? "VersionInventoryUnavailable"
            : activeInstallation is null
                ? "VersionUnmanaged"
                : activeInstallation.AdmissionState != ManagedVersionAdmissionState.Admitted
                    ? "VersionRecoveryRequired"
                    : ActiveVersionStatus(activeInstallation.Integrity == ManagedVersionIntegrity.Damaged);
        CurrentStatusLabel = text.Get(status);
        CurrentStatusTip = text.FormatVersionStatusTip(status, version);
    }

    private void ProjectVersionSource(VersionManagementSnapshot snapshot, ShellTextResources text)
    {
        string folder = Path.GetFileName(UpdateSourcePath.Replace('\\', '/').TrimEnd('/'));
        SourceStatusText = text.Format(snapshot.SourceStatus switch
        {
            VersionSourceStatus.Checking => "CheckingLabel",
            VersionSourceStatus.Connected => "VersionSourceConnected",
            VersionSourceStatus.Offline => "VersionSourceOffline",
            VersionSourceStatus.PermissionDenied => "VersionSourcePermissionDenied",
            VersionSourceStatus.Invalid => "VersionSourceInvalid",
            VersionSourceStatus.NotConfigured => "VersionSourceNotConfigured",
            _ => "VersionSourceNotConfigured",
        }, folder.Length == 0 ? string.Empty : text.Format("ReportSourceFacts", folder) + "\n");
        IsSourceConnected = snapshot.SourceStatus == VersionSourceStatus.Connected;
    }

    private void ProjectVersionList(VersionManagementSnapshot snapshot, ShellTextResources text, bool inventoryAvailable)
    {
        int count = snapshot.Inventory.UnadmittedCount;
        (string recoverySummary, string? recoveryTip) = count > 0
            ? (text.Format("VersionNeedReview", count), text.Format("VersionNeedReviewTip", count)) : (string.Empty, null);
        (InventorySummary, InventorySummaryTip) = !inventoryAvailable
            ? snapshot.StateIssue == VersionManagerStateLoadIssue.ManagedRootMismatch
                ? (text.Get("VersionOpenOtherLauncher"), null)
                : (text.Get("VersionInventoryUnavailable"), text.Get("VersionInventoryUnavailableTip"))
            : (text.Format("VersionInventorySummary", snapshot.Inventory.HealthyCount, snapshot.Inventory.DamagedCount) + recoverySummary,
                recoveryTip);
        HasRetentionReview = inventoryAvailable && snapshot.State?.RetentionReviewDue == true;
        RetentionReviewMessage = HasRetentionReview
            ? text.Format("VersionRetentionReminder", VersionRetentionPolicy.DefaultHealthyVersionReminderThreshold)
            : string.Empty;
        if (inventoryAvailable) { ProjectVersionRows(snapshot); }
        else { VersionRows.Clear(); }
    }

    private void ProjectVerifiedUpdate(VersionManagementSnapshot snapshot, ShellTextResources text, bool inventoryAvailable)
    {
        VerifiedUpdateCandidate? candidate = inventoryAvailable ? snapshot.VerifiedCandidate : null;
        HasVerifiedUpdate = candidate is not null;
        VerifiedCandidateRow = candidate is null ? null : VersionRows.FirstOrDefault(row => row.Version == candidate.Version);
        if (VerifiedCandidateRow is null) { IsVerifiedReleaseNotesVisible = false; }
        VerifiedUpdateMessage = candidate is not null
            ? text.Format("VersionUpdateAvailable", candidate.Version)
            : string.Empty;
    }

    internal long? BeginUpdateSourceBrowse()
    {
        return IsUpdateSourceEditing ? ++_updateSourceBrowseGeneration : null;
    }

    internal void SetUpdateSourceDraft(string path, long browseGeneration)
    {
        if (IsUpdateSourceEditing &&
            browseGeneration == _updateSourceBrowseGeneration &&
            !string.IsNullOrWhiteSpace(path))
        {
            UpdateSourceDraft = path;
        }
    }

    internal void InvalidateUpdateSourceBrowse()
    {
        _updateSourceBrowseGeneration++;
    }

    private void RefreshVersionLabels()
    {
        ShellTextResources text = _textProvider();
        VersionNavigationLabel = text.Get("VersionLabel");
        VersionPageSubtitle = text.Get("VersionPageSubtitle");
        CurrentVersionHeading = text.Get("CurrentVersionHeading");
        UpdateSourceHeading = text.Get("UpdateSourceHeading");
        EditSourceLabel = text.Get("EditSourceLabel");
        BrowseSourceLabel = text.Get("BrowseLabel");
        CheckNowLabel = text.Get("CheckNowLabel");
        RunVersionSelfTestLabel = text.Get("RunVersionSelfTestLabel");
        ConfirmLabel = text.Get("ConfirmLabel");
        CancelLabel = text.Get("CancelLabel");
        AvailableVersionsHeading = text.Get("AvailableVersionsHeading");
        VersionColumnLabel = VersionNavigationLabel;
        StatusColumnLabel = text.Get("StatusLabel");
        PublishedColumnLabel = text.Get("PublishedColumnLabel");
        ActionColumnLabel = text.Get("ActionColumnLabel");
        KeepAllVersionsLabel = text.Get("KeepAllVersionsLabel");
        RetryPendingActivationLabel = text.Get("RetryLabel");
        ViewReleaseNotesLabel = text.Get("ViewReleaseNotesLabel");
        InstallUpdateLabel = text.Get("InstallUpdateLabel");
        OfflineVersionHint = text.Get("OfflineVersionHint");
        if (_versionSnapshot is { } snapshot)
        {
            ProjectVersionSnapshot(snapshot, text, HasVersionInventory(snapshot));
        }
        if (HasPendingRecoveryNotice)
        {
            RefreshRecoveryLabels(text);
        }
    }

    [RelayCommand]
    private void BeginEditUpdateSource()
    {
        UpdateSourceDraft = UpdateSourcePath;
        IsUpdateSourceEditing = true;
    }

    [RelayCommand]
    private void CancelEditUpdateSource()
    {
        UpdateSourceDraft = UpdateSourcePath;
        IsUpdateSourceEditing = false;
    }

    [RelayCommand]
    private void BrowseUpdateSource()
    {
        UpdateSourceBrowseRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private async Task ConfirmUpdateSourceAsync()
    {
        if (_versionManagement is null || PendingRecoveryStatus == PendingActivationRecoveryStatus.Unknown ||
            string.IsNullOrWhiteSpace(UpdateSourceDraft))
        {
            return;
        }
        using WindowOperationRegistration windowOperation = BeginWindowOperation();
        IsVersionBusy = true;
        IsSourceChecking = true;
        try
        {
            IsUpdateSourceEditing = false;
            await PublishSourceAsync(_versionManagement.CommitUpdateSourceAsync(UpdateSourceDraft, CancellationToken.None));
        }
        finally
        {
            CompleteSourceBusy();
        }
    }

    private void CompleteSourceBusy()
    {
        if (MayPublishWindow)
        {
            IsSourceChecking = false;
            IsVersionBusy = false;
        }
    }

    internal void SetSourceChecking(bool isChecking)
    {
        IsSourceChecking = isChecking;
    }

    [RelayCommand]
    private async Task KeepAllVersionsAsync()
    {
        if (_versionManagement is null || PendingRecoveryStatus == PendingActivationRecoveryStatus.Unknown)
        {
            return;
        }
        using WindowOperationRegistration windowOperation = BeginWindowOperation();
        IsVersionBusy = true;
        try
        {
            VersionManagementSnapshot snapshot = await _versionManagement.AcknowledgeRetentionReviewAsync(
                CancellationToken.None);
            if (!await WaitForWindowPublicationAsync())
            {
                return;
            }
            ApplyVersionSnapshot(snapshot);
            VersionOperationStatus = snapshot.StateIssue == VersionManagerStateLoadIssue.None &&
                snapshot.State?.RetentionReviewDue == false
                ? _textProvider().Get("VersionAllKept")
                : _textProvider().Get("VersionRetentionUnavailable");
        }
        finally
        {
            if (MayPublishWindow) { IsVersionBusy = false; }
        }
    }

    [RelayCommand]
    private void ShowVerifiedReleaseNotes()
    {
        IsVerifiedReleaseNotesVisible = VerifiedCandidateRow is not null;
    }

    [RelayCommand]
    private void RequestVersionPrimaryAction(SettingsVersionRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        BeginConfirmation(
            row,
            row.PrimaryAction == SettingsVersionPrimaryAction.Install
                ? VersionConfirmationAction.Install
                : VersionConfirmationAction.Switch);
    }

    [RelayCommand]
    private void RequestDeleteVersion(SettingsVersionRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        BeginConfirmation(row, VersionConfirmationAction.Delete);
    }

    [RelayCommand]
    private void CancelVersionConfirmation()
    {
        IsVersionConfirmationOpen = false;
        _pendingVersionRow = null;
        _pendingConfirmation = VersionConfirmationAction.None;
    }

    [RelayCommand]
    private async Task ConfirmVersionActionAsync()
    {
        if (PendingRecoveryStatus == PendingActivationRecoveryStatus.Unknown)
        {
            CancelVersionConfirmation();
            PublishPendingRecoveryStatus();
            return;
        }
        if (_versionManagement is null || _pendingVersionRow is not { } row)
        {
            return;
        }
        VersionConfirmationAction action = _pendingConfirmation;
        long handoffFailureGeneration = _handoffFailureGeneration;
        CancelVersionConfirmation();
        using WindowOperationRegistration windowOperation = BeginWindowOperation();
        IsVersionBusy = true;
        try
        {
            if (action == VersionConfirmationAction.Delete && row.IsLastKnownGood)
            {
                BeginConfirmation(row, VersionConfirmationAction.DeleteLastKnownGood);
                return;
            }
            if (action is VersionConfirmationAction.Delete or VersionConfirmationAction.DeleteLastKnownGood)
            {
                VersionOperationStatus = _textProvider().Format("VersionDeleting", row.Version);
                VersionDeleteOperationResult deleted = await _versionManagement.DeleteAsync(
                    row.Version,
                    rollbackLossConfirmed: action == VersionConfirmationAction.DeleteLastKnownGood,
                    CancellationToken.None);
                if (!await WaitForWindowPublicationAsync()) { return; }
                ApplyVersionSnapshot(deleted.Snapshot);
                if (deleted.OperationIssue == VersionDeleteOperationIssue.RollbackConfirmationRequired)
                {
                    VersionOperationStatus = string.Empty;
                    BeginConfirmation(row, VersionConfirmationAction.DeleteLastKnownGood);
                    return;
                }
                VersionOperationStatus = deleted.OperationIssue switch
                {
                    VersionDeleteOperationIssue.None =>
                        _textProvider().Format("VersionDeleted", row.Version),
                    VersionDeleteOperationIssue.StateUnavailable => _textProvider().Format("VersionDeleteUnavailable", row.Version),
                    VersionDeleteOperationIssue.PolicyBlocked when deleted.Decision.Block == ManagedVersionDeleteBlock.LauncherOwner =>
                        _textProvider().Get("VersionDeleteLauncherOwner"),
                    VersionDeleteOperationIssue.PolicyBlocked or
                    VersionDeleteOperationIssue.RollbackConfirmationRequired or
                    VersionDeleteOperationIssue.RepositoryFailure =>
                        _textProvider().Format("VersionDeleteFailed", row.Version),
                    _ => throw new InvalidOperationException("Unknown version delete operation outcome."),
                };
                return;
            }
            if (action == VersionConfirmationAction.Install)
            {
                VersionOperationStatus = _textProvider().Format("VersionInstalling", row.Version);
                VersionInstallOperationResult installed = await _versionManagement.InstallAsync(
                    row.Version,
                    CancellationToken.None);
                if (!await WaitForWindowPublicationAsync()) { return; }
                ApplyVersionSnapshot(installed.Snapshot);
                if (!installed.Install.IsSuccess)
                {
                    VersionOperationStatus = installed.Install.Issue switch
                    {
                        ManagedVersionInstallIssue.StateUnavailable => _textProvider().Format("VersionInstallUnavailable", row.Version),
                        ManagedVersionInstallIssue.CleanupIncomplete => _textProvider().Format("VersionCleanupIncomplete", row.Version),
                        ManagedVersionInstallIssue.PackageUnavailable =>
                            _textProvider().Format("VersionPackageUnavailable", row.Version, FormatPackageSelfTestIssue(installed.Install.Issue)),
                        ManagedVersionInstallIssue.None or
                        ManagedVersionInstallIssue.PackageMismatch or
                        ManagedVersionInstallIssue.UnsafeArchive or
                        ManagedVersionInstallIssue.InvalidPayload or
                        ManagedVersionInstallIssue.IdentityConflict or
                        ManagedVersionInstallIssue.PromotionFailed =>
                            _textProvider().Format("VersionVerificationFailed", row.Version,
                                installed.Install.Issue == ManagedVersionInstallIssue.None
                                    ? string.Empty : " · " + FormatPackageSelfTestIssue(installed.Install.Issue)),
                        _ => throw new InvalidOperationException(
                            "Unknown version installation outcome."),
                    };
                    return;
                }
                VersionOperationStatus = _textProvider().Format("VersionInstalled", row.Version);
            }

            // Asked here, not at the version question: nothing is saved yet, and edits made during an install count.
            int closeQuestions = CloseQuestionCount;
            if (!await CanRestartAsync()) { return; }

            VersionOperationStatus = _textProvider().Format("VersionPreparingActivation", row.Version);
            try
            {
                _ = await _versionManagement.PrepareActivationAsync(row.Version, CancellationToken.None);
            }
            catch (InvalidOperationException)
            {
                if (!await WaitForWindowPublicationAsync()) { return; }
                VersionOperationStatus = _textProvider().Format("VersionActivationUnavailable", row.Version);
                return;
            }
            if (closeQuestions != CloseQuestionCount)
            {
                if (!await WaitForWindowPublicationAsync()) { return; }
                _ = await RecheckPendingActivationWithDeadlineAsync();
                return;
            }
            // Durable acceptance is a window lifecycle decision even while screen publication is suspended.
            ActivationRequested?.Invoke(this, EventArgs.Empty);
            if (!await WaitForWindowPublicationAsync() ||
                handoffFailureGeneration != _handoffFailureGeneration)
            {
                return;
            }
            VersionOperationStatus = _textProvider().Get("VersionRestarting");
            _hasFailedStableLauncherHandoff = false;
            HasPendingRecoveryNotice = false;
        }
        finally
        {
            if (MayPublishWindow) { IsVersionBusy = false; }
        }
    }

    internal async Task<PendingActivationRecoveryStatus> HandleLauncherHandoffFailureAsync(
        CancellationToken recoveryToken)
    {
        _handoffFailureGeneration++;
        _hasFailedStableLauncherHandoff = true;
        return await RecheckPendingActivationStatusAsync(recoveryToken);
    }

    private async Task<PendingActivationRecoveryStatus> RecheckPendingActivationWithDeadlineAsync()
    {
        using CancellationTokenSource deadline = RetryReadCancellationFactory(TimeSpan.FromSeconds(5));
        return await RecheckPendingActivationStatusAsync(deadline.Token);
    }

    internal async Task<PendingActivationRecoveryStatus> RecheckPendingActivationStatusAsync(
        CancellationToken cancellationToken)
    {
        if (_versionManagement is null)
        {
            PendingRecoveryStatus = PendingActivationRecoveryStatus.Cleared;
        }
        else
        {
            try
            {
                Task<VersionManagementSnapshot> read = _versionManagement.InitializeAsync(cancellationToken).AsTask();
                _ = read.ContinueWith(completed => _ = completed.Exception,
                    CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
                VersionManagementSnapshot durable = await read.WaitAsync(cancellationToken);
                _pendingDurableSnapshot = durable;
                PendingRecoveryStatus = durable.StateIssue == VersionManagerStateLoadIssue.None &&
                    durable.State is { } state
                    ? state.PendingActivation is null
                        ? PendingActivationRecoveryStatus.Cleared
                        : PendingActivationRecoveryStatus.ConfirmedKept
                    : PendingActivationRecoveryStatus.Unknown;
            }
            catch (Exception)
            {
                PendingRecoveryStatus = PendingActivationRecoveryStatus.Unknown;
                _pendingDurableSnapshot = null;
            }
        }
        PublishPendingRecoveryStatus();
        return PendingRecoveryStatus;
    }

    private void BeginConfirmation(
        SettingsVersionRowViewModel row,
        VersionConfirmationAction action,
        bool isAutomatic = false)
    {
        if (PendingRecoveryStatus == PendingActivationRecoveryStatus.Unknown)
        {
            PublishPendingRecoveryStatus();
            return;
        }
        ShellTextResources text = _textProvider();
        _pendingVersionRow = row;
        _pendingConfirmation = action;
        IsVersionConfirmationDestructive = action is
            VersionConfirmationAction.Delete or VersionConfirmationAction.DeleteLastKnownGood;
        (VersionConfirmationTitle, VersionConfirmationDetail, VersionConfirmationActionLabel) = action switch
        {
            VersionConfirmationAction.Install => (
                text.Format("VersionInstallTitle", row.Version), row.ReleaseNotes, text.Get("InstallUpdateLabel")),
            VersionConfirmationAction.Switch => (
                text.Format("VersionSwitchTitle", row.Version),
                text.Get("VersionSwitchDetail"),
                text.Get("VersionSwitch")),
            VersionConfirmationAction.Delete => (
                text.Format("VersionDeleteTitle", row.Version),
                text.Format("VersionDeleteDetail", row.Version),
                text.Get("DeleteLabel")),
            VersionConfirmationAction.DeleteLastKnownGood => (
                text.Get("VersionDeleteRollbackTitle"),
                text.Format(row.IsLastKnownGood ? "VersionDeleteRollbackDetail" : "VersionDeleteLauncherRollbackDetail", row.Version),
                text.Get("VersionDeleteAnyway")),
            VersionConfirmationAction.None => (string.Empty, string.Empty, string.Empty),
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, null),
        };
        IsVersionConfirmationOpen = true;
        VersionConfirmationRequested?.Invoke(isAutomatic);
    }

    private void ProjectVersionRows(VersionManagementSnapshot snapshot)
    {
        ShellTextResources text = _textProvider();
        Dictionary<ManagedAppVersion, UpdateCatalogVersionSnapshot> catalog =
            snapshot.Catalog?.Versions.ToDictionary(version => version.Version) ?? [];
        Dictionary<ManagedAppVersion, InstalledVersionSnapshot> installed = snapshot.Inventory.Versions.ToDictionary(row => row.Version);
        VersionRows.ReplaceRows(catalog.Keys.Union(installed.Keys).OrderDescending().Select(version =>
            ProjectVersionRow(snapshot, text, version, catalog.GetValueOrDefault(version), installed.GetValueOrDefault(version))));
    }

    private static SettingsVersionRowViewModel ProjectVersionRow(
        VersionManagementSnapshot snapshot, ShellTextResources text, ManagedAppVersion version,
        UpdateCatalogVersionSnapshot? available, InstalledVersionSnapshot? local)
    {
        bool admitted = local?.AdmissionState == ManagedVersionAdmissionState.Admitted;
        bool active = admitted && local?.IsActive == true;
        bool damaged = admitted && local?.Integrity == ManagedVersionIntegrity.Damaged;
        SettingsVersionPrimaryAction action = local is null ? SettingsVersionPrimaryAction.Install
            : admitted && !active && !damaged ? SettingsVersionPrimaryAction.Switch
            : SettingsVersionPrimaryAction.None;
        string status = local?.AdmissionState switch
        {
            ManagedVersionAdmissionState.RecoveryCandidate => "VersionRecoveryPending",
            ManagedVersionAdmissionState.Unadmitted => "VersionUnmanagedRecovery",
            ManagedVersionAdmissionState.Admitted when active => ActiveVersionStatus(damaged),
            ManagedVersionAdmissionState.Admitted when damaged =>
                local?.DamageReason == ManagedVersionDamageReason.FailedActivation ? "VersionFailedActivation" : "VersionDamaged",
            ManagedVersionAdmissionState.Admitted => "VersionInstalledVerified",
            _ => snapshot.VerifiedCandidate?.Version == version
                ? "VersionAvailableVerified" : "AvailableLabel",
        };
        string label = version.ToString();
        return new SettingsVersionRowViewModel(
            version, label, text.Get(status), text.FormatVersionStatusTip(status, label),
            available?.PublishedAt.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) ?? "—",
            available?.ReleaseNotes ?? string.Empty,
            action,
            action == SettingsVersionPrimaryAction.Install ? text.Get("VersionInstall")
                : action == SettingsVersionPrimaryAction.Switch ? text.Get("VersionSwitch")
                : active ? text.Get("CurrentLabel") : string.Empty,
            text.Format("VersionDeleteInstalled", version),
            active, admitted, damaged,
            local is not null && VersionManagementPolicy.DecideDelete(snapshot.Inventory, version).IsAllowed,
            admitted && local?.IsLastKnownGood == true);
    }

    private static string ActiveVersionStatus(bool damaged)
    {
        return damaged ? "VersionActiveDamaged" : "VersionActiveVerified";
    }

    private enum VersionConfirmationAction
    {
        None,
        Install,
        Switch,
        Delete,
        DeleteLastKnownGood,
    }
}
