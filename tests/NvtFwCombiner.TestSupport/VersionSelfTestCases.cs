using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Coordination;
using Nvt.Core.Launcher.Integration;
using Nvt.Core.Launcher.Persistence;
using NvtFwCombiner.Application.VersionManagement;
using NvtFwCombiner.Contracts.VersionManagement;
using VersionManagementExperience = Nvt.Core.Launcher.Integration.VersionManagementExperience;

namespace NvtFwCombiner.TestSupport;

/// <summary>Runs Core's real read-only self-test with controlled registry and catalog ports.</summary>
public static class VersionSelfTestCases
{
    private static readonly VersionManagementLimits Limits = new(128, 134_217_728, 65_536, 240, 16, 128);
    private static readonly ProductDescriptor Product = new("NVT FW Combiner", "win-x64",
        "nvt-fw-combiner-production", "NvtFwCombiner.exe", "launcher/NvtFwCombiner.Launcher.exe",
        "NvtFwCombiner.LauncherBootstrap.exe", ArchiveRootName, new("T1", "T2", "T3", "T4", "T5", "T6", "T7", "T8", "T9", "T10", "T11", "T12", "T13"));
    private static readonly string Digest = new('a', 64);

    /// <summary>The primary and backup both failed before authority could be checked.</summary>
    public static ValueTask<VersionEnvironmentSelfTestResult> MissingRegistry => FailureAsync(
        UpdateSourceRegistryLoadIssue.RegistryMissing,
        [new(1, UpdateSourceRegistryLoadIssue.RegistryMissing, null, false),
         new(2, UpdateSourceRegistryLoadIssue.RegistryTimedOut, null, false)]);

    /// <summary>Reading the backup succeeded but durable authority could not be read.</summary>
    public static ValueTask<VersionEnvironmentSelfTestResult> StateUnavailable => RunAsync(
        new Ports(isStateUnavailable: true));

    /// <summary>The backup is older than the last accepted publication.</summary>
    public static ValueTask<VersionEnvironmentSelfTestResult> Rollback => RunAsync(new Ports(revision: 7));

    /// <summary>No automatic source passed admission.</summary>
    public static ValueTask<VersionEnvironmentSelfTestResult> Unverified => RunAsync(new Ports());

    /// <summary>Only the available source on the selected backup passed admission.</summary>
    public static ValueTask<VersionEnvironmentSelfTestResult> Partial => RunAsync(new Ports(hasFallback: true));

    /// <summary>Produces a typed registry failure through the real self-test owner.</summary>
    public static ValueTask<VersionEnvironmentSelfTestResult> FailureAsync(
        UpdateSourceRegistryLoadIssue issue,
        IReadOnlyList<UpdateSourceRegistryReplicaObservation>? replicas = null)
    {
        return RunAsync(new Ports(failure: new(null, issue, replicas)));
    }

    /// <summary>Verifies one private source while retaining primary and stale-backup observations.</summary>
    public static ValueTask<VersionEnvironmentSelfTestResult> VerifiedAsync(string sourceRoot, string version)
    {
        return RunAsync(new Ports(verifiedRoot: sourceRoot, version: version));
    }

    private static string ArchiveRootName(ManagedAppVersion version)
    {
        return $"NvtFwCombiner-v{version}-win-x64";
    }

    private static async ValueTask<VersionEnvironmentSelfTestResult> RunAsync(Ports ports)
    {
        using VersionManagementExperience experience = new(ManagedAppVersion.Parse("0.10.5"),
            Path.GetFullPath("managed-root"), Path.GetFullPath("self-test-state.json"),
            ports, ports, ports, ports, Product, Limits, ports, ports);
        return await experience.RunEnvironmentSelfTestAsync(CancellationToken.None);
    }

