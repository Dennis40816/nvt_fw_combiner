using NvtFwCombiner.Application.Tests.VersionManagement;
using NvtFwCombiner.TestSupport;
using ManagedLauncherEntryOutcome = Nvt.Core.Launcher.Setup.ManagedLauncherEntryOutcome;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class ManagedDistributionLauncherHostServicesTests
{
    /// <summary>
    /// A portable ZIP user who saves an update source has not installed anything, so the distribution
    /// Launcher that shares the same per-user state file must still offer Setup.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PortableDesktopSourceCommitKeepsSetupAvailable(bool portableFolderRemoved)
    {
        using var workspace = TempWorkspace.Create();
        string portableRoot = workspace.PathFor("portable");
        string statePath = workspace.PathFor("state/version-manager.v1.json");
        string source = workspace.PathFor("source");
        _ = Directory.CreateDirectory(portableRoot);
        _ = Directory.CreateDirectory(source);

        // The Desktop composition of a portable package: no --managed-root, so the root is the package folder.
        Nvt.Core.Launcher.Integration.IVersionManagementExperience desktop =
            CompositionHostServices.CreateVersionManagementExperience(
                "1.0.3", portableRoot, statePath, updateSourceRegistryPaths: []);
        using (desktop as IDisposable)
        {
            _ = await desktop.InitializeAsync(TestContext.Current.CancellationToken);
            _ = await desktop.CommitUpdateSourceAsync(source, TestContext.Current.CancellationToken);
        }
        if (portableFolderRemoved)
        {
            Directory.Delete(portableRoot, recursive: true);
        }

        byte[] bootstrap = "immutable-bootstrap"u8.ToArray();
        Dictionary<string, byte[]> resources = new(StringComparer.Ordinal)
        {
            [ManagedDistributionLauncherHostServices.PayloadAdmissionResourceName] =
                PayloadDescriptor(bootstrap),
            [ManagedDistributionLauncherHostServices.BootstrapResourceName] = bootstrap,
        };
        string launcher = workspace.PathFor("delivery/NvtFwCombiner.DistributionLauncher.exe");
        _ = Directory.CreateDirectory(Path.GetDirectoryName(launcher)!);
        var clock = new ManualTimeProvider();
        var resourceObserved = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManagedDistributionLauncherHostServices host =
            ManagedDistributionLauncherHostServices.Create(
                launcher,
                "1.0.3",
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

        Assert.Equal(ManagedLauncherEntryOutcome.SetupRequired, result.Entry?.Outcome);
    }
}
