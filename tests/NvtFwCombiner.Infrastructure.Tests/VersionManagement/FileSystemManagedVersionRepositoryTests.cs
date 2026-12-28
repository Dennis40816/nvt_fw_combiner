using JsonLauncherMutationFence = Nvt.Core.Launcher.Activation.JsonLauncherMutationFence;
using VersionSourceStatus = Nvt.Core.Launcher.Integration.VersionSourceStatus;
using VersionManagementSnapshot = Nvt.Core.Launcher.Integration.VersionManagementSnapshot;
using VersionDeleteOperationResult = Nvt.Core.Launcher.Integration.VersionDeleteOperationResult;
using VersionManagementExperience = Nvt.Core.Launcher.Integration.VersionManagementExperience;
using VersionDeleteOperationIssue = Nvt.Core.Launcher.Coordination.VersionDeleteOperationIssue;
using NvtFwCombiner.Infrastructure.VersionManagement;
using NvtFwCombiner.TestSupport;
using VersionManagerState = Nvt.Core.Launcher.Activation.VersionManagerState;
using ManagedActivationCoordinator = Nvt.Core.Launcher.Coordination.ManagedActivationCoordinator;
using ManagedLauncherOutcome = Nvt.Core.Launcher.Coordination.ManagedLauncherOutcome;
using ManagedLauncherResult = Nvt.Core.Launcher.Coordination.ManagedLauncherResult;
using ManagedVersionSeedBootstrapper = Nvt.Core.Launcher.Coordination.ManagedVersionSeedBootstrapper;
using ManagedVersionSeedOutcome = Nvt.Core.Launcher.Coordination.ManagedVersionSeedOutcome;
using InstalledVersionSnapshot = Nvt.Core.Launcher.Activation.InstalledVersionSnapshot;
using ManagedAppVersion = Nvt.Core.Launcher.Contracts.ManagedAppVersion;
using ManagedExecutableLaunchLeaseResult = Nvt.Core.Launcher.Contracts.ManagedExecutableLaunchLeaseResult;
using ManagedPackageVerificationResult = Nvt.Core.Launcher.Contracts.ManagedPackageVerificationResult;
using ManagedVersionAdmission = Nvt.Core.Launcher.Contracts.ManagedVersionAdmission;
using ManagedVersionAdmissionState = Nvt.Core.Launcher.Activation.ManagedVersionAdmissionState;
using ManagedVersionDamageReason = Nvt.Core.Launcher.Activation.ManagedVersionDamageReason;
using ManagedVersionDeleteIssue = Nvt.Core.Launcher.Activation.ManagedVersionDeleteIssue;
using ManagedVersionInstallIssue = Nvt.Core.Launcher.Contracts.ManagedVersionInstallIssue;
using ManagedVersionInstallResult = Nvt.Core.Launcher.Contracts.ManagedVersionInstallResult;
using ManagedVersionIntegrity = Nvt.Core.Launcher.Activation.ManagedVersionIntegrity;
using ManagedVersionInventory = Nvt.Core.Launcher.Activation.ManagedVersionInventory;
using UpdateCatalogLoadResult = Nvt.Core.Launcher.Integration.UpdateCatalogLoadResult;
using UpdateCatalogVersionSnapshot = Nvt.Core.Launcher.Contracts.UpdateCatalogVersionSnapshot;
using ManagedLauncherEntryCoordinator = Nvt.Core.Launcher.Setup.ManagedLauncherEntryCoordinator;

namespace NvtFwCombiner.Infrastructure.Tests.VersionManagement;

