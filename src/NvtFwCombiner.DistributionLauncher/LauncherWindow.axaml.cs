using Nvt.Core.Launcher.Setup;
using Nvt.Core.Launcher.Recovery;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Nvt.Core.Threading;
using NvtFwCombiner.Application.VersionManagement;
using NvtFwCombiner.Bootstrap;
using ManagedDistributionPayloadIssue = Nvt.Core.Launcher.Setup.ManagedDistributionPayloadIssue;

namespace NvtFwCombiner.DistributionLauncher;

internal sealed partial class LauncherWindow : Window, IDisposable
{
    private const string BusyReason = "Another copy is running.\nReason: NVT FW Combiner or the Launcher is open\n";
    private const string BusyMessage = BusyReason + "Close the other copy and try again.";
    internal const string BusyOnEntryMessage = BusyReason + "Close the other copy, then reopen the Launcher.";
    private const string ReopenForRecovery = "Reopen the Launcher for recovery, or contact support if none is offered.";
    private readonly Action<int> _complete;
    private ManagedDistributionLauncherRecoverySession? _recovery;
    private IManagedFirstInstallationExperience? _setup;
    private readonly CancellationTokenSource _lifetime = new();
    private string _candidateRoot;
    private bool _disposed;
    private bool _operationProgressActive;
    private ManagedFirstInstallationPlan? _installationPlan;
    private ManagedSetupRecoveryPlan? _recoveryPlan;

    internal LauncherWindow()
        : this(startup: null, Path.Combine(Path.GetTempPath(), "NvtFwCombiner"), _ => { })
    {
    }

    internal LauncherWindow(
        ManagedDistributionLauncherHostResult? startup,
        string initialRoot,
        Action<int> complete)
    {
        InitializeComponent();
        _complete = complete ?? throw new ArgumentNullException(nameof(complete));
        _candidateRoot = Path.GetFullPath(initialRoot);
        _setup = startup?.Setup;
        _recovery = startup?.Recovery;
        InstallLocationText.Text = _candidateRoot;
        SetupPanel.IsVisible = _recovery is null;
        RecoveryPanel.IsVisible = _recovery is not null;
        PrimaryButton.Content = _recovery is null ? "Install" : "Check recovery";
        Opened += Window_Opened;
        Closing += (_, e) => e.Cancel = DeferCloseForWrite();
        Closed += (_, _) => Dispose();
        Closed += CompleteOnClose;
    }

    private void Window_Opened(object? sender, EventArgs e)
    {
        RunUiEvent(OpenAsync);
    }

    private void RunUiEvent(Func<Task> action, [CallerMemberName] string handler = "")
    {
        var runner = new UiEventRunner(
            (operation, failure) =>
            {
                Trace.TraceError("UI event '{0}' failed: {1}", operation, failure);
                OutcomeText.Text = $"Unexpected error: {failure.Message}";
                EditLocationButton.IsEnabled = _recovery is null;
            },
            static (_, _) => { }); // The failure is traced before anything that can throw.
        runner.Run(handler, _ => action());
    }

    private async Task OpenAsync()
    {
        try
        {
            if (_setup is not null)
            {
                await PrepareSetupAsync();
            }
            else if (_recovery is not null)
            {
                await DiagnoseRecoveryAsync();
            }
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
        }
    }

    private void CompleteOnClose(object? sender, EventArgs e)
    {
        _complete((int)CloseExitCode);
    }

