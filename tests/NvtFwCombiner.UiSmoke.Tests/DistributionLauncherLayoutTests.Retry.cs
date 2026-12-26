using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Nvt.Core.Launcher.Setup;
using NvtFwCombiner.Application.VersionManagement;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.DistributionLauncher;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class DistributionLauncherLayoutTests
{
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
        FieldInfo? planField = typeof(LauncherWindow).GetField("_installationPlan", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(planField);
        Assert.False(badge.IsVisible);

        window.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, setup.PrepareCount);
        Assert.Equal("Check again", primary.Content);
        Assert.True(primary.IsEnabled);
        Assert.Equal("Unavailable", version.Text);
        Assert.False(badge.IsVisible);
        Assert.Null(planField.GetValue(window));

        primary.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(2, setup.PrepareCount);
        Assert.Equal("Install", primary.Content);
        Assert.True(primary.IsEnabled);
        Assert.Equal(prepared.Plan!.Candidate.Package.Version.ToString(), version.Text);
        Assert.True(badge.IsVisible);
        Assert.True(window.FindControl<Border>("SetupBenefitsPanel")!.IsVisible);

        primary.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, setup.InstallCount);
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
        Assert.Equal(
            "This location is in use.\nFolder: NvtFwCombiner\nChoose another location, or copy this Launcher next to the NvtFwCombiner folder and open it there to finish the earlier setup.",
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
        Assert.Equal("●  Location in use", window.FindControl<TextBlock>("SourceStatusText")!.Text);
        primary.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(2, setup.PrepareCount);
        window.Close();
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
