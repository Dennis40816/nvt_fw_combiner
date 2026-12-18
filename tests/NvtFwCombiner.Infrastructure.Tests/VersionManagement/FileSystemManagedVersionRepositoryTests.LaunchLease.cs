using System.Security.Cryptography;
using System.Text.Json.Nodes;
using NvtFwCombiner.Application.VersionManagement;
using NvtFwCombiner.Infrastructure.VersionManagement;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Infrastructure.Tests.VersionManagement;

/// <summary>Runs repository-owned stable executable leases across the real process boundary.</summary>
public sealed partial class FileSystemManagedVersionRepositoryTests
{
    /// <summary>A child added at the final start gate is rejected before Process.Start.</summary>
    [Fact]
    public async Task RepositoryLeaseRejectsLateChildAtFinalProcessStartGate()
    {
        using var workspace = TempWorkspace.Create();
        string sourceRoot = workspace.PathFor("source");
        string managedRoot = CreateManagedRoot(workspace, "managed");
        var repository = new FileSystemManagedVersionRepository();
        ManagedVersionInstallResult installed = await repository.InstallAsync(
            managedRoot,
            sourceRoot,
            CreatePackage(sourceRoot, "0.10.6", useReadyProbe: true),
            TestContext.Current.CancellationToken);
        ManagedExecutableLaunchLeaseResult acquired = await repository
            .AcquireApplicationLaunchLeaseAsync(
                managedRoot,
                installed.Admission!,
                TestContext.Current.CancellationToken);
        Assert.True(acquired.IsAcquired, acquired.Issue.ToString());
        string unexpected = Path.Combine(managedRoot, "versions", "0.10.6", "late.dll");
        var process = new AnonymousPipeManagedApplicationProcess(
            workspace.PathFor("state/version-manager.v1.json"));

        using var validatingLease = new ValidationCallbackExecutableLease(
            acquired.Lease!, () => File.WriteAllText(unexpected, "foreign"));
        ManagedProcessStartResult started = await process.StartUntilReadyAsync(
            managedRoot,
            installed.Admission!.Version,
            validatingLease,
            TimeSpan.FromSeconds(1),
            TestContext.Current.CancellationToken);

        Assert.Equal(ManagedProcessStartOutcome.StartFailed, started.Outcome);
        Assert.True(File.Exists(unexpected));
        acquired.Lease!.Dispose();
    }

