using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Nvt.Core.Launcher.Persistence;
using Nvt.Core.Launcher.Setup;
using NvtFwCombiner.Application.VersionManagement;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.DistributionLauncher;
using NvtFwCombiner.Infrastructure.VersionManagement;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class DistributionLauncherLayoutTests
{
    private const string ClosingStatus = "Finishing the current step, then closing…";

    /// <summary>Closing interrupts the initial writer wait but keeps Setup and its host alive through cleanup.</summary>
    [AvaloniaTheory]
    [InlineData("Cancel")]
    [InlineData("TitleBar")]
    [InlineData("Window")]
    public async Task ClosingSetupWaitsForInstallationToSettle(string source)
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        _ = await PrepareMediaAsync(workspace);
        using ManagedDistributionLauncherHostServices host = CreateHost(workspace);
        CancellationToken token = TestContext.Current.CancellationToken;
        ManagedDistributionLauncherHostResult entry = await host.RunAsync(token);
        Assert.NotNull(entry.Setup);
        var setup = new HeldInstallation(entry.Setup);
        List<int> completions = [];
        TaskCompletionSource closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        IClassicDesktopStyleApplicationLifetime desktop =
            DispatchProxy.Create<IClassicDesktopStyleApplicationLifetime, RunReportsListTests.ReportStorageProxy>();
        using LauncherWindow window = new(entry with { Setup = setup }, host.ManagedRoot, code =>
        {
            completions.Add(code);
            App.Complete(desktop, (DistributionLauncherExitCode)code);
        });
        ((RunReportsListTests.ReportStorageProxy)desktop).Call = (method, _) =>
        {
            Assert.Equal(nameof(IClassicDesktopStyleApplicationLifetime.Shutdown), method);
            window.Close();
            return null;
        };
        window.Closed += (_, _) =>
        {
            host.Dispose();
            closed.SetResult();
        };
        Button install = await WaitForActionAsync(window, window.Show);
        TextBlock status = window.FindControl<TextBlock>("SourceStatusText")!;
        var store = new JsonVersionManagerStateStore(host.StatePath);
        try
        {
            using (VersionManagerWriteLeaseResult writer = await store.TryAcquireWriteLeaseAsync(TimeSpan.Zero, token))
            {
                Assert.True(writer.IsAcquired);
                install.RaiseEvent(new(Button.ClickEvent));
                Assert.True(setup.InstallToken.CanBeCanceled);
                Assert.False(setup.Stopping.Task.IsCompleted);

                RequestClose(window, source);

                Assert.Equal("●  " + ClosingStatus, status.Text);
                Assert.True(setup.InstallToken.IsCancellationRequested);
                await setup.Stopping.Task.WaitAsync(NotificationWatchdog, token);
                Assert.True(writer.HoldsStatePath(host.StatePath));
            }

            Assert.NotNull(setup.Progress);
            setup.Progress.Report(new(ManagedFirstInstallationProgressStage.ReadingPackage, 42, 100));
            await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
            Assert.Equal("●  " + ClosingStatus, status.Text);
            Assert.False(window.FindControl<TextBlock>("OperationProgressText")!.IsVisible);
            Assert.NotNull((await host.RunAsync(token)).Setup);
            Assert.Empty(completions);
            Assert.False(closed.Task.IsCompleted);
            Assert.True(window.IsVisible);
            ProgressBar progress = window.FindControl<ProgressBar>("OperationProgressBar")!;
            Assert.True(progress.IsEffectivelyVisible);
            Assert.True(progress.IsIndeterminate);
            Assert.False(window.FindControl<Button>("CancelButton")!.IsEffectivelyEnabled);
        }
        finally
        {
            setup.Release.SetResult();
        }

        await closed.Task.WaitAsync(NotificationWatchdog, token);
        Assert.Equal((int)DistributionLauncherExitCode.SetupRequired, Assert.Single(completions));
        Assert.False(window.IsVisible);
        _ = await Assert.ThrowsAsync<ObjectDisposedException>(() => host.RunAsync(token).AsTask());
    }

    /// <summary>Every close reports Recovery until removal succeeds and Setup takes over.</summary>
    [AvaloniaTheory]
    [InlineData("Cancel")]
    [InlineData("TitleBar")]
    [InlineData("Window")]
    public async Task ClosingInterruptedSetupReportsCurrentStateBeforeAndAfterRemoval(string source)
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        _ = await PrepareMediaAsync(workspace);
        await InterruptBeforeBootstrapAsync(workspace);
        using ManagedDistributionLauncherHostServices host = CreateHost(workspace);
        CancellationToken token = TestContext.Current.CancellationToken;
        ManagedDistributionLauncherHostResult entry = await host.RunAsync(token);
        Assert.Equal(ManagedLauncherEntryOutcome.RecoveryRequired, entry.Entry?.Outcome);
        List<int> beforeRemoval = [];
        using (LauncherWindow recovery = new(entry, host.ManagedRoot, beforeRemoval.Add))
        {
            _ = await WaitForActionAsync(recovery, recovery.Show);
            RequestClose(recovery, source);
        }

        TaskCompletionSource<int> duringRemoval = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using (LauncherWindow recovery = new(entry, host.ManagedRoot, duringRemoval.SetResult))
        {
            Button primary = await WaitForActionAsync(recovery, recovery.Show);
            var store = new JsonVersionManagerStateStore(host.StatePath);
            using VersionManagerWriteLeaseResult writer = await store.TryAcquireWriteLeaseAsync(TimeSpan.Zero, token);
            Assert.True(writer.IsAcquired);
            primary.RaiseEvent(new(Button.ClickEvent));

            RequestClose(recovery, source);

            Assert.Equal(ClosingStatus, recovery.FindControl<TextBlock>("RecoveryStatusText")!.Text);
            Assert.Equal((int)DistributionLauncherExitCode.RecoveryRequired,
                await duringRemoval.Task.WaitAsync(NotificationWatchdog, token));
            recovery.Close();
        }

        List<int> afterRemoval = [];
        using LauncherWindow window = new(entry, host.ManagedRoot, afterRemoval.Add);
        Button remove = await WaitForActionAsync(window, window.Show);
        Assert.Equal("Remove incomplete setup", remove.Content);
        _ = await WaitForActionAsync(window, () => remove.RaiseEvent(new(Button.ClickEvent)));
        Assert.False(Directory.Exists(host.ManagedRoot));
        Assert.True(window.FindControl<Grid>("SetupPanel")!.IsVisible);
        Assert.Empty(afterRemoval);

        RequestClose(window, source);
        Assert.Equal((int)DistributionLauncherExitCode.SetupRequired, Assert.Single(afterRemoval));
        Assert.Equal((int)DistributionLauncherExitCode.RecoveryRequired, Assert.Single(beforeRemoval));
    }

    private static void RequestClose(LauncherWindow window, string source)
    {
        if (source == "Window")
        {
            window.Close();
        }
        else
        {
            Button close = source == "Cancel"
                ? window.FindControl<Button>("CancelButton")!
                : Assert.Single(window.GetVisualDescendants().OfType<Button>(), b => b.Classes.Contains("launcher-close"));
            close.RaiseEvent(new(Button.ClickEvent));
        }
    }

    private sealed class HeldInstallation(IManagedFirstInstallationExperience inner) : IManagedFirstInstallationExperience
    {
        internal CancellationToken InstallToken { get; private set; }
        internal IProgress<ManagedFirstInstallationProgress>? Progress { get; private set; }
        internal TaskCompletionSource Stopping { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public ValueTask<ManagedFirstInstallationPlanResult> PrepareAsync(string managedRoot, CancellationToken cancellationToken)
        {
            return inner.PrepareAsync(managedRoot, cancellationToken);
        }

        public async ValueTask<ManagedFirstInstallationResult> InstallAndLaunchAsync(
            ManagedFirstInstallationPlan plan, CancellationToken cancellationToken,
            IProgress<ManagedFirstInstallationProgress>? progress = null)
        {
            InstallToken = cancellationToken;
            Progress = progress;
            try
            {
                return await inner.InstallAndLaunchAsync(plan, cancellationToken, progress);
            }
            finally
            {
                Stopping.SetResult();
                await Release.Task;
            }
        }
    }

    /// <summary>Missing and invalidated source plans can be checked again through the primary button.</summary>
    [AvaloniaTheory]
    [InlineData(ManagedFirstInstallationOutcome.SourceChanged)]
    [InlineData(ManagedFirstInstallationOutcome.SourceUnavailable)]
    public async Task SetupChecksAgainAfterMissingOrInvalidatedSourcePlan(ManagedFirstInstallationOutcome failure)
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        _ = await PrepareMediaAsync(workspace);
        using ManagedDistributionLauncherHostServices host = CreateHost(workspace);
        ManagedDistributionLauncherHostResult entry = await host.RunAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(entry.Setup);
        ManagedFirstInstallationPlanResult prepared = await entry.Setup.PrepareAsync(
            host.ManagedRoot, TestContext.Current.CancellationToken);
        var setup = new RetrySetup(Assert.IsType<ManagedFirstInstallationPlan>(prepared.Plan), failure);
        using LauncherWindow window = new(entry with { Setup = setup }, host.ManagedRoot, static _ => { });
        Button primary = window.FindControl<Button>("PrimaryButton")!;
        Border badge = window.FindControl<Border>("VerifiedBadge")!;
        TextBlock version = window.FindControl<TextBlock>("VersionText")!;
        TextBlock status = window.FindControl<TextBlock>("SourceStatusText")!;
        FieldInfo? planField = typeof(LauncherWindow).GetField("_installationPlan", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(planField);
        Assert.False(badge.IsVisible);

        window.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, setup.PrepareCount);
        Assert.Equal("●  Update source not ready", status.Text);
        AssertStatusBrush(status, "NfcWarningTextBrush");
        Assert.Equal("Check again", primary.Content);
        Assert.True(primary.IsEnabled);
        Assert.Equal("Unavailable", version.Text);
        Assert.False(badge.IsVisible);
        Assert.Null(planField.GetValue(window));

        primary.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(2, setup.PrepareCount);
        Assert.Equal("●  Update source verified", status.Text);
        AssertStatusBrush(status, "NfcSuccessTextBrush");
        Assert.Equal("Install", primary.Content);
        Assert.True(primary.IsEnabled);
        Assert.Equal(prepared.Plan!.Candidate.Package.Version.ToString(), version.Text);
        Assert.True(badge.IsVisible);
        Assert.True(window.FindControl<Border>("SetupBenefitsPanel")!.IsVisible);

        primary.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, setup.InstallCount);
        Assert.Equal("●  Update source not ready", status.Text);
        AssertStatusBrush(status, "NfcWarningTextBrush");
        Assert.Null(planField.GetValue(window));
        Assert.Equal("Check again", primary.Content);
        Assert.True(primary.IsEnabled);
        Assert.Equal("Unavailable", version.Text);
        Assert.False(badge.IsVisible);

        primary.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(3, setup.PrepareCount);
        Assert.Equal(1, setup.InstallCount);
        Assert.Equal("Check again", primary.Content);
        Assert.True(primary.IsEnabled);
        Assert.False(badge.IsVisible);

        primary.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(4, setup.PrepareCount);
        AssertStatusBrush(status, "NfcSuccessTextBrush");
        Assert.Equal("Install", primary.Content);
        Assert.True(primary.IsEnabled);
        Assert.Equal(prepared.Plan.Candidate.Package.Version.ToString(), version.Text);
        Assert.True(badge.IsVisible);
        window.Close();
    }

    /// <summary>A refused installation stops progress and leaves the verified install plan retryable.</summary>
    [AvaloniaFact]
    public async Task BusySetupStopsProgressAndOffersRetry()
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        _ = await PrepareMediaAsync(workspace);
        using ManagedDistributionLauncherHostServices host = CreateHost(workspace);
        ManagedDistributionLauncherHostResult entry = await host.RunAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(entry.Setup);
        ManagedFirstInstallationPlanResult prepared = await entry.Setup.PrepareAsync(
            host.ManagedRoot, TestContext.Current.CancellationToken);
        var setup = new RetrySetup(Assert.IsType<ManagedFirstInstallationPlan>(prepared.Plan), ManagedFirstInstallationOutcome.Busy);
        using LauncherWindow window = new(entry with { Setup = setup }, host.ManagedRoot, static _ => { });
        Button primary = window.FindControl<Button>("PrimaryButton")!;
        window.Show();
        Dispatcher.UIThread.RunJobs();
        primary.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("Install", primary.Content);

        for (int attempt = 1; attempt <= 2; attempt++)
        {
            primary.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(attempt, setup.InstallCount);
            Assert.Equal("●  Installation stopped", window.FindControl<TextBlock>("SourceStatusText")!.Text);
            Assert.Equal("Another copy is running.\nReason: NVT FW Combiner or the Launcher is open\nClose the other copy and try again.",
                window.FindControl<TextBlock>("OutcomeText")!.Text);
            Assert.False(window.FindControl<Grid>("OperationProgressPanel")!.IsVisible);
            Assert.Equal("Install", primary.Content);
            Assert.True(primary.IsEnabled);
            Assert.True(window.FindControl<Button>("EditLocationButton")!.IsEnabled);
        }

        Assert.Equal(2, setup.PrepareCount);
        window.Close();
    }

    /// <summary>At the minimum size, Setup scrolls while idle and fits above the progress line while it installs.</summary>
    [AvaloniaFact]
    public void MinimumSizeKeepsSetupContentAboveActions()
    {
        using LauncherWindow window = new();
        UseLauncherStyles(window);
        window.Width = window.MinWidth;
        window.Height = window.MinHeight;
        window.Show();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        ScrollViewer scroll = window.FindControl<ScrollViewer>("SetupScroll")!;
        Grid setup = window.FindControl<Grid>("SetupPanel")!;
        Grid progress = window.FindControl<Grid>("OperationProgressPanel")!;
        Border benefits = window.FindControl<Border>("SetupBenefitsPanel")!;
        MethodInfo? setProgress = typeof(LauncherWindow).GetMethod(
            "SetOperationProgress", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(setProgress);

        Assert.Equal(new Size(window.MinWidth, window.MinHeight), window.ClientSize);
        AssertNoSetupProgressOverlap(scroll, window.FindControl<Button>("PrimaryButton")!, window);
        Point setupRight = setup.TranslatePoint(new Point(setup.Bounds.Width, 0), scroll)!.Value;
        ScrollBar scrollBar = Assert.Single(
            scroll.GetVisualDescendants().OfType<ScrollBar>(), static bar => bar.Orientation == Orientation.Vertical);
        Assert.True(scrollBar.IsEffectivelyVisible);
        Assert.True(setupRight.X <= scrollBar.TranslatePoint(default, scroll)!.Value.X);
        scroll.ScrollToEnd();
        window.UpdateLayout();
        double benefitsBottom = benefits.TranslatePoint(new Point(0, benefits.Bounds.Height), scroll)!.Value.Y;
        Assert.True(benefits.IsEffectivelyVisible);
        Assert.InRange(benefitsBottom, 1, scroll.Bounds.Height + 0.5);

        _ = setProgress.Invoke(window, [true]);
        window.UpdateLayout();
        Assert.False(benefits.IsEffectivelyVisible);
        Assert.InRange(setup.Bounds.Height, 1, scroll.Bounds.Height);
        AssertNoSetupProgressOverlap(scroll, progress, window);

        _ = setProgress.Invoke(window, [false]);
        window.UpdateLayout();
        Assert.True(benefits.IsEffectivelyVisible);
        window.Close();
    }

    /// <summary>Setup names the selected folder and keeps its full location on hover.</summary>
    [AvaloniaTheory]
    [InlineData(ManagedFirstInstallationOutcome.InvalidDestination, "Setup cannot use this folder.\nFolder: Selected\nChoose an empty folder on a local drive.")]
    [InlineData(ManagedFirstInstallationOutcome.PermissionDenied, "Setup cannot write to this folder.\nFolder: Selected\nChoose a folder you can write to.")]
    public void SetupShowsTheFolderThatNeedsChanging(ManagedFirstInstallationOutcome failure, string expected)
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        string root = workspace.PathFor("Selected");
        RetrySetup setup = new(null, failure);
        using LauncherWindow window = new(
            new ManagedDistributionLauncherHostResult(null, setup, null, ManagedDistributionPayloadIssue.None),
            root, static _ => { });

        window.Show();
        Dispatcher.UIThread.RunJobs();

        TextBlock outcome = window.FindControl<TextBlock>("OutcomeText")!;
        Assert.Equal(expected, outcome.Text);
        Assert.Equal(root, ToolTip.GetTip(outcome));
        window.Close();
    }

    /// <summary>An occupied setup location still allows choosing another location and checking again.</summary>
    [AvaloniaFact]
    public void SetupPreparationRequiringRecoveryAllowsLocationChangeAndRecheck()
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        var setup = new RetrySetup(null, ManagedFirstInstallationOutcome.RecoveryRequired);
        string chosenRoot = LauncherWindow.GetSelectedManagedRoot(workspace.Root);
        using LauncherWindow window = new(
            new ManagedDistributionLauncherHostResult(null, setup, null, ManagedDistributionPayloadIssue.None),
            chosenRoot, static _ => { });
        UseLauncherStyles(window);
        window.Width = window.MinWidth;
        window.Height = window.MinHeight;

        window.Show();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();

        Button primary = window.FindControl<Button>("PrimaryButton")!;
        Assert.Equal("Check again", primary.Content);
        Assert.True(primary.IsEnabled);
        Assert.True(window.FindControl<Button>("EditLocationButton")!.IsEnabled);
        Assert.Equal(chosenRoot, window.FindControl<TextBlock>("InstallLocationText")!.Text);
        TextBlock outcome = window.FindControl<TextBlock>("OutcomeText")!;
        string suffix = Path.Combine(Path.GetFileName(workspace.Root), "NvtFwCombiner");
        Assert.Equal(
            $"This location is in use.\nFolder: {suffix}\nChoose another location, or copy this Launcher next to the NvtFwCombiner folder and open it there to finish the earlier setup.",
            outcome.Text);
        Assert.Equal(new Size(window.MinWidth, window.MinHeight), window.ClientSize);
        Assert.True(outcome.IsEffectivelyVisible);
        Assert.InRange(outcome.TextLayout.Width, 1, outcome.Bounds.Width + 0.5);
        Assert.InRange(outcome.TextLayout.Height, 1, outcome.Bounds.Height + 0.5);
        AssertNoSetupProgressOverlap(window.FindControl<Grid>("SetupPanel")!, outcome, window);
        Assert.True(outcome.Bounds.Right <= window.FindControl<Button>("CancelButton")!.Bounds.Left);
        Assert.True(outcome.TranslatePoint(default, window)!.Value.Y + outcome.Bounds.Height <= window.ClientSize.Height);
        Assert.False(window.FindControl<Border>("VerifiedBadge")!.IsVisible);
        Assert.False(window.FindControl<Border>("SetupBenefitsPanel")!.IsVisible);
        TextBlock status = window.FindControl<TextBlock>("SourceStatusText")!;
        Assert.Equal("●  Location in use", status.Text);
        AssertStatusBrush(status, "NfcWarningTextBrush");
        primary.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(2, setup.PrepareCount);
        window.Close();
    }

    private static void AssertStatusBrush(TextBlock status, string key)
    {
        Assert.True(status.TryFindResource(key, status.ActualThemeVariant, out object? brush));
        Assert.Same(brush, status.Foreground);
    }

    private sealed class RetrySetup(ManagedFirstInstallationPlan? plan, ManagedFirstInstallationOutcome failure)
        : IManagedFirstInstallationExperience
    {
        public int PrepareCount { get; private set; }
        public int InstallCount { get; private set; }

        public ValueTask<ManagedFirstInstallationPlanResult> PrepareAsync(
            string managedRoot, CancellationToken cancellationToken)
        {
            PrepareCount++;
            return ValueTask.FromResult(plan is not null && PrepareCount % 2 == 0
                ? new ManagedFirstInstallationPlanResult(plan, ManagedFirstInstallationOutcome.ReadyToInstall)
                : new ManagedFirstInstallationPlanResult(null, failure));
        }

        public ValueTask<ManagedFirstInstallationResult> InstallAndLaunchAsync(
            ManagedFirstInstallationPlan installation, CancellationToken cancellationToken,
            IProgress<ManagedFirstInstallationProgress>? progress = null)
        {
            ArgumentNullException.ThrowIfNull(installation);
            InstallCount++;
            return ValueTask.FromResult(new ManagedFirstInstallationResult(
                failure, installation.ManagedRoot, installation.Candidate.Package.Version));
        }
    }
}
