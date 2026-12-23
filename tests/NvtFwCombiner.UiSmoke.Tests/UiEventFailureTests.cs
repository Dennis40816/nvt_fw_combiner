using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Nvt.Core.Launcher.Setup;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Application.VersionManagement;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.DistributionLauncher;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>An exception that escapes an async UI handler is shown to the user and does not end the process.</summary>
public sealed class UiEventFailureTests
{
    /// <summary>A real click handler reports through the shell toast and the Message center, then lets go of the layer.</summary>
    [AvaloniaFact]
    public async Task FailedHandlerIsShownAboveSettingsAndRecorded()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ui-event-failure");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        MainWindowViewModel shell = host.Shell;
        shell.ShowHexEditorCommand.Execute(null);
        var panel = new HexEditorPanel
        {
            DataContext = shell.HexEditorWorkspace,
            PickFirmwareFileAsync = static async (_, _) =>
            {
                await Task.Yield();
                throw new InvalidOperationException("picker broke");
            },
        };
        Assert.IsType<Panel>(host.Window.Content, exactMatch: false).Children.Add(panel);
        shell.OpenSettingsCommand.Execute(null);
        host.Render();

        Button open = Assert.Single(panel.GetVisualDescendants().OfType<Button>(),
            button => Equals(button.Content, shell.HexEditorWorkspace.Text.BrowseLabel));
        open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.True(shell.Reports.HasReportToast);
        Assert.Equal("Unexpected error", shell.Reports.ShellToastTitle);
        Assert.Equal("picker broke", shell.Reports.ReportToastText);
        StackPanel layer = host.Window.FindControl<StackPanel>("ReportToastLayer")!;
        Assert.True(layer.ZIndex > host.Window.FindControl<ContentControl>("SettingsModalHost")!.ZIndex);
        shell.MessageCenter.OpenCommand.Execute(null);
        MessageCenterActivityItem entry = Assert.Single(shell.MessageCenter.ActivityItems,
            item => item.Severity == SystemActivitySeverity.Error);
        Assert.Equal("Unexpected error", entry.Title);

        shell.Reports.DismissReportToastCommand.Execute(null);
        Assert.Equal(0, layer.ZIndex);
    }

    /// <summary>A failure reported by a view model, with no control, is raised above Settings as well.</summary>
    [AvaloniaFact]
    public async Task ViewModelFailureIsShownAboveSettings()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ui-event-view-model-failure");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        host.Shell.OpenSettingsCommand.Execute(null);

        host.Shell.Settings.ReportUiFailure("Refresh", new IOException("refresh broke"));

        Assert.Equal("refresh broke", host.Shell.Reports.ReportToastText);
        Assert.Equal(1, host.Window.FindControl<StackPanel>("ReportToastLayer")!.ZIndex);
    }

    /// <summary>The launcher shows the same failure on its existing outcome line.</summary>
    [AvaloniaFact]
    public void FailedLauncherHandlerIsShownOnTheOutcomeLine()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ui-event-launcher-failure");
        using var window = new LauncherWindow(
            new ManagedDistributionLauncherHostResult(
                null, new FailingSetup(), null, ManagedDistributionPayloadIssue.None),
            workspace.Root,
            static _ => { });
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("Unexpected error: setup broke", window.FindControl<TextBlock>("OutcomeText")!.Text);
        Assert.True(window.FindControl<Button>("EditLocationButton")!.IsEnabled);
        window.Close();
    }

    /// <summary>Running out of memory in a handler is not recovered: it reaches the dispatcher unhandled.</summary>
    [AvaloniaFact]
    public void OutOfMemoryInAHandlerStillEndsTheProcess()
    {
        List<string> shown = [];

        UiEvents.Run("Refresh", static () => throw new InsufficientMemoryException("no memory"),
            (_, failure) => shown.Add(failure.Message));

        _ = Assert.Throws<InsufficientMemoryException>(() => Dispatcher.UIThread.RunJobs());
        Assert.Empty(shown);
    }

    private sealed class FailingSetup : IManagedFirstInstallationExperience
    {
        public ValueTask<ManagedFirstInstallationPlanResult> PrepareAsync(
            string managedRoot, CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("setup broke");
        }

        public ValueTask<ManagedFirstInstallationResult> InstallAndLaunchAsync(
            ManagedFirstInstallationPlan plan, CancellationToken cancellationToken,
            IProgress<ManagedFirstInstallationProgress>? progress = null)
        {
            throw new NotSupportedException();
        }
    }
}
