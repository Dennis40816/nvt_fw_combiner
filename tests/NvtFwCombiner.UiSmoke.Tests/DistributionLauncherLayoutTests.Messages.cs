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
    /// <summary>Launcher messages have sentence titles and steps, with labeled facts in between.</summary>
    [AvaloniaFact]
    public void LauncherMessagesHaveSentenceTitlesAndLabeledFacts()
    {
        using LauncherWindow window = new();
        TextBlock outcome = window.FindControl<TextBlock>("OutcomeText")!;
        TextBlock status = window.FindControl<TextBlock>("SourceStatusText")!;
        ManagedAppVersion version = ManagedAppVersion.Parse("1.0.7");
        IEnumerable<ManagedFirstInstallationResult> results = Enum.GetValues<ManagedFirstInstallationOutcome>()
            .Where(static value => value != ManagedFirstInstallationOutcome.InstalledButLaunchFailed)
            .Select(value => new ManagedFirstInstallationResult(value, @"C:\Apps\NvtFwCombiner", version))
            .Concat(FirstStartFailures());

        Assert.All(results, result =>
        {
            window.PresentInstallationResult(result);
            AssertMessage(outcome.Text);
            Assert.DoesNotContain('\n', status.Text!);
        });

        static void AssertMessage(string? text)
        {
            Assert.NotNull(text);
            string[] lines = text.Split('\n');
            Assert.EndsWith(".", lines[0], StringComparison.Ordinal);
            Assert.All(lines.Skip(1).SkipLast(1), static fact =>
                Assert.Matches(@"^[A-Za-z]+(?: [A-Za-z]+)*: \S.*(?<!\.)$", fact));
            Assert.EndsWith(".", lines[^1], StringComparison.Ordinal);
        }
    }

    /// <summary>First-start failures keep the status in view and the message clear of the page and buttons.</summary>
    [AvaloniaTheory]
    [InlineData(960, 640)]
    [InlineData(760, 560)]
    public void FirstStartFailureTextStaysClearOfThePageAndButtons(int width, int height)
    {
        using LauncherWindow window = new() { Width = width, Height = height };
        UseLauncherStyles(window);
        window.Show();
        ScrollViewer scroll = window.FindControl<ScrollViewer>("SetupScroll")!;
        Grid setup = window.FindControl<Grid>("SetupPanel")!;
        TextBlock status = window.FindControl<TextBlock>("SourceStatusText")!;
        TextBlock outcome = window.FindControl<TextBlock>("OutcomeText")!;
        Button cancel = window.FindControl<Button>("CancelButton")!;

        ManagedFirstInstallationResult[] results = [.. FirstStartFailures()];
        Assert.Equal(4, results.Select(static result => result.LaunchFailure!.Stage).Distinct().Count());
        foreach (ManagedFirstInstallationResult result in results)
        {
            window.PresentInstallationResult(result);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Rect statusBounds = new(status.TranslatePoint(default, scroll)!.Value, status.Bounds.Size);
            Assert.True(status.IsEffectivelyVisible && new Rect(scroll.Viewport).Contains(statusBounds),
                $"Status {statusBounds} must be visible inside the Setup viewport {scroll.Viewport}.");
            AssertNoSetupProgressOverlap(setup, outcome, window);
            Point text = outcome.TranslatePoint(default, window)!.Value;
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
    [InlineData(12, "Another copy is running.\nReason: NVT FW Combiner or the Launcher is open\nClose the other copy, then reopen the Launcher.")]
    [InlineData(13, "Installation health could not be checked completely.\nLauncher exit code: 13\nCheck the installation drive, then reopen the Launcher.")]
    [InlineData(14, "NVT FW Combiner could not be started.\nLauncher exit code: 14\nReopen the Launcher. If it still fails, contact support.")]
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
    [InlineData(ManagedSetupRecoveryOutcome.ManualInterventionRequired, "Setup cannot recover automatically.", "Copy the Launcher to an empty local folder and open it there.", false)]
    [InlineData(ManagedSetupRecoveryOutcome.HealthUnavailable, "Setup could not check the installation.", "Copy the Launcher to an empty local folder and open it there.", false)]
    [InlineData(ManagedSetupRecoveryOutcome.Busy, "Another copy is running.\nReason: NVT FW Combiner or the Launcher is open\nClose the other copy, then reopen the Launcher.", null, false)]
    [InlineData(ManagedSetupRecoveryOutcome.NoRecoveryNeeded, "The installed files do not match this Launcher.\nFile: NvtFwCombiner.DistributionLauncher.exe\nOpen this file in the installed folder.", null, false)]
    [InlineData(ManagedSetupRecoveryOutcome.ManualInterventionRequired, "Setup cannot recover automatically.", "Contact support with the folder path.", true)]
    [InlineData(ManagedSetupRecoveryOutcome.HealthUnavailable, "Setup could not check the installation.", "Check the folder and drive, then reopen the Launcher.", true)]
    [InlineData(ManagedSetupRecoveryOutcome.Busy, "Another copy is running.\nReason: NVT FW Combiner or the Launcher is open\nClose the other copy, then reopen the Launcher.", null, true)]
    [InlineData(ManagedSetupRecoveryOutcome.NoRecoveryNeeded, "The installed files do not match this Launcher.\nFile: NvtFwCombiner.DistributionLauncher.exe\nOpen this file in the installed folder.", null, true)]
    public async Task RecoveryWithoutPlanShowsApplicableGuidance(
        ManagedSetupRecoveryOutcome outcome, string status, string? step, bool hasSavedState)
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
        string suffix = Path.Combine(hasSavedState ? "Production" : "Validation", "NvtFwCombiner");
        ManagedDistributionLauncherRecoverySession recovery = new(
            Path.Combine(workspace.Root, "Engineering tools", "Display firmware", "Desktop installations", suffix),
            new JsonVersionManagerStateStore(statePath),
            (_, _) => ValueTask.FromResult(diagnosis),
            (_, _, _, _) => throw new NotSupportedException(),
            _ => throw new NotSupportedException());
        using LauncherWindow window = new(
            new ManagedDistributionLauncherHostResult(null, null, recovery, ManagedDistributionPayloadIssue.None),
            workspace.Root, static _ => { });
        string expected = step is null ? status : $"{status}\nFolder: {suffix}\n{step}";
        TextBlock recoveryStatus = window.FindControl<TextBlock>("RecoveryStatusText")!;
        TaskCompletionSource presented = new(TaskCreationOptions.RunContinuationsAsynchronously);
        recoveryStatus.PropertyChanged += (_, change) =>
        {
            if (change.Property == TextBlock.TextProperty && recoveryStatus.Text == expected)
            {
                _ = presented.TrySetResult();
            }
        };

        window.Show();
        await presented.Task.WaitAsync(NotificationWatchdog, TestContext.Current.CancellationToken);

        window.UpdateLayout();
        Assert.True(recoveryStatus.TextLayout.Width <= recoveryStatus.Bounds.Width, "The recovery status is cut off.");
        Assert.False(window.FindControl<TextBlock>("RecoveryIntroText")!.IsVisible);
        Assert.Equal(expected, recoveryStatus.Text);
        Assert.Equal(step is null ? null : recovery.ManagedRoot, ToolTip.GetTip(recoveryStatus));
        TextBlock root = window.FindControl<TextBlock>("RecoveryRootText")!;
        Assert.Equal(step is null ? $"Folder: {suffix}" : string.Empty, root.Text ?? string.Empty);
        Assert.Equal(step is null ? recovery.ManagedRoot : null, ToolTip.GetTip(root));
        Assert.Equal(step is null, root.IsVisible);
        Assert.Equal(string.Empty, window.FindControl<TextBlock>("OutcomeText")!.Text);
        Assert.False(window.FindControl<Button>("PrimaryButton")!.IsEnabled);
        window.Close();
    }
}