    private sealed class Ports(
        bool isStateUnavailable = false, long revision = 8, bool hasFallback = false,
        UpdateSourceRegistryLoadResult? failure = null, string? verifiedRoot = null, string version = "0.10.6")
        : IUpdateSourceRegistry, IUpdateCatalogSource, IVersionManagerStateStore,
          IManagedVersionRepository, ILauncherMutationFence, IManagedRetentionPolicy
    {
        public ValueTask<UpdateSourceRegistryLoadResult> LoadAsync(CancellationToken cancellationToken)
        {
            string latest = verifiedRoot ?? Path.GetFullPath("private-latest");
            UpdateSourceRegistrySnapshot snapshot = UpdateSourceRegistrySnapshot.Create(Limits, Product,
                Product.RegistryId, revision, DateTimeOffset.UnixEpoch,
                UpdateCatalogPublicationAssertion.Create(version, 1, Digest), Digest,
                hasFallback
                    ? [UpdateSourceRegistryEntry.Create(Path.Combine(latest, "catalog.json"), UpdateSourceRegistryEntryStatus.Latest),
                       UpdateSourceRegistryEntry.Create(Path.GetFullPath("private-fallback/catalog.json"), UpdateSourceRegistryEntryStatus.Available)]
                    : [UpdateSourceRegistryEntry.Create(Path.Combine(latest, "catalog.json"), UpdateSourceRegistryEntryStatus.Latest)]);
            return ValueTask.FromResult(failure ?? new(snapshot, UpdateSourceRegistryLoadIssue.None,
                verifiedRoot is null
                    ? [new(1, UpdateSourceRegistryLoadIssue.RegistryMissing, null, false), new(2, UpdateSourceRegistryLoadIssue.None, revision, true)]
                    : [new(1, UpdateSourceRegistryLoadIssue.None, 8, true), new(2, UpdateSourceRegistryLoadIssue.None, 7, false)]));
        }

        ValueTask<VersionManagerStateLoadResult> IVersionManagerStateReader.LoadAsync(CancellationToken cancellationToken)
        {
            VersionManagerState state = VersionManagerState.Create(Path.GetFullPath("private-latest"), null, null, [], null, null, false,
                managedRootIdentity: Path.GetFullPath("managed-root"), sourceRegistryState: new(8, Digest, false));
            return ValueTask.FromResult(isStateUnavailable
                ? new VersionManagerStateLoadResult(null, VersionManagerStateLoadIssue.Unavailable)
                : new VersionManagerStateLoadResult(state, VersionManagerStateLoadIssue.None));
        }

        public ValueTask<UpdateCatalogLoadResult> LoadCatalogAsync(string catalogPath, CancellationToken cancellationToken)
        {
            UpdateCatalogSnapshot? catalog = verifiedRoot is not null ||
                (hasFallback && catalogPath.Contains("private-fallback", StringComparison.Ordinal))
                ? UpdateCatalogValidator.Validate(new UpdateCatalogDocument(1, Product.ProductId, Product.RuntimeIdentifier,
                    [new(version, "2026-08-21T00:00:00Z", $"packages/v{version}.zip", 42, Digest, Digest, "Release")])).Snapshot
                : null;
            return ValueTask.FromResult(new UpdateCatalogLoadResult(catalog,
                catalog is null ? UpdateCatalogLoadIssue.SourceUnavailable : UpdateCatalogLoadIssue.None,
                catalog is null ? null : new(1, Digest)));
        }

        public ValueTask<ManagedPackageVerificationResult> VerifyPackageAsync(
            string sourceRoot, UpdateCatalogVersionSnapshot package, CancellationToken cancellationToken)
        {
            return ValueTask.FromResult(new ManagedPackageVerificationResult(
                new(package.Version, package.Identity, package.ReleaseNotes), ManagedVersionInstallIssue.None));
        }

        public ValueTask<UpdateCatalogLoadResult> LoadAsync(string sourceRoot, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public ValueTask<VersionManagerWriteLeaseResult> TryAcquireWriteLeaseAsync(
            TimeSpan waitTimeout, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public ValueTask SaveAsync(VersionManagerState state, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public ValueTask<ManagedVersionInstallResult> InstallAsync(string managedRoot, string sourceRoot,
            UpdateCatalogVersionSnapshot package, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public ValueTask<ManagedVersionInventoryReadResult> InventoryAsync(string managedRoot,
            IReadOnlyList<ManagedVersionAdmission> admissions, ManagedAppVersion? activeVersion,
            ManagedAppVersion? lastKnownGoodVersion, ManagedAppVersion? failedActivationVersion, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public ValueTask<ManagedVersionDeleteIssue> DeleteAsync(string managedRoot, ManagedVersionAdmission admission,
            ManagedAppVersion? activeVersion, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        ValueTask<LauncherMutationProtection> ILauncherMutationFence.LoadAsync(CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public ValueTask<LauncherMutationFenceIssue> RetireLastKnownGoodOwnerAsync(
            ManagedVersionAdmission expectedOwner, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        public bool ShouldOfferRetentionReview(ManagedVersionInventory inventory, bool updateSucceeded)
        {
            throw new NotSupportedException();
        }

        public bool ShouldClearRetentionReview(ManagedVersionInventory inventory)
        {
            throw new NotSupportedException();
        }
    }
}