    /// <summary>Cancellation after full package proof releases custody and preserves healthy inventory.</summary>
    [Fact]
    public async Task CancellationAfterClosedPackageProofReleasesTreeAndPreservesInventory()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string sourceRoot = workspace.PathFor("source");
        string managedRoot = CreateManagedRoot(workspace, "managed");
        UpdateCatalogVersionSnapshot package = CreatePackage(sourceRoot, "0.10.6", useReadyProbe: true);
        FileSystemManagedVersionRepository installer = new();
        ManagedVersionInstallResult installed = await installer.InstallAsync(
            managedRoot,
            sourceRoot,
            package,
            TestContext.Current.CancellationToken);
        Assert.True(installed.IsSuccess, $"{installed.Issue}: {installed.FailureDetail}");
        using CancellationTokenSource cancellation = new();
        CoreExperienceTranslation translation = new();
        Nvt.Core.Launcher.Repository.FileSystemManagedVersionRepository repository = new(
            CoreExperienceTranslation.Product, new CoreExperienceDependencies.PackagePolicy(),
            CoreExperienceTranslation.PackageLimits, new CoreExperienceDependencies.AdmissionCodec(translation),
            new Nvt.Core.Launcher.Repository.RepositoryOperations
            {
                BeforeLeaseCreation = cancellation.Cancel,
            });

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await repository.AcquireApplicationLaunchLeaseAsync(
                managedRoot,
                translation.ToCore(installed.Admission!),
                cancellation.Token));

        string executable = Path.Combine(managedRoot, "versions", "0.10.6", "NvtFwCombiner.exe");
        File.AppendAllText(executable, string.Empty);
        ManagedVersionInventory inventory = RequireInventory(await installer.InventoryAsync(
            managedRoot,
            [installed.Admission!],
            installed.Admission!.Version,
            installed.Admission.Version,
            failedActivationVersion: null,
            TestContext.Current.CancellationToken));
        Assert.Equal(1, inventory.HealthyCount);
        Assert.Equal(0, inventory.DamagedCount);
    }

    /// <summary>Late package topology mutation fails before launch and inventory reports damage.</summary>
    [Fact]
    public async Task LateClosedPackageAdditionFailsLeaseAndIsVisibleToInventory()
    {
        using TempWorkspace workspace = TempWorkspace.Create();
        string sourceRoot = workspace.PathFor("source");
        string managedRoot = CreateManagedRoot(workspace, "managed");
        UpdateCatalogVersionSnapshot package = CreatePackage(sourceRoot, "0.10.6", useReadyProbe: true);
        FileSystemManagedVersionRepository installer = new();
        ManagedVersionInstallResult installed = await installer.InstallAsync(
            managedRoot,
            sourceRoot,
            package,
            TestContext.Current.CancellationToken);
        Assert.True(installed.IsSuccess, $"{installed.Issue}: {installed.FailureDetail}");
        string unexpected = Path.Combine(managedRoot, "versions", "0.10.6", "unexpected.dll");
        CoreExperienceTranslation translation = new();
        Nvt.Core.Launcher.Repository.FileSystemManagedVersionRepository repository = new(
            CoreExperienceTranslation.Product, new CoreExperienceDependencies.PackagePolicy(),
            CoreExperienceTranslation.PackageLimits, new CoreExperienceDependencies.AdmissionCodec(translation),
            new Nvt.Core.Launcher.Repository.RepositoryOperations
            {
                BeforeLeaseCreation = () => File.WriteAllText(unexpected, "foreign"),
            });

        Nvt.Core.Launcher.Contracts.ManagedExecutableLaunchLeaseResult acquired = await repository
            .AcquireApplicationLaunchLeaseAsync(
                managedRoot,
                translation.ToCore(installed.Admission!),
                TestContext.Current.CancellationToken);
        ManagedVersionInventory inventory = RequireInventory(await installer.InventoryAsync(
            managedRoot,
            [installed.Admission!],
            installed.Admission!.Version,
            installed.Admission.Version,
            failedActivationVersion: null,
            TestContext.Current.CancellationToken));

        Assert.Null(acquired.Lease);
        Assert.Equal(Nvt.Core.Launcher.Contracts.ManagedExecutableLaunchIssue.UnsafePath, acquired.Issue);
        Assert.Equal(1, inventory.DamagedCount);
    }

    /// <summary>A self-consistent installation is launchable only while its manifest labels the executable as the application.</summary>
    [Theory]
    [InlineData("application", ManagedExecutableLaunchIssue.None)]
    [InlineData("externalTool", ManagedExecutableLaunchIssue.Tampered)]
    [InlineData("reference", ManagedExecutableLaunchIssue.Tampered)]
    public async Task RepositoryLeaseRequiresApplicationRoleForExecutable(
        string role,
        ManagedExecutableLaunchIssue expected)
    {
        using var workspace = TempWorkspace.Create();
        string sourceRoot = workspace.PathFor("source");
        string managedRoot = CreateManagedRoot(workspace, "managed");
        var repository = new FileSystemManagedVersionRepository();
        ManagedVersionInstallResult installed = await repository.InstallAsync(
            managedRoot,
            sourceRoot,
            CreatePackage(sourceRoot, "0.10.6", useReadyProbe: true),
            TestContext.Current.CancellationToken);
        Assert.True(installed.IsSuccess, $"{installed.Issue}: {installed.FailureDetail}");
        string versionRoot = Path.Combine(managedRoot, "versions", "0.10.6");
        string manifestPath = Path.Combine(versionRoot, "RELEASE-MANIFEST.json");
        JsonNode manifest = JsonNode.Parse(File.ReadAllBytes(manifestPath))!;
        manifest["files"]!.AsArray()
            .Single(file => file!["path"]!.GetValue<string>() == "NvtFwCombiner.exe")!["role"] = role;
        File.WriteAllText(manifestPath, manifest.ToJsonString());
        string manifestSha256 = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(manifestPath)));
        foreach (string name in (string[])["SHA256SUMS.txt", FileSystemManagedVersionRepository.AdmissionFileName])
        {
            string path = Path.Combine(versionRoot, name);
            File.WriteAllText(path, File.ReadAllText(path).Replace(
                installed.Admission!.ReleaseManifestSha256, manifestSha256, StringComparison.Ordinal));
        }

        ManagedExecutableLaunchLeaseResult acquired = await repository.AcquireApplicationLaunchLeaseAsync(
            managedRoot,
            installed.Admission! with { ReleaseManifestSha256 = manifestSha256 },
            TestContext.Current.CancellationToken);
        using IManagedExecutableLaunchLease? lease = acquired.Lease;

        Assert.Equal(expected, acquired.Issue);
        Assert.Equal(expected == ManagedExecutableLaunchIssue.None, lease is not null);
    }

    /// <summary>The repository's real verified lease remains write/delete-denying across the adapter's Process.Start.</summary>
    [Fact]
    public async Task RepositoryLeaseRemainsStableThroughManagedProcessStart()
    {
        using var workspace = TempWorkspace.Create();
        string sourceRoot = workspace.PathFor("source");
        string managedRoot = CreateManagedRoot(workspace, "managed");
        UpdateCatalogVersionSnapshot package = CreatePackage(sourceRoot, "0.10.6", useReadyProbe: true);
        var repository = new FileSystemManagedVersionRepository();
        ManagedVersionInstallResult installed = await repository.InstallAsync(
            managedRoot,
            sourceRoot,
            package,
            TestContext.Current.CancellationToken);
        Assert.True(installed.IsSuccess, $"{installed.Issue}: {installed.FailureDetail}");
        ManagedExecutableLaunchLeaseResult acquired = await repository.AcquireApplicationLaunchLeaseAsync(
            managedRoot,
            installed.Admission!,
            TestContext.Current.CancellationToken);
        Assert.True(acquired.IsAcquired, acquired.Issue.ToString());
        string? previousBehavior = Environment.GetEnvironmentVariable("NVT_READY_PROBE_BEHAVIOR");
        string executable = acquired.Lease!.ExecutablePath;
        string displaced = executable + ".displaced";
        try
        {
            Environment.SetEnvironmentVariable("NVT_READY_PROBE_BEHAVIOR", "ready");
            ManagedProcessStartResult started = await new AnonymousPipeManagedApplicationProcess(
                    workspace.PathFor("state/version-manager.v1.json"))
                .StartUntilReadyAsync(
                    managedRoot,
                    installed.Admission!.Version,
                    acquired.Lease,
                    TimeSpan.FromSeconds(5),
                    TestContext.Current.CancellationToken);

            Assert.Equal(ManagedProcessStartOutcome.Ready, started.Outcome);
            _ = Assert.Throws<IOException>(() => File.Move(executable, displaced));
        }
        finally
        {
            Environment.SetEnvironmentVariable("NVT_READY_PROBE_BEHAVIOR", previousBehavior);
            acquired.Lease.Dispose();
        }
        long releaseDeadline = Environment.TickCount64 + 5_000;
        while (true)
        {
            TestContext.Current.CancellationToken.ThrowIfCancellationRequested();
            try
            {
                File.Move(executable, displaced);
                break;
            }
            catch (IOException exception)
            {
                long remaining = releaseDeadline - Environment.TickCount64;
                if (remaining <= 0)
                {
                    throw new TimeoutException(
                        "Executable could not be moved within 5 seconds after launch lease disposal.",
                        exception);
                }
                await Task.Delay(
                    TimeSpan.FromMilliseconds(Math.Min(25, remaining)),
                    TestContext.Current.CancellationToken);
            }
        }
        File.Move(displaced, executable);
    }
}
