using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Threading;
using NvtFwCombiner.Bootstrap;

namespace NvtFwCombiner.DistributionLauncher;

internal sealed partial class App : Avalonia.Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    internal static int ConfigureAndRun(
        Task<ManagedDistributionLauncherHostResult> startup,
        string initialRoot,
        CancellationTokenSource lifetime)
    {
        _ = Program.BuildAvaloniaApp().SetupWithClassicDesktopLifetime([]);
        ClassicDesktopStyleApplicationLifetime desktop =
            (ClassicDesktopStyleApplicationLifetime)Current!.ApplicationLifetime!;
        desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        int exitCode = (int)DistributionLauncherExitCode.HostUnavailable;
        Task show = Dispatcher.CurrentDispatcher.InvokeAsync(ShowAsync);
        int status = desktop.Start();
        show.GetAwaiter().GetResult();
        return status == 0 ? exitCode : (int)DistributionLauncherExitCode.HostUnavailable;

        async Task ShowAsync()
        {
            bool shown = false;
            try
            {
                ManagedDistributionLauncherHostResult result;
                try
                {
                    result = await WaitForEntryAsync(startup, lifetime);
                }
                catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
                {
                    exitCode = (int)DistributionLauncherExitCode.Cancelled;
                    return;
                }
                catch (Exception exception) when (exception is
                    ArgumentException or FormatException or InvalidOperationException or IOException or UnauthorizedAccessException)
                {
                    result = new(null, null, null, Nvt.Core.Launcher.Setup.ManagedDistributionPayloadIssue.None);
                }
                exitCode = (int)Program.MapExitCode(result.PayloadIssue, result.Entry?.Outcome, result.Setup is not null);
                if (result.Setup is not null || result.Recovery is not null)
                {
                    desktop.MainWindow = new LauncherWindow(result, result.Entry!.ManagedRoot ?? initialRoot, code =>
                    {
                        exitCode = code;
                        Complete(desktop, (DistributionLauncherExitCode)code);
                    });
                }
                else if (CreateOutcomeWindow((DistributionLauncherExitCode)exitCode) is { } outcome)
                {
                    outcome.Closed += (_, _) => desktop.Shutdown();
                    desktop.MainWindow = outcome;
                }
                if (desktop.MainWindow is { } window)
                {
                    window.Show();
                    shown = true;
                }
            }
            finally
            {
                if (!shown)
                {
                    desktop.Shutdown();
                }
            }
        }
    }

    internal static async Task<ManagedDistributionLauncherHostResult> WaitForEntryAsync(
        Task<ManagedDistributionLauncherHostResult> startup,
        CancellationTokenSource lifetime)
    {
        if (startup.IsCompleted)
        {
            return await startup;
        }

        Window hint = CreateMessageWindow(new TextBlock { Text = "Checking installation...", Margin = new Thickness(32, 20) });
        hint.Closed += Closed;
        hint.Show();
        try
        {
            return await startup;
        }
        finally
        {
            hint.Closed -= Closed;
            hint.Close();
        }

        void Closed(object? sender, EventArgs args)
        {
            lifetime.Cancel();
        }
    }

    internal static void Complete(IClassicDesktopStyleApplicationLifetime desktop, DistributionLauncherExitCode exitCode)
    {
        Window? outcome = exitCode == DistributionLauncherExitCode.RecoveryRequired ? null : CreateOutcomeWindow(exitCode);
        if (outcome is null)
        {
            desktop.Shutdown();
            return;
        }
        desktop.MainWindow?.Hide();
        desktop.MainWindow = outcome;
        outcome.Closed += (_, _) => desktop.Shutdown();
        outcome.Show();
    }

    internal static Window? CreateOutcomeWindow(DistributionLauncherExitCode exitCode)
    {
        string? message = exitCode switch
        {
            DistributionLauncherExitCode.Busy => LauncherWindow.BusyOnEntryMessage,
            DistributionLauncherExitCode.HealthUnavailable =>
                $"Installation health could not be checked completely.\nLauncher exit code: {(int)exitCode}\nCheck the installation drive, then reopen the Launcher.",
            DistributionLauncherExitCode.LaunchFailed =>
                $"NVT FW Combiner could not be started.\nLauncher exit code: {(int)exitCode}\nReopen the Launcher. If it still fails, contact support.",
            DistributionLauncherExitCode.PayloadUnavailable => "The Launcher setup payload is unavailable.",
            DistributionLauncherExitCode.PayloadInvalid => "The Launcher setup payload did not pass verification.",
            DistributionLauncherExitCode.TerminationUnconfirmed => "NVT FW Combiner is already running or is still closing. Close it, then open the Launcher again.",
            DistributionLauncherExitCode.HostUnavailable => "The Launcher could not check or start NVT FW Combiner.",
            DistributionLauncherExitCode.RecoveryRequired => "The Launcher could not read the saved installation location. Contact support.",
            DistributionLauncherExitCode.LaunchInstalled or DistributionLauncherExitCode.SetupRequired or DistributionLauncherExitCode.Cancelled or _ => null,
        };
        if (message is null)
        {
            return null;
        }
        TextBlock text = new() { Name = "OutcomeText", Text = message, MaxWidth = 440, TextWrapping = TextWrapping.Wrap };
        AutomationProperties.SetAutomationId(text, text.Name);
        Button close = new()
        {
            Content = "Close",
            Classes = { "launcher-action", "actionNeutral" },
            HorizontalAlignment = HorizontalAlignment.Right,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        Window window = CreateMessageWindow(new StackPanel { Margin = new Thickness(32, 20), Spacing = 16, Children = { text, close } });
        close.Click += (_, _) => window.Close();
        return window;
    }

    private static Window CreateMessageWindow(Control content)
    {
        return new()
        {
            Title = "NVT FW Combiner",
            Content = content,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            SizeToContent = SizeToContent.WidthAndHeight,
            CanResize = false,
        };
    }
}
