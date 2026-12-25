using Nvt.Core.Launcher.Setup;
using ManagedProcessLifetimeLease = Nvt.Core.Launcher.Transport.ManagedProcessLifetimeLease;
// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Security.Cryptography;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.Tests.VersionManagement;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Bootstrap.Tests;
using NvtFwCombiner.Contracts.VersionManagement;
using NvtFwCombiner.DistributionLauncher;
using NvtFwCombiner.Infrastructure.Tests.VersionManagement;
using NvtFwCombiner.Infrastructure.VersionManagement;
using NvtFwCombiner.TestSupport;
using VersionManagerStateLoadResult = Nvt.Core.Launcher.Activation.VersionManagerStateLoadResult;
using ManagedVersionSeedPolicy = Nvt.Core.Launcher.Coordination.ManagedVersionSeedPolicy;
using InstalledLauncherResult = Nvt.Core.Launcher.Contracts.InstalledLauncherResult;
using ManagedVersionAdmission = Nvt.Core.Launcher.Contracts.ManagedVersionAdmission;
using UpdateCatalogVersionSnapshot = Nvt.Core.Launcher.Contracts.UpdateCatalogVersionSnapshot;
using Recovery = Nvt.Core.Launcher.Recovery;
using ManagedLauncherEntryOutcome = Nvt.Core.Launcher.Setup.ManagedLauncherEntryOutcome;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class DistributionLauncherLayoutTests
{
    // Bound a missing UI notification. All transitions are driven by signals.
    private static readonly TimeSpan NotificationWatchdog = TimeSpan.FromMinutes(1);

    /// <summary>The next entry removes an incomplete installation and returns to Setup through the host.</summary>
    [AvaloniaFact]
    public async Task InterruptedLauncherEntryRecoversAndReachesReady()
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        UpdateCatalogVersionSnapshot package = await PrepareMediaAsync(workspace);
        await InterruptBeforeBootstrapAsync(workspace);
        using ManagedDistributionLauncherHostServices host = CreateHost(workspace);
        CancellationToken token = TestContext.Current.CancellationToken;

        ManagedDistributionLauncherHostResult entry = await host.RunAsync(token);
        Assert.Equal(ManagedLauncherEntryOutcome.RecoveryRequired, entry.Entry?.Outcome);
        Assert.NotNull(entry.Recovery);
        Recovery.ManagedSetupRecoveryDiagnosis diagnosis = await entry.Recovery.DiagnoseAsync(token);
        Assert.NotNull(diagnosis.Plan);
        Assert.Equal(Recovery.ManagedSetupRecoveryAction.RemoveIncompleteInstallation, diagnosis.Plan.Action);
        using (LauncherWindow window = new(entry, host.ManagedRoot, static _ => { }))
        {
            _ = await WaitForActionAsync(window, window.Show);
            Assert.True(window.FindControl<TextBlock>("RecoveryIntroText")!.IsVisible);
            Assert.Equal(string.Empty, window.FindControl<TextBlock>("OutcomeText")!.Text);
            window.Close();
        }
        ManagedDistributionLauncherRecoveryExecutionResult result = await entry.Recovery.ExecuteAsync(
            diagnosis.Plan, diagnosis.Plan.Action, TimeSpan.FromSeconds(5), token);

        Assert.Equal(Recovery.ManagedSetupRecoveryExecutionOutcome.Completed, result.Execution.Outcome);
        Assert.False(Directory.Exists(host.ManagedRoot));
        Assert.NotNull(result.RefreshedHost);
        Assert.Equal(ManagedLauncherEntryOutcome.SetupRequired, result.RefreshedHost.Entry?.Outcome);
        await InstallAndAssertReadyAsync(host, result.RefreshedHost, package);
    }

    /// <summary>A writer taking the lease after preparation stops progress and leaves the install plan retryable.</summary>
    [AvaloniaFact]
    public async Task BusySetupStopsProgressAndOffersRetry()
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        _ = await PrepareMediaAsync(workspace);
        using ManagedDistributionLauncherHostServices host = CreateHost(workspace);
        CancellationToken token = TestContext.Current.CancellationToken;
        ManagedDistributionLauncherHostResult entry = await host.RunAsync(token);
        using LauncherWindow window = new(entry, host.ManagedRoot, static _ => { });
        Button primary = await WaitForActionAsync(window, window.Show);
        using Nvt.Core.Launcher.Persistence.VersionManagerWriteLeaseResult writer = await new JsonVersionManagerStateStore(host.StatePath).TryAcquireWriteLeaseAsync(TimeSpan.Zero, token);
        Assert.True(writer.IsAcquired);

        _ = await WaitForActionAsync(window, () => primary.RaiseEvent(new(Button.ClickEvent)));

        Assert.Equal("●  Installation stopped", window.FindControl<TextBlock>("SourceStatusText")!.Text);
        Assert.Equal("Another copy of NVT FW Combiner or the Launcher is running. Close it and try again.",
            window.FindControl<TextBlock>("OutcomeText")!.Text);
        Assert.False(window.FindControl<Grid>("OperationProgressPanel")!.IsVisible);
        Assert.Equal("Install", primary.Content);
        Assert.True(window.FindControl<Button>("EditLocationButton")!.IsEnabled);
        window.Close();
    }

    /// <summary>A concurrent Bootstrap blocks confirmed recovery and closing preserves the interrupted transaction.</summary>
    [AvaloniaFact]
    public async Task BlockedLauncherRecoveryExitsRecoveryRequiredAndPreservesMarker()
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        _ = await PrepareMediaAsync(workspace);
        await InterruptBeforeBootstrapAsync(workspace);
        using ManagedDistributionLauncherHostServices host = CreateHost(workspace);
        string marker = FileSystemManagedInstallationRootProbe.GetTransactionMarkerPath(host.ManagedRoot);
        byte[] before = File.ReadAllBytes(marker);
        ManagedDistributionLauncherHostResult entry = await host.RunAsync(TestContext.Current.CancellationToken);
        Assert.Equal(ManagedLauncherEntryOutcome.RecoveryRequired, entry.Entry?.Outcome);
        int? exit = null;
        using LauncherWindow window = new(entry, host.ManagedRoot, code => exit = code);
        Button primary = await WaitForActionAsync(window, window.Show);
        using ManagedProcessLifetimeLease? active = ManagedProcessLifetimeLease.TryAcquire(InheritedManagedProcessLifetime.Protocol, host.StatePath, Nvt.Core.Launcher.Coordination.ManagedProcessLifetimeKind.Bootstrap);
        Assert.NotNull(active);

        _ = await WaitForActionAsync(window, () => primary.RaiseEvent(new(Button.ClickEvent)));

        Assert.Equal("Recovery stopped", window.FindControl<TextBlock>("RecoveryStatusText")!.Text);
        Assert.False(window.FindControl<Grid>("OperationProgressPanel")!.IsVisible);
        Assert.Equal("Another copy of NVT FW Combiner or the Launcher is running. Close it and try again.",
            window.FindControl<TextBlock>("OutcomeText")!.Text);
        Assert.Null(exit);
        window.FindControl<Button>("CancelButton")!.RaiseEvent(new(Button.ClickEvent));
        Assert.Equal((int)DistributionLauncherExitCode.RecoveryRequired, exit);
        Assert.False(File.Exists(host.StatePath));
        Assert.True(Directory.Exists(host.ManagedRoot));
        Assert.Equal(before, File.ReadAllBytes(marker));
    }

    private static async Task InterruptBeforeBootstrapAsync(TempWorkspace workspace)
    {
        using ManagedDistributionLauncherHostServices host = CreateHost(workspace);
        CancellationToken token = TestContext.Current.CancellationToken;
        ManagedDistributionLauncherHostResult entry = await host.RunAsync(token);
        Assert.NotNull(entry.Setup);
        ManagedFirstInstallationPlanResult prepared = await entry.Setup.PrepareAsync(host.ManagedRoot, token);
        Assert.True(prepared.IsReady, prepared.Outcome.ToString());
        using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(token);
        ManagedFirstInstallationResult result = await entry.Setup.InstallAndLaunchAsync(
            prepared.Plan!, stop.Token, new InterruptAtLaunch(stop));
        Assert.Equal(ManagedFirstInstallationLaunchIssue.Cancelled, result.LaunchFailure?.Issue);
        Assert.False(File.Exists(host.StatePath));
        Assert.True(File.Exists(FileSystemManagedInstallationRootProbe.GetTransactionMarkerPath(host.ManagedRoot)));
    }

    private sealed class InterruptAtLaunch(CancellationTokenSource stop) : IProgress<ManagedFirstInstallationProgress>
    {
        public void Report(ManagedFirstInstallationProgress value)
        {
            if (value.Stage == ManagedFirstInstallationProgressStage.StartingApplication)
            {
                stop.Cancel();
            }
        }
    }

    private static async Task InstallAndAssertReadyAsync(
        ManagedDistributionLauncherHostServices host,
        ManagedDistributionLauncherHostResult entry,
        UpdateCatalogVersionSnapshot package)
    {
        Assert.NotNull(entry.Setup);
        TaskCompletionSource<int> exit = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using LauncherWindow window = new(entry, host.ManagedRoot, exit.SetResult);
        Button install = await WaitForActionAsync(window, window.Show);
        TextBlock outcome = Assert.IsType<TextBlock>(window.FindControl<TextBlock>("OutcomeText"));
        outcome.PropertyChanged += (_, change) =>
        {
            if (change.Property == TextBlock.TextProperty && !string.IsNullOrEmpty(outcome.Text))
            {
                _ = exit.TrySetException(new InvalidOperationException(outcome.Text));
            }
        };
        const string behavior = "NVT_READY_PROBE_BEHAVIOR";
        string? previous = Environment.GetEnvironmentVariable(behavior);
        try
        {
            Environment.SetEnvironmentVariable(behavior, "setup-ready");
            install.RaiseEvent(new(Button.ClickEvent));
            Assert.Equal((int)DistributionLauncherExitCode.LaunchInstalled,
                await exit.Task.WaitAsync(NotificationWatchdog, TestContext.Current.CancellationToken));
        }
        finally
        {
            Environment.SetEnvironmentVariable(behavior, previous);
        }

        VersionManagerStateLoadResult installed = await new JsonVersionManagerStateStore(host.StatePath)
            .LoadAsync(TestContext.Current.CancellationToken);
        Assert.True(installed.IsSuccess, installed.Issue.ToString());
        ManagedVersionAdmission expected = new(package.Version, package.Identity, package.ReleaseManifestSha256);
        Assert.True(ManagedVersionSeedPolicy.IsCanonicalBoundFirstRunState(installed.State!, host.ManagedRoot, expected));
        InstalledLauncherResult launcher = await CoreExperienceDependencies.CreateInstalledLauncherRepository()
            .VerifyAsync(host.ManagedRoot, expected, TestContext.Current.CancellationToken);
        Assert.True(launcher.IsVerified, launcher.Issue.ToString());
        Assert.False(File.Exists(FileSystemManagedInstallationRootProbe.GetTransactionMarkerPath(host.ManagedRoot)));
        await ExecutableImageRelease.WaitAsync(host.ManagedRoot, cancellationToken: TestContext.Current.CancellationToken);
    }

    private static async Task<Button> WaitForActionAsync(LauncherWindow window, Action start)
    {
        Button primary = Assert.IsType<Button>(window.FindControl<Button>("PrimaryButton"));
        TextBlock outcome = Assert.IsType<TextBlock>(window.FindControl<TextBlock>("OutcomeText"));
        TaskCompletionSource enabled = new(TaskCreationOptions.RunContinuationsAsynchronously);
        primary.PropertyChanged += OnChanged;
        outcome.PropertyChanged += OnChanged;
        try
        {
            start();
            await enabled.Task.WaitAsync(NotificationWatchdog, TestContext.Current.CancellationToken);
            Assert.True(primary.IsEnabled, outcome.Text);
            return primary;
        }
        finally
        {
            primary.PropertyChanged -= OnChanged;
            outcome.PropertyChanged -= OnChanged;
        }

        void OnChanged(object? sender, Avalonia.AvaloniaPropertyChangedEventArgs change)
        {
            if ((change.Property == Button.IsEnabledProperty && primary.IsEnabled) ||
                (change.Property == TextBlock.TextProperty && !string.IsNullOrEmpty(outcome.Text)))
            {
                _ = enabled.TrySetResult();
            }
        }
    }

    private static ManagedDistributionLauncherHostServices CreateHost(TempWorkspace workspace)
    {
        byte[] bootstrap = FileSystemManagedVersionRepositoryTests.WindowlessLauncherProbeBytes(
            Path.Combine(AppContext.BaseDirectory, "ready-probe-single-file", "NvtFwCombiner.ReadyProbe.exe"));
        byte[] descriptor = ManagedDistributionLauncherHostServicesTests.PayloadDescriptor(bootstrap);
        return ManagedDistributionLauncherHostServices.Create(
            workspace.PathFor(FileSystemManagedFirstInstallationRootMaterializer.DistributionLauncherFileName),
            "1.0.3",
            name => name switch
            {
                ManagedDistributionLauncherHostServices.PayloadAdmissionResourceName => new MemoryStream(descriptor),
                ManagedDistributionLauncherHostServices.BootstrapResourceName => new MemoryStream(bootstrap),
                _ => null,
            },
            _ => workspace.PathFor(FileSystemUpdateSourceRegistry.RegistryFileName),
            workspace.PathFor("state/" + JsonVersionManagerStateStore.StateFileName),
            new ManualTimeProvider());
    }

    private static async Task<UpdateCatalogVersionSnapshot> PrepareMediaAsync(TempWorkspace workspace)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Managed setup requires Windows filesystem custody.");
        const string launcher = FileSystemManagedFirstInstallationRootMaterializer.DistributionLauncherFileName;
        File.Copy(Path.Combine(AppContext.BaseDirectory, launcher), workspace.PathFor(launcher));
        string source = workspace.PathFor("source");
        UpdateCatalogVersionSnapshot package = FileSystemManagedVersionRepositoryTests.CreatePackageForManagedSetup(
            source, "1.0.4", includeManagedLauncher: true, useStandaloneLauncherProbe: true);
        await FileSystemManagedVersionRepositoryTests.WriteCatalogAsync(source, [package]);
        string catalog = Path.Combine(source, FileSystemUpdateCatalogSource.CatalogFileName);
        string digest = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(catalog)));
        UpdateSourceRegistryDocument registry = new(
            1, "nvt-fw-combiner-production", 1, DateTimeOffset.UnixEpoch,
            new(package.Version.ToString(), 1, digest), [new("latest", catalog)]);
        _ = workspace.Write(FileSystemUpdateSourceRegistry.RegistryFileName,
            JsonSerializer.SerializeToUtf8Bytes(registry, JsonSerializerOptions.Web));
        return package;
    }
}