    private async Task PrepareSetupAsync()
    {
        SetBusy(true, "Checking verified update source…");
        VerifiedBadge.IsVisible = false;
        ManagedFirstInstallationPlanResult prepared = await _setup!
            .PrepareAsync(_candidateRoot, _lifetime.Token);
        if (_lifetime.IsCancellationRequested)
        {
            return;
        }
        _installationPlan = prepared.Plan;
        PrimaryButton.Content = prepared.IsReady ? "Install" : "Check again";
        PrimaryButton.IsEnabled = true;
        EditLocationButton.IsEnabled = true;
        VerifiedBadge.IsVisible = prepared.IsReady;
        bool locationInUse = prepared.Outcome == ManagedFirstInstallationOutcome.RecoveryRequired;
        SetupBenefitsPanel.IsVisible = !locationInUse;
        SourceStatusText.Classes.Set("warning", !prepared.IsReady);
        if (prepared.IsReady)
        {
            VersionText.Text = prepared.Plan!.Candidate.Package.Version.ToString();
            SourceStatusText.Text = "●  Update source verified";
            OutcomeText.Text = string.Empty;
        }
        else
        {
            VersionText.Text = "Unavailable";
            SourceStatusText.Text = locationInUse ? "●  Location in use" : "●  Update source not ready";
            OutcomeText.Text = locationInUse
                ? WithFolderTip(OutcomeText, "This location is in use", _candidateRoot,
                    "Choose another location, or copy this Launcher next to the NvtFwCombiner folder and open it there to finish the earlier setup.")
                : Describe(prepared.Outcome, _candidateRoot);
        }
    }

    private async Task DiagnoseRecoveryAsync()
    {
        RecoveryRootText.IsVisible = false;
        RecoveryRootText.Text = string.Empty;
        SetBusy(true, "Checking installation health…");
        ManagedSetupRecoveryDiagnosis diagnosis = await _recovery!
            .DiagnoseAsync(_lifetime.Token);
        Nvt.Core.Launcher.Activation.VersionManagerStateLoadResult state = await _recovery.StateReader.LoadAsync(_lifetime.Token);
        if (_lifetime.IsCancellationRequested)
        {
            return;
        }
        _recoveryPlan = diagnosis.Plan;
        RecoveryIntroText.IsVisible = diagnosis.Plan is not null;
        string root = _recovery.ManagedRoot;
        switch (diagnosis.Outcome)
        {
            case ManagedSetupRecoveryOutcome.ActionAvailable:
                RecoveryIntroText.Text = WithFolderTip(RecoveryIntroText,
                    "A previous setup did not finish", root, "Review the recovery action below.");
                RecoveryStatusText.Text = "A verified recovery action is available.";
                break;
            case ManagedSetupRecoveryOutcome.ManualInterventionRequired:
            case ManagedSetupRecoveryOutcome.HealthUnavailable:
                bool manual = diagnosis.Outcome == ManagedSetupRecoveryOutcome.ManualInterventionRequired;
                RecoveryStatusText.Text = WithFolderTip(RecoveryStatusText,
                    manual ? "Setup cannot recover automatically" : "Setup could not check the installation", root,
                    state.Issue == Nvt.Core.Launcher.Activation.VersionManagerStateLoadIssue.Missing
                        ? "Copy the Launcher to an empty local folder and open it there."
                        : manual ? "Contact support with the folder path." : "Check the folder and drive, then reopen the Launcher.");
                break;
            case ManagedSetupRecoveryOutcome.Busy:
            case ManagedSetupRecoveryOutcome.NoRecoveryNeeded:
                RecoveryRootText.Text = FolderFact(RecoveryRootText, root);
                RecoveryRootText.IsVisible = true;
                RecoveryStatusText.Text = diagnosis.Outcome == ManagedSetupRecoveryOutcome.Busy
                    ? BusyOnEntryMessage
                    : "The installed files do not match this Launcher.\nFile: NvtFwCombiner.DistributionLauncher.exe\nOpen this file in the installed folder.";
                break;
            default:
                RecoveryStatusText.Text = diagnosis.Outcome.ToString();
                break;
        }
        PrimaryButton.Content = diagnosis.Plan?.Action switch
        {
            ManagedSetupRecoveryAction.RemoveIncompleteInstallation => "Remove incomplete setup",
            ManagedSetupRecoveryAction.ConvergeReady => "Finish recovery",
            _ => "Check recovery",
        };
        PrimaryButton.IsEnabled = diagnosis.Plan is not null;
        OutcomeText.Text = string.Empty;
    }

    private void EditLocation_Click(object? sender, RoutedEventArgs e)
    {
        RunUiEvent(EditLocationAsync);
    }