/// <summary>Tests closed-package staging, inventory, and destructive guards.</summary>
[Collection(nameof(ReadyProbeProcessSerialGroup))]
public sealed partial class FileSystemManagedVersionRepositoryTests
{
    /// <summary>A valid package promotes atomically and later tamper is reported as damaged.</summary>
    [Fact]
    public async Task InstallPromotesClosedPayloadAndInventoryDetectsTamper()
    {
        using var workspace = TempWorkspace.Create();
        string sourceRoot = workspace.PathFor("source");
        string managedRoot = CreateManagedRoot(workspace, "managed");
        UpdateCatalogVersionSnapshot package = CreatePackage(sourceRoot, "1.3.0", includeCoreLicense: true);
        var repository = new FileSystemManagedVersionRepository();

        ManagedVersionInstallResult installed = await repository.InstallAsync(
            managedRoot,
            sourceRoot,
            package,
            TestContext.Current.CancellationToken);
        Assert.True(installed.IsSuccess, $"{installed.Issue}: {installed.FailureDetail}");
        Assert.True(File.Exists(Path.Combine(managedRoot, "versions", "1.3.0", "licenses", "Nvt.Core", "LICENSE")));
        ManagedVersionAdmission admission = Assert.IsType<ManagedVersionAdmission>(installed.Admission);
        ManagedVersionInventory healthy = RequireInventory(await repository.InventoryAsync(
            managedRoot,
            [admission],
            admission.Version,
            admission.Version,
            failedActivationVersion: null,
            TestContext.Current.CancellationToken));
        await File.AppendAllTextAsync(
            Path.Combine(managedRoot, "versions", "1.3.0", "README.txt"),
            "tampered",
            TestContext.Current.CancellationToken);
        ManagedVersionInventory damaged = RequireInventory(await repository.InventoryAsync(
            managedRoot,
            [admission],
            admission.Version,
            admission.Version,
            failedActivationVersion: null,
            TestContext.Current.CancellationToken));

        Assert.False(installed.WasAlreadyInstalled);
        Assert.Equal(1, healthy.HealthyCount);
        Assert.Equal(1, damaged.DamagedCount);
        Assert.Equal(ManagedVersionDamageReason.ContentMismatch, Assert.Single(damaged.Versions).DamageReason);
        Assert.False(Directory.Exists(Path.Combine(managedRoot, ".staging")) &&
                     Directory.EnumerateFileSystemEntries(Path.Combine(managedRoot, ".staging")).Any());
    }

    /// <summary>The exact verified application cannot be swapped before Process.Start while its lease is held.</summary>
    [Fact]
    public async Task AcquiredApplicationLeaseDeniesExecutableSwapUntilReleased()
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
        string executable = Path.Combine(managedRoot, "versions", "0.10.6", "NvtFwCombiner.exe");
        string displaced = executable + ".displaced";
        _ = Assert.Throws<IOException>(() => File.Move(executable, displaced));

