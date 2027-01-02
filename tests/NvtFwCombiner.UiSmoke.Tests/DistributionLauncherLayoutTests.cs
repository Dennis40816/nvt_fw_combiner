using Nvt.Core.Launcher.Setup;
using System.Reflection;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.DistributionLauncher;
using NvtFwCombiner.TestSupport;
using Nvt.Core.Launcher.Contracts;
using ManagedLauncherEntryOutcome = Nvt.Core.Launcher.Setup.ManagedLauncherEntryOutcome;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Entry behavior and measured geometry for the standalone distribution Launcher.</summary>
[Collection(UiProcessWideObservationCollection.Name)]
public sealed partial class DistributionLauncherLayoutTests
{
    /// <summary>A selected existing parent yields an absent managed child suitable for first installation.</summary>
    [Fact]
    public void SelectedInstallLocationUsesManagedChildOfExistingParent()
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();

        string root = LauncherWindow.GetSelectedManagedRoot(workspace.Root);

        Assert.True(Directory.Exists(workspace.Root));
        Assert.Equal(Path.Combine(workspace.Root, "NvtFwCombiner"), root);
        Assert.False(Directory.Exists(root));
    }

    /// <summary>Closing the checking hint cancels the pending entry through the launcher lifetime.</summary>
    [AvaloniaFact]
    public async Task ClosingCheckingInstallationCancelsEntry()
    {
        using CancellationTokenSource lifetime = new();
        TaskCompletionSource<ManagedDistributionLauncherHostResult> startup =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        Window? hint = null;
        using IDisposable opened = Window.WindowOpenedEvent.AddClassHandler<Window>((window, _) => hint = window);

        Task<ManagedDistributionLauncherHostResult> waiting = App.WaitForEntryAsync(
            startup.Task.WaitAsync(lifetime.Token), lifetime);
        Assert.NotNull(hint);
        Assert.Equal("Checking installation...", Assert.IsType<TextBlock>(hint.Content).Text);
        hint.Close();

        Assert.True(lifetime.IsCancellationRequested);
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
    }

    /// <summary>A fresh entry installs the reviewed version and closes successfully after READY.</summary>
    [AvaloniaFact]
    public async Task FreshLauncherEntryInstallsAndReachesReady()
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        UpdateCatalogVersionSnapshot package = await PrepareMediaAsync(workspace);
        using ManagedDistributionLauncherHostServices host = CreateHost(workspace);

        ManagedDistributionLauncherHostResult entry = await host.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ManagedLauncherEntryOutcome.SetupRequired, entry.Entry?.Outcome);
        await InstallAndAssertReadyAsync(host, entry, package);
    }

    /// <summary>Packaged smoke can read exact terminal Setup diagnostics through UI Automation.</summary>
    [AvaloniaFact]
    public async Task SetupDiagnosticsExposeStableAutomationIds()
    {
        using var window = new LauncherWindow();
        window.Show();
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Loaded);

        foreach (string name in new[]
        {
            "SourceStatusText",
            "OperationProgressText",
            "OutcomeText",
            "PrimaryButton",
        })
        {
            Control control = Assert.IsType<Control>(
                window.FindControl<Control>(name),
                exactMatch: false);
            Assert.Equal(name, AutomationProperties.GetAutomationId(control));
        }
    }

    /// <summary>Long sibling locations show the complete target and expose the same full path on hover.</summary>
    [AvaloniaTheory]
    [InlineData("Production")]
    [InlineData("Validation")]
    public void LongSetupLocationKeepsTheSelectedFolderVisible(string folder)
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        string parent = Path.Combine(workspace.Root, "Engineering tools", "Display firmware", "Desktop installations", folder);
        string root = LauncherWindow.GetSelectedManagedRoot(parent);
        using LauncherWindow window = new(null, root, static _ => { }) { Width = 760, Height = 560 };
        window.Show();
        window.UpdateLayout();

        TextBlock path = window.FindControl<TextBlock>("InstallLocationText")!;
        Assert.Equal(root, path.Text);
        Assert.Equal(root, ToolTip.GetTip(path));
        Assert.True(path.TextLayout.TextLines.Count > 1);
        Assert.All(path.TextLayout.TextLines, line => Assert.False(line.HasCollapsed));
        Assert.InRange(path.TextLayout.Width, 1, path.Bounds.Width + 0.5);
        Assert.InRange(path.TextLayout.Height, 1, path.Bounds.Height + 0.5);
        window.Close();
    }

    /// <summary>The approved compact pencil remains outside rather than overlaying the path field.</summary>
    [AvaloniaFact]
    public async Task SetupPathPencilIsCompactAndOutsideThePathField()
    {
        using var window = new LauncherWindow();
        window.Show();
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Loaded);

        Border path = Assert.IsType<Border>(window.FindControl<Border>("InstallLocationField"));
        Button pencil = Assert.IsType<Button>(window.FindControl<Button>("EditLocationButton"));

        Assert.InRange(pencil.Bounds.Width, 31.5, 32.5);
        // The Core icon role has no padding, so each glyph declares the size it had before: pencil 16, close 18.
        Button close = Assert.Single(window.GetVisualDescendants().OfType<Button>(), button => button.Classes.Contains("launcher-close"));
        Assert.Equal(new Size(16, 16), Assert.IsType<Avalonia.Controls.Shapes.Path>(pencil.Content).Bounds.Size);
        Assert.Equal(new Size(18, 18), Assert.IsType<Avalonia.Controls.Shapes.Path>(close.Content).Bounds.Size);
        Assert.True(
            pencil.Bounds.Left >= path.Bounds.Right,
            $"Expected external pencil after path field, got field {path.Bounds} and pencil {pencil.Bounds}.");
    }

    /// <summary>The action row follows the approved setup content axis and centers both button labels.</summary>
    [AvaloniaFact]
    public async Task SetupActionsAlignWithTheContentPanelAndCenterTheirLabels()
    {
        using var window = new LauncherWindow();
        window.Show();
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Loaded);

        Grid setup = Assert.IsType<Grid>(window.FindControl<Grid>("SetupPanel"));
        Grid actions = Assert.IsType<Grid>(window.FindControl<Grid>("ActionPanel"));
        Button cancel = Assert.IsType<Button>(window.FindControl<Button>("CancelButton"));
        Button primary = Assert.IsType<Button>(window.FindControl<Button>("PrimaryButton"));

        double setupLeft = Assert.IsType<Point>(setup.TranslatePoint(default, window)).X;
        double actionsLeft = Assert.IsType<Point>(actions.TranslatePoint(default, window)).X;
        Assert.True(
            Math.Abs(actionsLeft - setupLeft) <= 0.5,
            $"Expected aligned left edges, got setup {setupLeft} and actions {actionsLeft}.");
        Assert.True(
            Math.Abs(actionsLeft + actions.Bounds.Width - setupLeft - setup.Bounds.Width) <= 0.5,
            $"Expected aligned right edges, got setup {setup.Bounds} and actions {actions.Bounds}.");
        Assert.InRange(Math.Abs(cancel.Bounds.Top - primary.Bounds.Top), 0, 0.5);
        Assert.InRange(Math.Abs(cancel.Bounds.Height - primary.Bounds.Height), 0, 0.5);
        Assert.Equal(HorizontalAlignment.Center, cancel.HorizontalContentAlignment);
        Assert.Equal(VerticalAlignment.Center, cancel.VerticalContentAlignment);
        Assert.Equal(HorizontalAlignment.Center, primary.HorizontalContentAlignment);
        Assert.Equal(VerticalAlignment.Center, primary.VerticalContentAlignment);
        Assert.Equal(cancel.Padding, primary.Padding);
    }

    /// <summary>The one progress region renders measured and unknown work without changing commands.</summary>
    [AvaloniaFact]
    public async Task SetupOperationProgressRendersActualPercentAndIndeterminateStages()
    {
        using var window = new LauncherWindow();
        window.Show();
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Loaded);

        Grid panel = Assert.IsType<Grid>(window.FindControl<Grid>("OperationProgressPanel"));
        TextBlock text = Assert.IsType<TextBlock>(window.FindControl<TextBlock>("OperationProgressText"));
        ProgressBar progress = Assert.IsType<ProgressBar>(window.FindControl<ProgressBar>("OperationProgressBar"));
        Button primary = Assert.IsType<Button>(window.FindControl<Button>("PrimaryButton"));
        Grid setup = Assert.IsType<Grid>(window.FindControl<Grid>("SetupPanel"));
        MethodInfo? setProgress = typeof(LauncherWindow).GetMethod(
            "SetOperationProgress",
            BindingFlags.Instance | BindingFlags.NonPublic);
        MethodInfo? presentProgress = typeof(LauncherWindow).GetMethod(
            "PresentOperationProgress",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(setProgress);
        Assert.NotNull(presentProgress);

        Assert.Equal(3, progress.Height);
        Assert.Equal(new Thickness(0, 0, 0, 18), panel.Margin);
        Assert.Equal(9, text.Margin.Bottom);
        Assert.False(panel.IsVisible);
        Assert.False(progress.IsVisible);
        Assert.False(progress.IsIndeterminate);
        Assert.False(progress.ShowProgressText);
        Point primaryBefore = Assert.IsType<Point>(primary.TranslatePoint(default, window));

        _ = setProgress.Invoke(window, [true]);
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Loaded);
        Assert.True(panel.IsVisible);
        Assert.True(progress.IsVisible);
        Assert.True(progress.IsIndeterminate);
        Assert.Equal("Preparing installation…", text.Text);
        bool primaryEnabled = primary.IsEnabled;
        Point primaryAfter = Assert.IsType<Point>(primary.TranslatePoint(default, window));
        Assert.InRange(Math.Abs(primaryAfter.X - primaryBefore.X), 0, 0.5);
        Assert.InRange(Math.Abs(primaryAfter.Y - primaryBefore.Y), 0, 0.5);
        AssertProgressLeftEdgesAligned(text, progress, window);
        AssertNoSetupProgressOverlap(setup, panel, window);

        _ = presentProgress.Invoke(window,
        [
            new ManagedFirstInstallationProgress(
                ManagedFirstInstallationProgressStage.ReadingPackage,
                42,
                100),
        ]);
        Assert.False(progress.IsIndeterminate);
        Assert.Equal(42, progress.Value);
        Assert.Equal("Downloading update package — 42%", text.Text);
        Assert.Equal(primaryEnabled, primary.IsEnabled);

        _ = presentProgress.Invoke(window,
        [
            ManagedFirstInstallationProgress.Indeterminate(
                ManagedFirstInstallationProgressStage.FinalizingInstallation),
        ]);
        Assert.True(progress.IsIndeterminate);
        Assert.Equal("Finalizing installation…", text.Text);
        Assert.Equal(primaryEnabled, primary.IsEnabled);

        _ = setProgress.Invoke(window, [false]);
        Assert.False(panel.IsVisible);
        Assert.False(progress.IsVisible);
        Assert.False(progress.IsIndeterminate);
        Assert.Equal(string.Empty, text.Text);

        window.Width = 760;
        window.Height = 560;
        _ = setProgress.Invoke(window, [true]);
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Loaded);
        AssertProgressLeftEdgesAligned(text, progress, window);
        AssertNoSetupProgressOverlap(setup, panel, window);
        _ = setProgress.Invoke(window, [false]);

        _ = presentProgress.Invoke(window,
        [
            new ManagedFirstInstallationProgress(
                ManagedFirstInstallationProgressStage.ReadingPackage,
                99,
                100),
        ]);
        Assert.False(panel.IsVisible);
        Assert.False(progress.IsVisible);
        Assert.False(progress.IsIndeterminate);
        Assert.Equal(string.Empty, text.Text);
    }

    private static void AssertProgressLeftEdgesAligned(
        Control text,
        Control progress,
        Visual window)
    {
        Point textOrigin = Assert.IsType<Point>(text.TranslatePoint(default, window));
        Point progressOrigin = Assert.IsType<Point>(progress.TranslatePoint(default, window));
        Assert.True(
            Math.Abs(textOrigin.X - progressOrigin.X) <= 0.5,
            $"Expected aligned progress left edges, got text {textOrigin.X} and bar {progressOrigin.X}.");
    }

    private static void AssertNoSetupProgressOverlap(
        Control setup,
        Control progress,
        Visual window)
    {
        Point setupOrigin = Assert.IsType<Point>(setup.TranslatePoint(default, window));
        Point progressOrigin = Assert.IsType<Point>(progress.TranslatePoint(default, window));
        Assert.True(
            setupOrigin.Y + setup.Bounds.Height <= progressOrigin.Y,
            $"Setup bottom {setupOrigin.Y + setup.Bounds.Height} overlaps progress top {progressOrigin.Y}.");
    }

    /// <summary>Launcher admission failures show the observed cause without leaking raw internals.</summary>
    [AvaloniaFact]
    public void SetupFailureTextShowsInheritedContextExitReason()
    {
        using LauncherWindow window = new();
        ManagedFirstInstallationResult result = new(
            ManagedFirstInstallationOutcome.InstalledButLaunchFailed,
            @"C:\private\managed-root",
            ManagedAppVersion.Parse("1.0.7"),
            new ManagedFirstInstallationLaunchFailure(
                ManagedFirstInstallationLaunchStage.LauncherAdmission,
                ManagedFirstInstallationLaunchIssue.InvalidInheritedContext,
                22));

        window.PresentInstallationResult(result);
        TextBlock outcome = window.FindControl<TextBlock>("OutcomeText")!;
        string? text = outcome.Text;

        Assert.Equal(
            "NVT FW Combiner could not start.\nReason: Startup information was incomplete\nReopen the Launcher for recovery, or contact support if none is offered.",
            text);
        Assert.Equal("LauncherAdmission · InvalidInheritedContext\nExit code: 22", ToolTip.GetTip(outcome));
        Assert.DoesNotContain("InvalidInheritedContext", text, StringComparison.Ordinal);
        Assert.DoesNotContain(result.ManagedRoot, text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(" at ", text, StringComparison.Ordinal);
    }

    /// <summary>Timeouts remain factual when no child exit code was observed.</summary>
    [AvaloniaFact]
    public void SetupFailureTextDoesNotInventAnExitCodeForTimeout()
    {
        using LauncherWindow window = new();
        ManagedFirstInstallationResult result = new(
            ManagedFirstInstallationOutcome.InstalledButLaunchFailed,
            @"C:\private\managed-root",
            ManagedAppVersion.Parse("1.0.7"),
            new ManagedFirstInstallationLaunchFailure(
                ManagedFirstInstallationLaunchStage.BootstrapStart,
                ManagedFirstInstallationLaunchIssue.TimedOut));

        window.PresentInstallationResult(result);
        TextBlock outcome = window.FindControl<TextBlock>("OutcomeText")!;

        Assert.Equal(
            "NVT FW Combiner could not start.\nReason: Startup took too long\nReopen the Launcher for recovery, or contact support if none is offered.",
            outcome.Text);
        Assert.DoesNotContain("exit code:", outcome.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("BootstrapStart · TimedOut", ToolTip.GetTip(outcome));
    }

    /// <summary>A planning result cannot be presented as a completed installation.</summary>
    [AvaloniaFact]
    public void SetupFailureTextRejectsMalformedFinalResult()
    {
        using LauncherWindow window = new();
        ManagedFirstInstallationResult result = new(
            ManagedFirstInstallationOutcome.ReadyToInstall,
            @"C:\private\managed-root",
            ManagedAppVersion.Parse("1.0.7"));

        window.PresentInstallationResult(result);
        TextBlock outcome = window.FindControl<TextBlock>("OutcomeText")!;
        string? text = outcome.Text;

        Assert.Equal(
            "Setup could not confirm the installation.\nFolder: managed-root\nReopen the Launcher for recovery, or contact support if none is offered.",
            text);
        Assert.Equal(result.ManagedRoot, ToolTip.GetTip(outcome));
        Assert.DoesNotContain(result.ManagedRoot, text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("ManagedFirstInstallation", text, StringComparison.Ordinal);
    }

    /// <summary>A promoted-root failure cannot leave Install or destination editing available.</summary>
    [AvaloniaFact]
    public async Task SetupFailureBecomesTerminalRecoveryOnlyState()
    {
        using var window = new LauncherWindow();
        window.Show();
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Loaded);
        FieldInfo? planField = typeof(LauncherWindow).GetField(
            "_installationPlan",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(planField);
        planField.SetValue(
            window,
            RuntimeHelpers.GetUninitializedObject(typeof(ManagedFirstInstallationPlan)));
        ManagedFirstInstallationResult result = new(
            ManagedFirstInstallationOutcome.InstalledButLaunchFailed,
            @"C:\private\managed-root",
            ManagedAppVersion.Parse("1.0.7"),
            new ManagedFirstInstallationLaunchFailure(
                ManagedFirstInstallationLaunchStage.LauncherAdmission,
                ManagedFirstInstallationLaunchIssue.InvalidInheritedContext,
                22));

        window.PresentInstallationResult(result);

        Button install = Assert.IsType<Button>(window.FindControl<Button>("PrimaryButton"));
        Button edit = Assert.IsType<Button>(window.FindControl<Button>("EditLocationButton"));
        TextBlock status = Assert.IsType<TextBlock>(window.FindControl<TextBlock>("SourceStatusText"));
        TextBlock outcome = Assert.IsType<TextBlock>(window.FindControl<TextBlock>("OutcomeText"));
        Assert.Null(planField.GetValue(window));
        Assert.False(install.IsEnabled);
        Assert.False(edit.IsEnabled);
        Assert.Equal("Recovery required", install.Content);
        Assert.Equal("●  Recovery required", status.Text);
        AssertStatusBrush(status, "NfcWarningTextBrush");
        Assert.Equal(result.ManagedRoot, ToolTip.GetTip(status));
        Assert.Contains("\nReason: Startup information was incomplete\n", outcome.Text, StringComparison.Ordinal);
    }

    /// <summary>A recovery-owned result without a launch receipt is still terminal in Setup.</summary>
    [AvaloniaFact]
    public async Task SetupRecoveryOutcomeWithoutLaunchFailureBecomesTerminal()
    {
        using var window = new LauncherWindow();
        window.Show();
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Loaded);
        FieldInfo? planField = typeof(LauncherWindow).GetField(
            "_installationPlan",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(planField);
        planField.SetValue(
            window,
            RuntimeHelpers.GetUninitializedObject(typeof(ManagedFirstInstallationPlan)));

        window.PresentInstallationResult(new ManagedFirstInstallationResult(
            ManagedFirstInstallationOutcome.RecoveryRequired,
            @"C:\private\managed-root",
            ManagedAppVersion.Parse("1.0.7")));

        Assert.Null(planField.GetValue(window));
        Assert.False(Assert.IsType<Button>(window.FindControl<Button>("PrimaryButton")).IsEnabled);
        Assert.False(Assert.IsType<Button>(window.FindControl<Button>("EditLocationButton")).IsEnabled);
        Assert.Equal("Setup could not finish.\nFolder: managed-root\nClose NVT FW Combiner and Setup, then reopen the Launcher.",
            window.FindControl<TextBlock>("OutcomeText")!.Text);
    }

    /// <summary>A pre-promotion state-read failure remains retryable and editable.</summary>
    [AvaloniaFact]
    public async Task SetupPrePromotionStateUnavailableRemainsRetryable()
    {
        using var window = new LauncherWindow();
        window.Show();
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Loaded);

        window.PresentInstallationResult(new ManagedFirstInstallationResult(
            ManagedFirstInstallationOutcome.StateUnavailable,
            @"C:\private\managed-root",
            ManagedAppVersion.Parse("1.0.7")));

        Assert.Equal("Installation status unavailable.\nFolder: managed-root\nClose Setup and reopen the Launcher.",
            window.FindControl<TextBlock>("OutcomeText")!.Text);
        Assert.True(Assert.IsType<Button>(window.FindControl<Button>("PrimaryButton")).IsEnabled);
        Assert.True(Assert.IsType<Button>(window.FindControl<Button>("EditLocationButton")).IsEnabled);
    }
}
