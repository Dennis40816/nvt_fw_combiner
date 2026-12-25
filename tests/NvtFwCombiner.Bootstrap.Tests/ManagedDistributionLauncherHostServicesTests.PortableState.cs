using NvtFwCombiner.Application.Tests.VersionManagement;
using NvtFwCombiner.TestSupport;
using Nvt.Core.Launcher.Integration;
using NvtFwCombiner.Infrastructure.VersionManagement;
using ManagedLauncherEntryOutcome = Nvt.Core.Launcher.Setup.ManagedLauncherEntryOutcome;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Portable Desktop state remains separate from managed Launcher state.</summary>
public sealed partial class ManagedDistributionLauncherHostServicesTests
{
    /// <summary>
    /// A portable ZIP user who saves an update source has not installed anything, so the distribution
    /// Launcher must still offer Setup without reading portable state.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PortableDesktopSourceCommitKeepsSetupAvailable(bool portableFolderRemoved)
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string portableRoot = workspace.PathFor("portable");
        string statePath = workspace.PathFor("state/version-manager.v1.json");
        string source = workspace.PathFor("source");
        _ = Directory.CreateDirectory(portableRoot);
        _ = Directory.CreateDirectory(source);

        // Inject the environment defaults, without supplying either managed Desktop option.
        IVersionManagementExperience desktop =
            CompositionHostServices.CreateVersionManagementExperience(
                "1.0.3", null, null, [], portableRoot, statePath);
        using (desktop as IDisposable)
        {
            _ = await desktop.InitializeAsync(TestContext.Current.CancellationToken);
            _ = await desktop.CommitUpdateSourceAsync(source, TestContext.Current.CancellationToken);
        }
        Assert.False(File.Exists(statePath));
        _ = Assert.Single(Directory.GetFiles(
            Path.Combine(Path.GetDirectoryName(statePath)!, "portable"),
            JsonVersionManagerStateStore.StateFileName, SearchOption.AllDirectories));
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
        ManualTimeProvider clock = new();
        TaskCompletionSource resourceObserved = new(TaskCreationOptions.RunContinuationsAsynchronously);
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

    /// <summary>Only a portable folder gets its own state file, and the same folder always gets the same one.</summary>
    [Fact]
    public void DesktopStatePathIsIsolatedOnlyForAPortableFolder()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string defaultPath = workspace.PathFor("state/version-manager.v1.json");
        string portable = workspace.PathFor("first-portable");
        string Resolve(string baseDirectory, string? managedRoot = null, string? statePath = null)
        {
            return CompositionHostServices.ResolveDesktopVersionStatePath(
                managedRoot, statePath, baseDirectory, defaultPath);
        }

        string isolated = Resolve(portable);

        Assert.NotEqual(defaultPath, isolated);
        Assert.Equal(isolated, Resolve(Path.Combine(portable, ".") + Path.DirectorySeparatorChar));
        if (OperatingSystem.IsWindows())
        {
            Assert.Equal(isolated, Resolve(portable.ToUpperInvariant()));
        }
        Assert.NotEqual(isolated, Resolve(workspace.PathFor("second-portable")));
        Assert.Equal(defaultPath, Resolve(workspace.PathFor("managed/versions/1.0.3")));
        Assert.Equal(defaultPath, Resolve(portable, managedRoot: portable));
        Assert.Equal("explicit.json", Resolve(portable, statePath: "explicit.json"));
    }
}
