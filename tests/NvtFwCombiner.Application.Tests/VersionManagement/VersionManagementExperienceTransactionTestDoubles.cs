using NvtFwCombiner.TestSupport;
using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Persistence;
using IManagedVersionRepository = Nvt.Core.Launcher.Activation.IManagedVersionRepository;
using InstalledVersionSnapshot = Nvt.Core.Launcher.Activation.InstalledVersionSnapshot;
using ManagedAppVersion = Nvt.Core.Launcher.Contracts.ManagedAppVersion;
using ManagedPackageVerificationResult = Nvt.Core.Launcher.Contracts.ManagedPackageVerificationResult;
using ManagedVersionAdmission = Nvt.Core.Launcher.Contracts.ManagedVersionAdmission;
using ManagedVersionAdmissionState = Nvt.Core.Launcher.Activation.ManagedVersionAdmissionState;
using ManagedVersionDamageReason = Nvt.Core.Launcher.Activation.ManagedVersionDamageReason;
using ManagedVersionDeleteIssue = Nvt.Core.Launcher.Activation.ManagedVersionDeleteIssue;
using ManagedVersionInstallIssue = Nvt.Core.Launcher.Contracts.ManagedVersionInstallIssue;
using ManagedVersionInstallResult = Nvt.Core.Launcher.Contracts.ManagedVersionInstallResult;
using ManagedVersionIntegrity = Nvt.Core.Launcher.Activation.ManagedVersionIntegrity;
using ManagedVersionInventory = Nvt.Core.Launcher.Activation.ManagedVersionInventory;
using ManagedVersionInventoryReadResult = Nvt.Core.Launcher.Activation.ManagedVersionInventoryReadResult;
using UpdateCatalogVersionSnapshot = Nvt.Core.Launcher.Contracts.UpdateCatalogVersionSnapshot;

namespace NvtFwCombiner.Application.Tests.VersionManagement;