        acquired.Lease!.Dispose();
        File.Move(executable, displaced);
        File.Move(displaced, executable);
        Assert.True(File.Exists(executable));
    }

    /// <summary>A healthy self-admission alone is observed evidence, not committed authority.</summary>
    [Fact]
    public async Task HealthySelfAdmissionWithoutCommittedStateIsOnlyObservedUnadmittedFact()
    {
        using var workspace = TempWorkspace.Create();
        string sourceRoot = workspace.PathFor("source");
        string managedRoot = CreateManagedRoot(workspace, "managed");
        UpdateCatalogVersionSnapshot package = CreatePackage(sourceRoot, "0.10.6");
        var repository = new FileSystemManagedVersionRepository();
        ManagedVersionInstallResult installed = await repository.InstallAsync(
            managedRoot,
            sourceRoot,
            package,
            TestContext.Current.CancellationToken);

        ManagedVersionInventory observed = RequireInventory(await repository.InventoryAsync(
            managedRoot,
            admissions: [],
            activeVersion: null,
            lastKnownGoodVersion: null,
            failedActivationVersion: null,
            TestContext.Current.CancellationToken));

        InstalledVersionSnapshot row = Assert.Single(observed.Versions);
        Assert.True(installed.IsSuccess);
        Assert.Equal(ManagedVersionAdmissionState.Unadmitted, row.AdmissionState);
        Assert.Equal(installed.Admission, row.ObservedAdmission);
        Assert.Equal(ManagedVersionIntegrity.Healthy, row.Integrity);
    }

    /// <summary>Package verification is content-bound and survives moving the complete source folder.</summary>
    [Fact]
    public async Task PackageVerificationSurvivesUpdateSourceFolderRelocation()
    {
        using var workspace = TempWorkspace.Create();
        string originalSource = workspace.PathFor("source-original");
        string relocatedSource = workspace.PathFor("source-relocated");
        UpdateCatalogVersionSnapshot package = CreatePackage(originalSource, "0.10.6");
        Directory.Move(originalSource, relocatedSource);

        ManagedPackageVerificationResult verified = await new FileSystemManagedVersionRepository()
            .VerifyPackageAsync(
                relocatedSource,
                package,
                TestContext.Current.CancellationToken);

        Assert.True(verified.IsVerified, verified.Issue.ToString());
        Assert.Equal(package.Identity, verified.Candidate!.AdmissionIdentity);
        Assert.DoesNotContain(originalSource, verified.Candidate.AdmissionIdentity, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(relocatedSource, verified.Candidate.AdmissionIdentity, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Archive traversal fails without a partial installed directory.</summary>
    [Fact]
    public async Task ZipTraversalFailsAndCleansStaging()
    {
        using var workspace = TempWorkspace.Create();
        string sourceRoot = workspace.PathFor("source");
        string managedRoot = CreateManagedRoot(workspace, "managed");
        UpdateCatalogVersionSnapshot package = CreatePackage(sourceRoot, "0.10.6", "../escape.txt");

        ManagedVersionInstallResult result = await new FileSystemManagedVersionRepository().InstallAsync(
            managedRoot,
            sourceRoot,
            package,
            TestContext.Current.CancellationToken);

        Assert.Equal(ManagedVersionInstallIssue.UnsafeArchive, result.Issue);
        Assert.False(Directory.Exists(Path.Combine(managedRoot, "versions", "0.10.6")));
        Assert.False(File.Exists(workspace.PathFor("escape.txt")));
    }

    /// <summary>A Windows device-name archive path is rejected during verification, before it can appear Verified.</summary>
    [Fact]
    public async Task WindowsDeviceNameArchivePathNeverVerifies()
    {
        using var workspace = TempWorkspace.Create();
        string sourceRoot = workspace.PathFor("source");
        string packageRoot = "NvtFwCombiner-v0.10.6-win-x64";
        UpdateCatalogVersionSnapshot package = CreatePackage(
            sourceRoot,
            "0.10.6",
            $"{packageRoot}/CON/payload.txt");

        ManagedPackageVerificationResult result = await new FileSystemManagedVersionRepository().VerifyPackageAsync(
            sourceRoot,
            package,
            TestContext.Current.CancellationToken);

        Assert.False(result.IsVerified);
        Assert.Equal(ManagedVersionInstallIssue.UnsafeArchive, result.Issue);
    }

    /// <summary>Active deletion is blocked while an exact non-active admitted child may be removed.</summary>
    [Fact]
    public async Task DeleteProtectsActiveAndRemovesOnlyExactAdmittedChild()
    {
        using var workspace = TempWorkspace.Create();
        string sourceRoot = workspace.PathFor("source");
        string managedRoot = CreateManagedRoot(workspace, "managed");
        var repository = new FileSystemManagedVersionRepository();
        ManagedVersionInstallResult firstInstall = await repository.InstallAsync(
            managedRoot,
            sourceRoot,
            CreatePackage(sourceRoot, "0.10.5"),
            TestContext.Current.CancellationToken);
        Assert.True(firstInstall.IsSuccess, firstInstall.Issue.ToString());
        ManagedVersionAdmission first = Assert.IsType<ManagedVersionAdmission>(firstInstall.Admission);
        ManagedVersionInstallResult secondInstall = await repository.InstallAsync(
            managedRoot,
            sourceRoot,
            CreatePackage(sourceRoot, "0.10.6"),
            TestContext.Current.CancellationToken);
        Assert.True(secondInstall.IsSuccess, secondInstall.Issue.ToString());
        ManagedVersionAdmission second = Assert.IsType<ManagedVersionAdmission>(secondInstall.Admission);

        ManagedVersionDeleteIssue blocked = await repository.DeleteAsync(
            managedRoot,
            second,
            second.Version,
            TestContext.Current.CancellationToken);
        ManagedVersionDeleteIssue deleted = await repository.DeleteAsync(
            managedRoot,
            first,
            second.Version,
            TestContext.Current.CancellationToken);

        Assert.Equal(ManagedVersionDeleteIssue.ActiveVersion, blocked);
        Assert.Equal(ManagedVersionDeleteIssue.None, deleted);
        Assert.False(Directory.Exists(Path.Combine(managedRoot, "versions", "0.10.5")));
        Assert.True(Directory.Exists(Path.Combine(managedRoot, "versions", "0.10.6")));
    }

    /// <summary>An oversized installed manifest is rejected before allocating its untrusted length.</summary>
    [Fact]
    public async Task InventoryRejectsOversizedInstalledManifest()
    {
        using var workspace = TempWorkspace.Create();
        string sourceRoot = workspace.PathFor("source");
        string managedRoot = CreateManagedRoot(workspace, "managed");
        var repository = new FileSystemManagedVersionRepository();
        ManagedVersionInstallResult installed = await repository.InstallAsync(
            managedRoot,
            sourceRoot,
            CreatePackage(sourceRoot, "0.10.6"),
            TestContext.Current.CancellationToken);
        ManagedVersionAdmission admission = Assert.IsType<ManagedVersionAdmission>(installed.Admission);
        await File.WriteAllBytesAsync(
            Path.Combine(managedRoot, "versions", "0.10.6", "RELEASE-MANIFEST.json"),
            new byte[FileSystemManagedVersionRepository.MaximumManifestBytes + 1],
            TestContext.Current.CancellationToken);

        ManagedVersionInventory inventory = RequireInventory(await repository.InventoryAsync(
            managedRoot,
            [admission],
            activeVersion: null,
            lastKnownGoodVersion: null,
            failedActivationVersion: null,
            TestContext.Current.CancellationToken));

        InstalledVersionSnapshot damaged = Assert.Single(inventory.Versions);
        Assert.Equal(ManagedVersionIntegrity.Damaged, damaged.Integrity);
        Assert.Equal(ManagedVersionDamageReason.ManifestMismatch, damaged.DamageReason);
    }

    /// <summary>A malformed admission never escapes as an exception or permits a destructive delete.</summary>
    [Fact]
    public async Task MalformedAdmissionBlocksDeleteWithoutRemovingDirectory()
    {
        using var workspace = TempWorkspace.Create();
        string sourceRoot = workspace.PathFor("source");
        string managedRoot = CreateManagedRoot(workspace, "managed");
        var repository = new FileSystemManagedVersionRepository();
        ManagedVersionInstallResult installed = await repository.InstallAsync(
            managedRoot,
            sourceRoot,
            CreatePackage(sourceRoot, "0.10.6"),
            TestContext.Current.CancellationToken);
        ManagedVersionAdmission admission = Assert.IsType<ManagedVersionAdmission>(installed.Admission);
        string versionRoot = Path.Combine(managedRoot, "versions", "0.10.6");
        await File.WriteAllTextAsync(
            Path.Combine(versionRoot, FileSystemManagedVersionRepository.AdmissionFileName),
            "{broken-json",
            TestContext.Current.CancellationToken);

        ManagedVersionDeleteIssue issue = await repository.DeleteAsync(
            managedRoot,
            admission,
            activeVersion: null,
            TestContext.Current.CancellationToken);

        Assert.Equal(ManagedVersionDeleteIssue.UnsafeTarget, issue);
        Assert.True(Directory.Exists(versionRoot));
    }

    /// <summary>A local-folder lab proves install, relocation, damage rollback, offline switch, and deletion together.</summary>
    [Fact]
    public async Task LocalFolderUpgradeLabSurvivesRelocationAndOfflineSwitching()
    {
        TempWorkspace workspace = CreateLaunchWorkspace();
        string sourceRoot = workspace.PathFor("version-update-source-lab");
        string relocatedSource = workspace.PathFor("version-update-source-relocated");
        string managedRoot = CreateManagedRoot(workspace, "managed-root");
        string statePath = workspace.PathFor("version-manager.v1.json");
        string? configuredLab = Environment.GetEnvironmentVariable("NVT_VERSION_UPDATE_SOURCE_LAB");
        UpdateCatalogVersionSnapshot v105;
        UpdateCatalogVersionSnapshot v106;
        if (string.IsNullOrWhiteSpace(configuredLab))
        {
            v105 = CreatePackage(sourceRoot, "0.10.5", useReadyProbe: true);
            v106 = CreatePackage(sourceRoot, "0.10.6", useReadyProbe: true);
            await WriteCatalogAsync(sourceRoot, [v105, v106]);
        }
        else
        {
            CopyDirectory(Path.GetFullPath(configuredLab), sourceRoot);
            UpdateCatalogLoadResult loaded = await new FileSystemUpdateCatalogSource().LoadAsync(
                sourceRoot,
                TestContext.Current.CancellationToken);
            Assert.True(loaded.IsSuccess, loaded.Issue.ToString());
            v105 = Assert.Single(loaded.Snapshot!.Versions, version => version.Version == ManagedAppVersion.Parse("0.10.5"));
            v106 = Assert.Single(loaded.Snapshot.Versions, version => version.Version == ManagedAppVersion.Parse("0.10.6"));
        }

        var repository = new FileSystemManagedVersionRepository();
        ManagedVersionInstallResult initialInstall = await repository.InstallAsync(
            managedRoot,
            sourceRoot,
            v105,
            TestContext.Current.CancellationToken);
        ManagedVersionAdmission seedAdmission = Assert.IsType<ManagedVersionAdmission>(initialInstall.Admission);
        VersionManagerState seedState = VersionManagerState.Create(
            updateSource: null,
            activeVersion: v105.Version,
            lastKnownGoodVersion: v105.Version,
            admissions: [seedAdmission],
            pendingActivation: null,
            failedActivationVersion: null,
            retentionReviewDue: false);
        string seedPath = Path.Combine(managedRoot, "version-manager.seed.v1.json");
        await new JsonVersionManagerStateStore(seedPath, allowUnboundSeedTemplate: true).SaveAsync(
            seedState,
            TestContext.Current.CancellationToken);
        ManagedVersionSeedOutcome seedOutcome = await new ManagedVersionSeedBootstrapper(
                managedRoot,
                new JsonVersionManagerStateStore(statePath),
                new JsonVersionManagerStateStore(seedPath),
                repository)
            .EnsureInitializedAsync(
                ManagedLauncherEntryCoordinator.StartupHangGuard,
                TestContext.Current.CancellationToken);
        Assert.Equal(ManagedVersionSeedOutcome.Seeded, seedOutcome);
        ManagedLauncherResult seeded = await RunLauncherAsync();
        Assert.Equal(ManagedLauncherOutcome.Ready, seeded.Outcome);
        Assert.Equal(v105.Version, seeded.RunningVersion);

        using (VersionManagementExperience experience = CreateExperience("0.10.5"))
        {
            _ = await experience.InitializeAsync(TestContext.Current.CancellationToken);
            _ = await experience.CommitUpdateSourceAsync(sourceRoot, TestContext.Current.CancellationToken);
            Assert.True((await experience.InstallAsync(v106.Version, TestContext.Current.CancellationToken)).Install.IsSuccess);
            _ = await experience.PrepareActivationAsync(v106.Version, TestContext.Current.CancellationToken);
        }
        await File.AppendAllTextAsync(
            Path.Combine(managedRoot, "versions", "0.10.6", "README.txt"),
            "tampered",
            TestContext.Current.CancellationToken);
        ManagedLauncherResult rolledBack = await RunLauncherAsync();
        Assert.Equal(ManagedLauncherOutcome.RolledBack, rolledBack.Outcome);
        Assert.Equal(v105.Version, rolledBack.RunningVersion);
        Assert.Equal(v106.Version, rolledBack.FailedVersion);

        using (VersionManagementExperience experience = CreateExperience("0.10.5"))
        {
            VersionManagementSnapshot damaged = await experience.InitializeAsync(
                TestContext.Current.CancellationToken);
            Assert.Equal(ManagedVersionIntegrity.Damaged, damaged.Inventory.Find(v106.Version)!.Integrity);
            VersionDeleteOperationResult deleted = await experience.DeleteAsync(
                v106.Version,
                rollbackLossConfirmed: false,
                TestContext.Current.CancellationToken);
            Assert.Equal(VersionDeleteOperationIssue.None, deleted.OperationIssue);
            Assert.Equal(ManagedVersionDeleteIssue.None, deleted.RepositoryIssue);
        }

        Directory.Move(sourceRoot, relocatedSource);
        using (VersionManagementExperience experience = CreateExperience("0.10.5"))
        {
            _ = await experience.InitializeAsync(TestContext.Current.CancellationToken);
            VersionManagementSnapshot offline = await experience.CheckAsync(
                isAutomatic: false,
                TestContext.Current.CancellationToken);
            Assert.Equal(VersionSourceStatus.Offline, offline.SourceStatus);
            VersionManagementSnapshot relocated = await experience.CommitUpdateSourceAsync(
                relocatedSource,
                TestContext.Current.CancellationToken);
            Assert.Equal(VersionSourceStatus.Connected, relocated.SourceStatus);
            Assert.True((await experience.InstallAsync(v106.Version, TestContext.Current.CancellationToken)).Install.IsSuccess);
            _ = await experience.PrepareActivationAsync(v106.Version, TestContext.Current.CancellationToken);
        }
        ManagedLauncherResult upgraded = await RunLauncherAsync();
        Assert.Equal(ManagedLauncherOutcome.Ready, upgraded.Outcome);
        Assert.Equal(v106.Version, upgraded.RunningVersion);

        Directory.Move(relocatedSource, workspace.PathFor("version-update-source-offline"));
        using (VersionManagementExperience experience = CreateExperience("0.10.6"))
        {
            _ = await experience.InitializeAsync(TestContext.Current.CancellationToken);
            VersionManagementSnapshot offline = await experience.CheckAsync(
                isAutomatic: false,
                TestContext.Current.CancellationToken);
            Assert.Equal(VersionSourceStatus.Offline, offline.SourceStatus);
            _ = await experience.PrepareActivationAsync(v105.Version, TestContext.Current.CancellationToken);
        }
        ManagedLauncherResult switchedOffline = await RunLauncherAsync();
        Assert.Equal(ManagedLauncherOutcome.Ready, switchedOffline.Outcome);
        Assert.Equal(v105.Version, switchedOffline.RunningVersion);

        using (VersionManagementExperience experience = CreateExperience("0.10.5"))
        {
            _ = await experience.InitializeAsync(TestContext.Current.CancellationToken);
            VersionDeleteOperationResult deleted = await experience.DeleteAsync(
                v106.Version,
                rollbackLossConfirmed: false,
                TestContext.Current.CancellationToken);
            Assert.Equal(VersionDeleteOperationIssue.None, deleted.OperationIssue);
            Assert.Equal(ManagedVersionDeleteIssue.None, deleted.RepositoryIssue);
            Assert.Null(deleted.Snapshot.Inventory.Find(v106.Version));
        }

        VersionManagementExperience CreateExperience(string runningVersion)
        {
            return CoreExperienceDependencies.CreateExperience(
                ManagedAppVersion.Parse(runningVersion),
                managedRoot,
                new JsonVersionManagerStateStore(statePath),
                new FileSystemUpdateCatalogSource(),
                new FileSystemManagedVersionRepository(),
                new JsonLauncherMutationFence(new JsonLauncherBootstrapStateStore(statePath)));
        }

        async ValueTask<ManagedLauncherResult> RunLauncherAsync()
        {
            var coordinator = new ManagedActivationCoordinator(
                managedRoot,
                new JsonVersionManagerStateStore(statePath),
                new FileSystemManagedVersionRepository(),
                new AnonymousPipeManagedApplicationProcess(statePath),
                TimeSpan.FromSeconds(5));
            return await RunWithProbeBehaviorAsync("ready", statePath, coordinator.RunAsync);
        }
    }

    private static string CreateManagedRoot(TempWorkspace workspace, string relativePath)
    {
        string root = workspace.PathFor(relativePath);
        _ = Directory.CreateDirectory(root);
        return root;
    }

    private static void CopyDirectory(string sourceRoot, string destinationRoot)
    {
        _ = Directory.CreateDirectory(destinationRoot);
        foreach (string directory in Directory.EnumerateDirectories(sourceRoot, "*", SearchOption.AllDirectories))
        {
            _ = Directory.CreateDirectory(Path.Combine(destinationRoot, Path.GetRelativePath(sourceRoot, directory)));
        }
        foreach (string source in Directory.EnumerateFiles(sourceRoot, "*", SearchOption.AllDirectories))
        {
            string target = Path.Combine(destinationRoot, Path.GetRelativePath(sourceRoot, source));
            _ = Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(source, target);
        }
    }
}
