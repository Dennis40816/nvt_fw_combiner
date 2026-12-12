using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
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
            try
            {
                ManagedDistributionLauncherHostResult result = await WaitForEntryAsync(startup, lifetime);
                exitCode = (int)Program.MapExitCode(result.PayloadIssue, result.Entry?.Outcome, result.Setup is not null);
                if (result.Setup is not null || result.Recovery is not null)
                {
                    desktop.ShutdownMode = ShutdownMode.OnLastWindowClose;
                    desktop.MainWindow = new LauncherWindow(result, result.Entry!.ManagedRoot ?? initialRoot, code =>
                    {
                        exitCode = code;
                        desktop.Shutdown();
                    });
                    desktop.MainWindow.Show();
                }
            }
            catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
            {
                exitCode = (int)DistributionLauncherExitCode.Cancelled;
            }
            finally
            {
                if (desktop.MainWindow is null)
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

        Window hint = new()
        {
            Title = "NVT FW Combiner",
            Content = new TextBlock { Text = "Checking installation...", Margin = new Thickness(32, 20) },
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            SizeToContent = SizeToContent.WidthAndHeight,
            CanResize = false,
        };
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
}