internal static partial class VersionManagementExperienceTestSupport
{
    internal sealed class FailingStateStore(
        VersionManagerState state,
        int failOnSave) : IVersionManagerStateStore
    {
        private int _saveCount;

        internal int SaveCount => _saveCount;

        internal VersionManagerState State { get; private set; } = state;

        public ValueTask<VersionManagerWriteLeaseResult> TryAcquireWriteLeaseAsync(
            TimeSpan waitTimeout,
            CancellationToken cancellationToken)
        {
            return ValueTask.FromResult(VersionManagerWriteLeaseTestSupport.Acquired());
        }

        public ValueTask<VersionManagerStateLoadResult> LoadAsync(CancellationToken cancellationToken)
        {
            return ValueTask.FromResult(new VersionManagerStateLoadResult(State, VersionManagerStateLoadIssue.None));
        }

        public ValueTask SaveAsync(VersionManagerState stateToSave, CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref _saveCount) == failOnSave)
            {
                throw new IOException("Injected state commit failure.");
            }
            State = stateToSave;
            return ValueTask.CompletedTask;
        }
    }

    internal sealed class TransactionRepository : IManagedVersionRepository
    {
        private readonly Dictionary<ManagedAppVersion, ManagedVersionAdmission?> _installed;

        internal TransactionRepository(
            IEnumerable<ManagedVersionAdmission> installed,
            string? unadmittedVersion = null)
        {
            _installed = installed.ToDictionary(
                admission => admission.Version,
                admission => (ManagedVersionAdmission?)admission);
            if (unadmittedVersion is not null)
            {
                _installed.Add(ManagedAppVersion.Parse(unadmittedVersion), null);
            }
        }

        internal int DeleteCalls { get; private set; }

        internal ManagedVersionDeleteIssue DeleteIssue { get; set; }

        internal int InstallCalls { get; private set; }

        internal ManagedVersionInstallIssue InstallIssue { get; set; }

        internal ManagedVersionInstallResult? InstallResultOverride { get; set; }

        internal int InventoryCalls { get; private set; }

        internal int VerifyPackageCalls { get; private set; }

        internal ManagedVersionInventoryReadResult? InventoryResultOverride { get; set; }

        internal Queue<ManagedVersionInventoryReadResult> Inventories { get; } = [];

        public ValueTask<ManagedPackageVerificationResult> VerifyPackageAsync(
            string sourceRoot,
            UpdateCatalogVersionSnapshot package,
            CancellationToken cancellationToken)
        {
            VerifyPackageCalls++;
            return ValueTask.FromResult(new ManagedPackageVerificationResult(
                new(package.Version, package.Identity, package.ReleaseNotes),
                ManagedVersionInstallIssue.None));
        }

        public ValueTask<ManagedVersionInstallResult> InstallAsync(
            string managedRoot,
            string sourceRoot,
            UpdateCatalogVersionSnapshot package,
            CancellationToken cancellationToken)
        {
            InstallCalls++;
            if (InstallResultOverride is { } result)
            {
                return ValueTask.FromResult(result);
            }
            if (InstallIssue != ManagedVersionInstallIssue.None)
            {
                return ValueTask.FromResult(new ManagedVersionInstallResult(
                    Admission: null,
                    InstallIssue,
                    WasAlreadyInstalled: false));
            }
            var admission = new ManagedVersionAdmission(
                package.Version,
                package.Identity,
                package.ReleaseManifestSha256);
            _installed[package.Version] = admission;
            return ValueTask.FromResult(new ManagedVersionInstallResult(
                admission,
                ManagedVersionInstallIssue.None,
                WasAlreadyInstalled: false));
        }

        public ValueTask<ManagedVersionInventoryReadResult> InventoryAsync(
            string managedRoot,
            IReadOnlyList<ManagedVersionAdmission> admissions,
            ManagedAppVersion? activeVersion,
            ManagedAppVersion? lastKnownGoodVersion,
            ManagedAppVersion? failedActivationVersion,
            CancellationToken cancellationToken)
        {
            InventoryCalls++;
            if (Inventories.TryDequeue(out ManagedVersionInventoryReadResult? queued))
            {
                return ValueTask.FromResult(queued);
            }
            if (InventoryResultOverride is { } result)
            {
                return ValueTask.FromResult(result);
            }
            var committed = admissions.ToDictionary(admission => admission.Version);
            return ValueTask.FromResult(ManagedVersionInventoryReadResult.Success(
                ManagedVersionInventory.Create(_installed.Select(pair =>
            {
                bool isAdmitted = committed.TryGetValue(pair.Key, out ManagedVersionAdmission? admission);
                ManagedVersionAdmission? observed = pair.Value;
                if (!isAdmitted && observed is null)
                {
                    return new InstalledVersionSnapshot(
                        pair.Key,
                        $"unadmitted:{pair.Key}",
                        ManagedVersionIntegrity.Damaged,
                        ManagedVersionDamageReason.UnexpectedPath,
                        IsActive: false,
                        IsLastKnownGood: false,
                        ManagedVersionAdmissionState.Unadmitted);
                }
                ManagedVersionAdmission identity = admission ?? observed!;
                return new InstalledVersionSnapshot(
                    pair.Key,
                    identity.AdmissionIdentity,
                    ManagedVersionIntegrity.Healthy,
                    DamageReason: null,
                    activeVersion == pair.Key,
                    lastKnownGoodVersion == pair.Key,
                    isAdmitted
                        ? ManagedVersionAdmissionState.Admitted
                        : ManagedVersionAdmissionState.Unadmitted,
                    identity);
            }))));
        }

        public ValueTask<ManagedVersionDeleteIssue> DeleteAsync(
            string managedRoot,
            ManagedVersionAdmission admission,
            ManagedAppVersion? activeVersion,
            CancellationToken cancellationToken)
        {
            DeleteCalls++;
            if (DeleteIssue == ManagedVersionDeleteIssue.NotInstalled)
            {
                _ = _installed.Remove(admission.Version);
                return ValueTask.FromResult(ManagedVersionDeleteIssue.NotInstalled);
            }
            return ValueTask.FromResult(DeleteIssue != ManagedVersionDeleteIssue.None
                ? DeleteIssue
                : _installed.Remove(admission.Version)
                    ? ManagedVersionDeleteIssue.None
                    : ManagedVersionDeleteIssue.NotInstalled);
        }
    }
}