    private async Task EditLocationAsync()
    {
        try
        {
            IReadOnlyList<IStorageFolder> folders = await StorageProvider.OpenFolderPickerAsync(
                new FolderPickerOpenOptions
                {
                    Title = "Choose install location",
                    AllowMultiple = false,
                });
            if (folders.Count != 1 || folders[0].TryGetLocalPath() is not { } selected)
            {
                return;
            }
            _candidateRoot = GetSelectedManagedRoot(selected);
            InstallLocationText.Text = _candidateRoot;
            _installationPlan = null;
            await PrepareSetupAsync();
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
        }
    }

    internal static string GetSelectedManagedRoot(string selected)
    {
        return Path.GetFullPath(Path.Combine(
            selected, ManagedDistributionLauncherHostServices.DefaultManagedRootDirectoryName));
    }

    private void Primary_Click(object? sender, RoutedEventArgs e)
    {
        RunUiEvent(PrimaryAsync);
    }

    private async Task PrimaryAsync()
    {
        DistributionLauncherExitCode? exitCode = null;
        try
        {
            if (_installationPlan is { } installation)
            {
                SetBusy(true, "Installing verified version…");
                SetOperationProgress(true);
                var progress = new Progress<ManagedFirstInstallationProgress>(PresentOperationProgressSafely);
                ManagedFirstInstallationResult result = await _setup!
                    .InstallAndLaunchAsync(installation, _lifetime.Token, progress);
                if (result.Outcome == ManagedFirstInstallationOutcome.Completed &&
                    result.LaunchFailure is null)
                {
                    exitCode = DistributionLauncherExitCode.LaunchInstalled;
                }
                else if (!_lifetime.IsCancellationRequested)
                {
                    PresentInstallationResult(result);
                }
                return;
            }
            if (_recoveryPlan is { } recovery)
            {
                SetBusy(true, "Applying the approved recovery action…");
                SetOperationProgress(true);
                ManagedDistributionLauncherRecoveryExecutionResult result = await _recovery!
                    .ExecuteAsync(
                        recovery,
                        recovery.Action,
                        TimeSpan.FromSeconds(5),
                        _lifetime.Token);
                if (_lifetime.IsCancellationRequested)
                {
                    return;
                }
                if (result.Execution.Outcome == ManagedSetupRecoveryExecutionOutcome.Completed)
                {
                    if (result.RefreshedHost?.Setup is { } refreshedSetup)
                    {
                        _setup = refreshedSetup;
                        _recovery = null;
                        _candidateRoot = result.RefreshedHost.Entry?.ManagedRoot ?? _candidateRoot;
                        InstallLocationText.Text = _candidateRoot;
                        _recoveryPlan = null;
                        SetupPanel.IsVisible = true;
                        RecoveryPanel.IsVisible = false;
                        PrimaryButton.Content = "Install";
                        SetOperationProgress(false);
                        await PrepareSetupAsync();
                        return;
                    }
                    exitCode = Program.MapExitCode(
                        result.RefreshedHost?.PayloadIssue ?? ManagedDistributionPayloadIssue.None,
                        result.RefreshedHost?.Entry?.Outcome,
                        result.RefreshedHost?.Setup is not null);
                    return;
                }
                SetBusy(false, "Recovery stopped");
                OutcomeText.Text = result.Execution.Outcome switch
                {
                    ManagedSetupRecoveryExecutionOutcome.LifetimeActive or ManagedSetupRecoveryExecutionOutcome.Busy => BusyMessage,
                    ManagedSetupRecoveryExecutionOutcome.PermissionDenied => WithRootTip(OutcomeText, _recovery!.ManagedRoot, "Recovery cannot access this folder.\nAllow access to the installation folder and try again."),
                    ManagedSetupRecoveryExecutionOutcome.ManualInterventionRequired => WithRootTip(OutcomeText, _recovery!.ManagedRoot, "Recovery needs assistance.\nContact support before trying recovery again."),
                    ManagedSetupRecoveryExecutionOutcome.Completed or
                        ManagedSetupRecoveryExecutionOutcome.ConfirmationRequired or
                        ManagedSetupRecoveryExecutionOutcome.HealthUnavailable or
                        ManagedSetupRecoveryExecutionOutcome.StateUnavailable or
                        ManagedSetupRecoveryExecutionOutcome.SourceChanged or
                        ManagedSetupRecoveryExecutionOutcome.RecoveryRequired or
                        ManagedSetupRecoveryExecutionOutcome.Cancelled or
                        _ => WithRootTip(OutcomeText, _recovery!.ManagedRoot, "Recovery did not finish.\nClose Setup and reopen the Launcher to check recovery."),
                };
            }
            else if (_setup is not null)
            {
                await PrepareSetupAsync();
            }
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
        }
        finally
        {
            if (_operationProgressActive && _lifetime.IsCancellationRequested)
            {
                exitCode ??= CloseExitCode;
            }
            SetOperationProgress(false);
            if (exitCode is { } code)
            {
                Closed -= CompleteOnClose;
                _complete((int)code);
            }
        }
    }

