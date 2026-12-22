// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Text.Json;
using Nvt.Core.Launcher.Recovery;
using NvtFwCombiner.Application.Tests.VersionManagement;
using NvtFwCombiner.TestSupport;
using ManagedLauncherEntryOutcome = Nvt.Core.Launcher.Setup.ManagedLauncherEntryOutcome;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>A newer distribution Launcher over an installation made by an older release (Q367).</summary>
public sealed partial class ManagedDistributionLauncherHostServicesTests
{
    /// <summary>
    /// Pins the current limit: the installed Bootstrap is healthy but is not the embedded one, so entry stops on
    /// recovery and recovery offers no plan. Change this test together with the accepted migration decision.
    /// </summary>
    [Fact]
    public async Task InstalledBootstrapFromAnotherReleaseStopsOnRecoveryWithoutAPlan()
    {
        using var workspace = TempWorkspace.Create();
        // A real executable image: only the release identity differs, and the rejected file is never started.
        byte[] installed = await File.ReadAllBytesAsync(
            Path.ChangeExtension(typeof(ManagedDistributionLauncherHostServicesTests).Assembly.Location, ".exe"),
            TestContext.Current.CancellationToken);
        byte[] embedded = [.. installed, 0];
        Dictionary<string, byte[]> resources = new(StringComparer.Ordinal)
        {
            [ManagedDistributionLauncherHostServices.PayloadAdmissionResourceName] =
                PayloadDescriptor(embedded, "1.3.0"),
            [ManagedDistributionLauncherHostServices.BootstrapResourceName] = embedded,
        };
        string root = workspace.PathFor("installed/NvtFwCombiner");
        string installedBootstrap = Path.Combine(root, "NvtFwCombiner.Bootstrap.exe");
        _ = Directory.CreateDirectory(root);
        await File.WriteAllBytesAsync(installedBootstrap, installed, TestContext.Current.CancellationToken);
        string statePath = workspace.PathFor("state/version-manager.v1.json");
        _ = Directory.CreateDirectory(Path.GetDirectoryName(statePath)!);
        byte[] state = JsonSerializer.SerializeToUtf8Bytes(new
        {
            schemaVersion = 1,
            updateSource = (string?)null,
            activeVersion = "1.2.1",
            lastKnownGoodVersion = "1.2.1",
            admissions = new[]
            {
                new { version = "1.2.1", admissionIdentity = "identity-1.2.1", releaseManifestSha256 = new string('b', 64) },
            },
            pendingActivation = (object?)null,
            failedActivationVersion = (string?)null,
            retentionReviewDue = false,
            managedRootIdentity = root,
        });
        await File.WriteAllBytesAsync(statePath, state, TestContext.Current.CancellationToken);
        var clock = new ManualTimeProvider();
        var resourceObserved = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManagedDistributionLauncherHostServices host =
            ManagedDistributionLauncherHostServices.Create(
                workspace.PathFor("delivery/NvtFwCombiner.DistributionLauncher.exe"),
                "1.3.0",
                name =>
                {
                    _ = resourceObserved.TrySetResult();
                    return OpenResource(resources, name);
                },
                _ => null,
                statePath,
                clock);

        Task<ManagedDistributionLauncherHostResult> run = host.RunAsync(
            TestContext.Current.CancellationToken).AsTask();
        await resourceObserved.Task.WaitAsync(ResourceObservationBound, TestContext.Current.CancellationToken);
        clock.Advance(TimeSpan.FromMilliseconds(1));
        ManagedDistributionLauncherHostResult result = await run;

        Assert.Equal(ManagedLauncherEntryOutcome.RecoveryRequired, result.Entry?.Outcome);
        Assert.Equal(root, result.Entry?.ManagedRoot);
        Assert.Null(result.Setup);
        ManagedDistributionLauncherRecoverySession recovery = Assert.IsType<
            ManagedDistributionLauncherRecoverySession>(result.Recovery);
        ManagedSetupRecoveryDiagnosis diagnosis = await recovery.DiagnoseAsync(
            TestContext.Current.CancellationToken);
        Assert.Equal(ManagedSetupRecoveryOutcome.NoRecoveryNeeded, diagnosis.Outcome);
        Assert.Null(diagnosis.Plan);
        Assert.Equal(state, await File.ReadAllBytesAsync(statePath, TestContext.Current.CancellationToken));
        Assert.Equal(installed, await File.ReadAllBytesAsync(installedBootstrap, TestContext.Current.CancellationToken));
    }
}
