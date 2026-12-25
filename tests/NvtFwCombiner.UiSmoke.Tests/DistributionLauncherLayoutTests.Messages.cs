using System.Reflection;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Threading;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Recovery;
using Nvt.Core.Launcher.Setup;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.DistributionLauncher;
using NvtFwCombiner.Infrastructure.VersionManagement;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class DistributionLauncherLayoutTests
{
    /// <summary>With the Launcher's own styles, no first-start failure text covers the Setup page or a button.</summary>
    [AvaloniaFact]
    public void FirstStartFailureTextStaysClearOfThePageAndButtons()
    {
        using LauncherWindow window = new();
        UseLauncherStyles(window);
        window.Show();
        Grid setup = window.FindControl<Grid>("SetupPanel")!;
        TextBlock outcome = window.FindControl<TextBlock>("OutcomeText")!;
        Button cancel = window.FindControl<Button>("CancelButton")!;

        ManagedFirstInstallationResult[] results = [.. FirstStartFailures()];
        Assert.Equal(4, results.Select(static result => result.LaunchFailure!.Stage).Distinct().Count());
        foreach (ManagedFirstInstallationResult result in results)
        {
            window.PresentInstallationResult(result);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            double setupBottom = setup.TranslatePoint(new Point(0, setup.Bounds.Height), window)!.Value.Y;
            Point text = outcome.TranslatePoint(default, window)!.Value;
            Assert.True(setupBottom <= text.Y, $"{outcome.Text} starts at {text.Y}, above the page end {setupBottom}.");
            Assert.True(text.X + outcome.Bounds.Width + 12 <= cancel.TranslatePoint(default, window)!.Value.X + 0.5, outcome.Text);
        }
        window.Close();
    }

    /// <summary>Every first-start failure Core can report; Core's constructors reject the other combinations.</summary>
    private static IEnumerable<ManagedFirstInstallationResult> FirstStartFailures()
    {
        int?[] exitCodes = [null, .. Enumerable.Range(1, 40), unchecked((int)0xC0000005)];
        foreach (ManagedFirstInstallationLaunchStage stage in Enum.GetValues<ManagedFirstInstallationLaunchStage>())
        {
            foreach (ManagedFirstInstallationLaunchIssue issue in Enum.GetValues<ManagedFirstInstallationLaunchIssue>())
            {
                foreach (int? exitCode in exitCodes)
                {
                    if (TryCreate(ManagedFirstInstallationOutcome.InstalledButLaunchFailed, stage, issue, exitCode) is { } failed)
                    {
                        yield return failed;
                    }
                    if (TryCreate(ManagedFirstInstallationOutcome.RecoveryRequired, stage, issue, exitCode) is { } recovery)
                    {
                        yield return recovery;
                    }
                }
            }
        }
    }

    private static ManagedFirstInstallationResult? TryCreate(
        ManagedFirstInstallationOutcome outcome,
        ManagedFirstInstallationLaunchStage stage,
        ManagedFirstInstallationLaunchIssue issue,
        int? exitCode)
    {
        try
        {
            return new ManagedFirstInstallationResult(
                outcome, @"C:\Apps\NvtFwCombiner", ManagedAppVersion.Parse("1.0.7"),
                new ManagedFirstInstallationLaunchFailure(stage, issue, exitCode));
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static void UseLauncherStyles(Window window)
    {
        App launcher = new();
        launcher.Initialize();
        IStyle[] styles = [.. launcher.Styles];
        launcher.Styles.Clear();
        window.Styles.AddRange(styles);
    }

    /// <summary>Failed completion replaces Setup or Recovery with one message until Close is invoked.</summary>
    [AvaloniaTheory]
    [InlineData(12, "Another NVT FW Combiner process is active.")]
    [InlineData(13, "Installation health could not be checked completely.")]
    [InlineData(14, "NVT FW Combiner could not be started.")]
    [InlineData(15, "The Launcher setup payload is unavailable.")]
    [InlineData(16, "The Launcher setup payload did not pass verification.")]
    [InlineData(17, "NVT FW Combiner is already running or is still closing. Close it, then open the Launcher again.")]
    [InlineData(18, "The Launcher could not check or start NVT FW Combiner.")]
    public void FailedEntryShowsOneMessageAndCanClose(int exitCode, string expected)
    {
        using LauncherWindow previous = new();
        previous.Show();
        Window? current = previous;
        int shutdowns = 0;
        IClassicDesktopStyleApplicationLifetime desktop = DispatchProxy.Create<IClassicDesktopStyleApplicationLifetime, RunReportsListTests.ReportStorageProxy>();
        ((RunReportsListTests.ReportStorageProxy)desktop).Call = (method, args) =>
        {
            switch (method)
            {
                case "get_MainWindow":
                    return current;
                case "set_MainWindow":
                    current = Assert.IsType<Window>(Assert.Single(args!), exactMatch: false);
                    return null;
                case nameof(IClassicDesktopStyleApplicationLifetime.Shutdown):
                    shutdowns++;
                    return null;
                default:
                    throw new NotSupportedException(method);
            }
        };

        App.Complete(desktop, (DistributionLauncherExitCode)exitCode);
        Dispatcher.UIThread.RunJobs();

        Window window = Assert.IsType<Window>(current);
        Assert.False(previous.IsVisible);
        Assert.Equal(0, shutdowns);
        StackPanel panel = Assert.IsType<StackPanel>(window.Content);
        TextBlock text = Assert.Single(panel.Children.OfType<TextBlock>());
        Button close = Assert.Single(panel.Children.OfType<Button>());
        Assert.Equal(expected, text.Text);
        Assert.Equal("OutcomeText", text.Name);
        Assert.Equal("OutcomeText", AutomationProperties.GetAutomationId(text));
        Assert.Equal("Close", close.Content);
        Assert.Equal(HorizontalAlignment.Center, close.HorizontalContentAlignment);
        Assert.Equal(VerticalAlignment.Center, close.VerticalContentAlignment);
        Assert.True(close.IsEnabled);
        Assert.True(window.IsVisible);
        close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.False(window.IsVisible);
        Assert.Equal(1, shutdowns);
        previous.Close();
    }

    /// <summary>A damaged state file leaves no recovery session, so startup must explain why it cannot continue.</summary>
    [AvaloniaFact]
    public async Task DamagedSavedStateShowsMessageAndCloseWithoutRecoverySession()
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        _ = await PrepareMediaAsync(workspace);
        using ManagedDistributionLauncherHostServices host = CreateHost(workspace);
        _ = Directory.CreateDirectory(Path.GetDirectoryName(host.StatePath)!);
        File.WriteAllText(host.StatePath, "{}");
        ManagedDistributionLauncherHostResult entry = await host.RunAsync(TestContext.Current.CancellationToken);
        Assert.Null(entry.Recovery);
        Assert.Null(entry.Setup);
        DistributionLauncherExitCode code = NvtFwCombiner.DistributionLauncher.Program.MapExitCode(
            entry.PayloadIssue, entry.Entry?.Outcome, hasSetup: false);
        Assert.Equal(DistributionLauncherExitCode.RecoveryRequired, code);

        Window window = Assert.IsType<Window>(App.CreateOutcomeWindow(code));
        window.Show();
        StackPanel panel = Assert.IsType<StackPanel>(window.Content);
        Assert.Equal("The Launcher could not read the saved installation location. Contact support.",
            Assert.Single(panel.Children.OfType<TextBlock>()).Text);
        Button close = Assert.Single(panel.Children.OfType<Button>());
        Assert.Equal("Close", close.Content);
        close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.False(window.IsVisible);
        Assert.Equal("{}", File.ReadAllText(host.StatePath));
    }

    /// <summary>Success and deliberate cancellation of Setup, Recovery or startup close without a second window.</summary>
    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(11)]
    [InlineData(1223)]
    public void NonFailureEntryDoesNotCreateMessageWindow(int exitCode)
    {
        IClassicDesktopStyleApplicationLifetime desktop = DispatchProxy.Create<IClassicDesktopStyleApplicationLifetime, RunReportsListTests.ReportStorageProxy>();
        int shutdowns = 0;
        ((RunReportsListTests.ReportStorageProxy)desktop).Call = (method, _) =>
        {
            Assert.Equal(nameof(IClassicDesktopStyleApplicationLifetime.Shutdown), method);
            shutdowns++;
            return null;
        };
        App.Complete(desktop, (DistributionLauncherExitCode)exitCode);
        Assert.Equal(1, shutdowns);
    }

    /// <summary>A failed command-line invocation returns its exit code without opening any window.</summary>
    [AvaloniaTheory]
    [InlineData("--invalid", "")]
    [InlineData("--extract-release-payload", "\0")]
    public void CommandLineFailureDoesNotOpenMessageWindow(string command, string destination)
    {
        int windows = 0;
        using IDisposable opened = Window.WindowOpenedEvent.AddClassHandler<Window>((_, _) => windows++);

        string[] args = [command, destination];
        Assert.Equal(18, NvtFwCombiner.DistributionLauncher.Program.Main(args));

        Assert.Equal(0, windows);
    }

    /// <summary>Diagnosis without a plan states the observed condition and only offers applicable guidance.</summary>
    [AvaloniaTheory]
    [InlineData(ManagedSetupRecoveryOutcome.ManualInterventionRequired, "Automatic recovery is not safe for this installation.", true, false)]
    [InlineData(ManagedSetupRecoveryOutcome.HealthUnavailable, "Installation health could not be checked completely.", true, false)]
    [InlineData(ManagedSetupRecoveryOutcome.Busy, "Another NVT FW Combiner process is active.", false, false)]
    [InlineData(ManagedSetupRecoveryOutcome.NoRecoveryNeeded, "The installed files do not match this Launcher. Open NvtFwCombiner.DistributionLauncher.exe in the installed folder.", false, false)]
    [InlineData(ManagedSetupRecoveryOutcome.ManualInterventionRequired, "Automatic recovery is not safe for this installation.", true, true)]
    [InlineData(ManagedSetupRecoveryOutcome.HealthUnavailable, "Installation health could not be checked completely.", true, true)]
    [InlineData(ManagedSetupRecoveryOutcome.Busy, "Another NVT FW Combiner process is active.", false, true)]
    [InlineData(ManagedSetupRecoveryOutcome.NoRecoveryNeeded, "The installed files do not match this Launcher. Open NvtFwCombiner.DistributionLauncher.exe in the installed folder.", false, true)]
    public async Task RecoveryWithoutPlanShowsApplicableGuidance(
        ManagedSetupRecoveryOutcome outcome, string status, bool needsLocationGuidance, bool hasSavedState)
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        string statePath = workspace.PathFor("state.json");
        if (hasSavedState)
        {
            _ = workspace.Write("state.json", "{}"u8.ToArray());
        }
        ManagedSetupRecoveryDiagnosis diagnosis = Assert.IsType<ManagedSetupRecoveryDiagnosis>(Activator.CreateInstance(
            typeof(ManagedSetupRecoveryDiagnosis), BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null, args: [outcome, null, null], culture: null));
        ManagedDistributionLauncherRecoverySession recovery = new(
            workspace.Root,
            new JsonVersionManagerStateStore(statePath),
            (_, _) => ValueTask.FromResult(diagnosis),
            (_, _, _, _) => throw new NotSupportedException(),
            _ => throw new NotSupportedException());
        using LauncherWindow window = new(
            new ManagedDistributionLauncherHostResult(null, null, recovery, ManagedDistributionPayloadIssue.None),
            workspace.Root, static _ => { });
        TextBlock recoveryStatus = window.FindControl<TextBlock>("RecoveryStatusText")!;
        TaskCompletionSource presented = new(TaskCreationOptions.RunContinuationsAsynchronously);
        recoveryStatus.PropertyChanged += (_, change) =>
        {
            if (change.Property == TextBlock.TextProperty && recoveryStatus.Text == status)
            {
                _ = presented.TrySetResult();
            }
        };

        window.Show();
        await presented.Task.WaitAsync(NotificationWatchdog, TestContext.Current.CancellationToken);

        window.UpdateLayout();
        Assert.True(recoveryStatus.TextLayout.Width <= recoveryStatus.Bounds.Width, "The recovery status is cut off.");
        Assert.False(window.FindControl<TextBlock>("RecoveryIntroText")!.IsVisible);
        Assert.Equal(status, window.FindControl<TextBlock>("RecoveryStatusText")!.Text);
        Assert.Equal(needsLocationGuidance
            ? hasSavedState
                ? "Check that this folder and its drive are available, then open the Launcher again. If the folder was deleted, contact support."
                : "Copy this Launcher to a new folder on a local drive, with no NvtFwCombiner folder beside it, and open it there."
            : string.Empty, window.FindControl<TextBlock>("OutcomeText")!.Text);
        Assert.False(window.FindControl<Button>("PrimaryButton")!.IsEnabled);
        window.Close();
    }
}
