using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Markup.Xaml;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia;

/// <summary>Avalonia application bootstrapper.</summary>
public sealed partial class App : global::Avalonia.Application
{
    /// <summary>Gets UI startup state parsed by the process entry point.</summary>
    internal static UiLaunchOptions StartupOptions { get; private set; } = UiLaunchOptions.Empty;

    /// <summary>Gets the opt-in startup trace associated with this process.</summary>
    internal static StartupTraceSession StartupTrace { get; private set; } = StartupTraceSession.Disabled;

    internal static PresentationHostServices? HostServices { get; private set; }

    private static Task<(ShellPreferenceSnapshot Snapshot, string? ReadError)> _startupPreferences =
        Task.FromResult((ShellPreferenceSnapshot.Default, (string?)null));

    // Fluent fixes placeholders at half opacity inside its template, near 2:1. A style cannot override that value.
    static App()
    {
        _ = TemplatedControl.TemplateAppliedEvent.AddClassHandler<TextBox>(static (_, args) =>
            args.NameScope.Find<TextBlock>("PART_Placeholder")?.Opacity = 1);
    }

    /// <summary>Sets the dependency graph, UI startup state, and opt-in trace before framework initialization.</summary>
    internal static void SetStartup(
        PresentationHostServices hostServices,
        UiLaunchOptions startupOptions,
        StartupTraceSession startupTrace,
        Task<(ShellPreferenceSnapshot Snapshot, string? ReadError)> startupPreferences)
    {
        (HostServices, StartupOptions, StartupTrace, _startupPreferences) = (
            hostServices ?? throw new ArgumentNullException(nameof(hostServices)),
            startupOptions ?? throw new ArgumentNullException(nameof(startupOptions)),
            startupTrace ?? throw new ArgumentNullException(nameof(startupTrace)),
            startupPreferences ?? throw new ArgumentNullException(nameof(startupPreferences)));
    }

    /// <summary>Loads the compiled Avalonia XAML for the application.</summary>
    public override void Initialize()
    {
        StartupTrace.Mark("application-xaml.started");
        AvaloniaXamlLoader.Load(this);
        StartupTrace.Mark("application-xaml.ready");
    }

    /// <summary>Creates the desktop main window when the framework lifetime is ready.</summary>
    public override void OnFrameworkInitializationCompleted()
    {
        StartupTrace.Mark("framework-initialization.started");
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            (ShellPreferenceSnapshot preferences, string? preferencesReadError) = _startupPreferences.GetAwaiter().GetResult();
            StartupTrace.Mark("shell-preferences.loaded");
            var window = new MainWindow(
                StartupOptions,
                StartupTrace,
                HostServices ?? throw new InvalidOperationException("Presentation host services are not configured."),
                preferences, preferencesReadError);
            desktop.MainWindow = window;
            if (StartupOptions.CapturePath is not null)
            {
                desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                window.Closed += (_, _) => desktop.Shutdown(window.LaunchCoordinator.CaptureSession.CaptureExitCode ?? 70);
            }
            StartupTrace.Mark("main-window.assigned");
        }

        base.OnFrameworkInitializationCompleted();
        StartupTrace.Mark("framework-initialization.completed");
    }
}