    private void SetBusy(bool busy, string status)
    {
        if (busy)
        {
            ToolTip.SetTip(OutcomeText, null);
        }
        PrimaryButton.IsEnabled = !busy;
        EditLocationButton.IsEnabled = !busy && _recovery is null;
        if (_recovery is null)
        {
            SourceStatusText.Text = "●  " + status;
        }
        else
        {
            RecoveryStatusText.Text = status;
        }
    }

    private void SetOperationProgress(bool isRunning)
    {
        _operationProgressActive = isRunning;
        SetupBenefitsArea.IsVisible = !isRunning;
        OperationProgressPanel.IsVisible = isRunning;
        OperationProgressText.IsVisible = isRunning;
        OperationProgressBar.IsVisible = isRunning;
        OperationProgressBar.IsIndeterminate = isRunning;
        OperationProgressBar.Value = 0;
        OperationProgressText.Text = isRunning
            ? _recovery is null
                ? "Preparing installation…"
                : "Applying recovery…"
            : string.Empty;
    }

    private void PresentOperationProgress(ManagedFirstInstallationProgress progress)
    {
        if (!_operationProgressActive || _lifetime.IsCancellationRequested)
        {
            return;
        }
        OperationProgressPanel.IsVisible = true;
        OperationProgressText.IsVisible = true;
        OperationProgressBar.IsVisible = true;
        OperationProgressText.Text = Describe(progress);
        OperationProgressBar.IsIndeterminate = progress.Percent is null;
        OperationProgressBar.Value = progress.Percent ?? 0;
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "Queued progress presentation is non-authoritative and cannot change installation.")]
    private void PresentOperationProgressSafely(ManagedFirstInstallationProgress progress)
    {
        try
        {
            PresentOperationProgress(progress);
        }
        catch (Exception)
        {
        }
    }

    private DistributionLauncherExitCode CloseExitCode => _recovery is null
        ? DistributionLauncherExitCode.SetupRequired
        : DistributionLauncherExitCode.RecoveryRequired;

    private bool DeferCloseForWrite()
    {
        if (!_operationProgressActive)
        {
            return false;
        }
        SetBusy(true, "Finishing the current step, then closing…");
        IsEnabled = false;
        OperationProgressText.IsVisible = false;
        OperationProgressBar.IsIndeterminate = true;
        _lifetime.Cancel();
        return true;
    }

    private void Close_Click(object? sender, RoutedEventArgs e)
    {
        Close();
    }

    private void TitleBar_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            BeginMoveDrag(e);
        }
    }

    private static string WithFolderTip(TextBlock target, string title, string root, string step)
    {
        return $"{title}.\n{FolderFact(target, root)}\n{step}";
    }

    // The recovery page already shows the folder above the message, so only the full path goes in the tip.
    private static string WithRootTip(TextBlock target, string root, string message)
    {
        ToolTip.SetTip(target, root);
        return message;
    }

    private static string FolderFact(TextBlock target, string root)
    {
        ToolTip.SetTip(target, root);
        string folder = Path.GetFileName(root);
        if (folder == ManagedDistributionLauncherHostServices.DefaultManagedRootDirectoryName)
        {
            folder = Path.Join(Path.GetFileName(Path.GetDirectoryName(root)), folder);
        }
        return $"Folder: {folder}";
    }

    private string Describe(ManagedFirstInstallationOutcome outcome, string root)
    {
        const string replaceLauncher = "\nInstallation files: Built into the Launcher\nGet a new copy of the Launcher.";
        return outcome switch
        {
            ManagedFirstInstallationOutcome.ReadyToInstall => "Ready to install.",
            ManagedFirstInstallationOutcome.Completed => "Installation completed.",
            ManagedFirstInstallationOutcome.PayloadUnavailable => "Setup could not read the installation files." + replaceLauncher,
            ManagedFirstInstallationOutcome.PayloadInvalid => "Installation files failed verification." + replaceLauncher,
            ManagedFirstInstallationOutcome.SourceUnavailable => "Update source unavailable.\nWait a moment, then select Check again.",
            ManagedFirstInstallationOutcome.SourceRejected => "Update source failed verification.\nContact the update administrator.",
            ManagedFirstInstallationOutcome.CandidateUnavailable =>
                "No version to install.\nReason: No compatible version passed verification\nContact the update administrator.",
            ManagedFirstInstallationOutcome.SourceChanged =>
                "Setup needs a new check.\nReason: The files or update source changed\nSelect Check again before installing.",
            ManagedFirstInstallationOutcome.InvalidDestination =>
                WithFolderTip(OutcomeText, "Setup cannot use this folder", root, "Choose an empty folder on a local drive."),
            ManagedFirstInstallationOutcome.PermissionDenied =>
                WithFolderTip(OutcomeText, "Setup cannot write to this folder", root, "Choose a folder you can write to."),
            ManagedFirstInstallationOutcome.Busy => BusyMessage,
            ManagedFirstInstallationOutcome.RecoveryRequired =>
                WithFolderTip(OutcomeText, "Setup could not finish", root, "Close NVT FW Combiner and Setup, then reopen the Launcher."),
            ManagedFirstInstallationOutcome.InstalledButLaunchFailed => "NVT FW Combiner could not start.\n" + ReopenForRecovery,
            ManagedFirstInstallationOutcome.StateUnavailable =>
                WithFolderTip(OutcomeText, "Installation status unavailable", root, "Close Setup and reopen the Launcher."),
            ManagedFirstInstallationOutcome.Cancelled => "The operation was cancelled.",
            _ => throw new InvalidOperationException("Setup returned an undefined outcome."),
        };
    }

    internal static string Describe(ManagedFirstInstallationProgress progress)
    {
        string stage = progress.Stage switch
        {
            ManagedFirstInstallationProgressStage.RevalidatingSource => "Checking verified source",
            ManagedFirstInstallationProgressStage.ReadingPackage => "Downloading update package",
            ManagedFirstInstallationProgressStage.VerifyingPackage => "Verifying package",
            ManagedFirstInstallationProgressStage.InstallingPackage => "Installing files",
            ManagedFirstInstallationProgressStage.VerifyingInstallation => "Verifying installation",
            ManagedFirstInstallationProgressStage.FinalizingInstallation => "Finalizing installation",
            ManagedFirstInstallationProgressStage.StartingApplication => "Starting NVT FW Combiner",
            _ => throw new InvalidOperationException("Setup returned an undefined progress stage."),
        };
        return progress.Percent is { } percent
            ? $"{stage} — {percent}%"
            : stage + "…";
    }

    internal void PresentInstallationResult(ManagedFirstInstallationResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        bool invalid = !result.HasValidShape;
        if (invalid)
        {
            OutcomeText.Text = WithFolderTip(OutcomeText,
                "Setup could not confirm the installation", result.ManagedRoot, ReopenForRecovery);
        }
        else if (result.LaunchFailure is { } failure)
        {
            OutcomeText.Text = $"NVT FW Combiner could not start.\nReason: {DescribeReason(failure.Issue)}\n{ReopenForRecovery}";
            string exit = failure.ExitCode is { } code ? $"\nExit code: {code}" : string.Empty;
            ToolTip.SetTip(OutcomeText, $"{failure.Stage} · {failure.Issue}{exit}");
        }
        else
        {
            OutcomeText.Text = Describe(result.Outcome, result.ManagedRoot);
        }
        if (invalid || result.IsRecoveryOwned)
        {
            _installationPlan = null;
            SetupBenefitsPanel.IsVisible = false;
            SourceStatusText.Classes.Set("warning", true);
            SourceStatusText.Text = "●  Recovery required";
            ToolTip.SetTip(SourceStatusText, result.ManagedRoot);
            PrimaryButton.Content = "Recovery required";
            PrimaryButton.IsEnabled = false;
            EditLocationButton.IsEnabled = false;
            return;
        }
        bool checkAgain = result.Outcome is ManagedFirstInstallationOutcome.SourceChanged or ManagedFirstInstallationOutcome.SourceUnavailable;
        SourceStatusText.Classes.Set("warning", checkAgain);
        SetBusy(false, checkAgain ? "Update source not ready" : "Installation stopped");
        if (checkAgain)
        {
            _installationPlan = null;
            PrimaryButton.Content = "Check again";
            VersionText.Text = "Unavailable";
            VerifiedBadge.IsVisible = false;
        }
    }

    private static string DescribeReason(ManagedFirstInstallationLaunchIssue issue)
    {
        return issue switch
        {
            ManagedFirstInstallationLaunchIssue.TimedOut => "Startup took too long",
            ManagedFirstInstallationLaunchIssue.Busy => "Another copy is running",
            ManagedFirstInstallationLaunchIssue.Damaged or
                ManagedFirstInstallationLaunchIssue.DamagedLauncher => "A startup file failed verification",
            ManagedFirstInstallationLaunchIssue.InvalidReceipt or
                ManagedFirstInstallationLaunchIssue.Unavailable => "Setup could not confirm that the app started",
            ManagedFirstInstallationLaunchIssue.RecoveryRequired => "The installation needs recovery",
            ManagedFirstInstallationLaunchIssue.HealthUnavailable => "Setup could not check the installation",
            ManagedFirstInstallationLaunchIssue.InvalidState => "The saved installation details are invalid",
            ManagedFirstInstallationLaunchIssue.ManagedRootMismatch => "The saved installation folder is different",
            ManagedFirstInstallationLaunchIssue.MutationPending => "A previous change has not finished",
            ManagedFirstInstallationLaunchIssue.ProtocolMismatch => "The Launcher is incompatible with this version",
            ManagedFirstInstallationLaunchIssue.RollbackUnavailable => "No verified earlier version is available",
            ManagedFirstInstallationLaunchIssue.StateChanged => "The installation changed during startup",
            ManagedFirstInstallationLaunchIssue.StateUnavailable => "Setup could not read or save the installation details",
            ManagedFirstInstallationLaunchIssue.InvalidInheritedContext => "Startup information was incomplete",
            ManagedFirstInstallationLaunchIssue.InvalidArguments => "Startup information was invalid",
            ManagedFirstInstallationLaunchIssue.StartNotAuthorized => "Startup was not authorized",
            ManagedFirstInstallationLaunchIssue.TerminationUnconfirmed => "The app may still be running",
            ManagedFirstInstallationLaunchIssue.RolledBack => "The previous version started instead",
            ManagedFirstInstallationLaunchIssue.Cancelled => "Startup was cancelled",
            ManagedFirstInstallationLaunchIssue.StartFailed or
                ManagedFirstInstallationLaunchIssue.InvariantViolation or
                ManagedFirstInstallationLaunchIssue.UndefinedFailure or
                ManagedFirstInstallationLaunchIssue.UnknownExit => "The Launcher could not start the installed version",
            ManagedFirstInstallationLaunchIssue.None => throw new InvalidOperationException(
                "Setup returned a launch failure without a reason."),
            _ => throw new InvalidOperationException("Setup returned an undefined launch-failure reason."),
        };
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        _lifetime.Cancel();
        _lifetime.Dispose();
    }
}
