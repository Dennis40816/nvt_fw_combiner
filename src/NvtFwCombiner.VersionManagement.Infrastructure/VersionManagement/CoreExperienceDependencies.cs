// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using System.Text.Json.Serialization;
using R = Nvt.Core.Launcher.Repository;
using A = NvtFwCombiner.Application.VersionManagement;
using C = Nvt.Core.Launcher.Contracts;
using M = Nvt.Core.Launcher.Activation;
using I = Nvt.Core.Launcher.Integration;
using P = Nvt.Core.Launcher.Persistence;
using Q = Nvt.Core.Launcher.Coordination;
using static NvtFwCombiner.Infrastructure.VersionManagement.CoreExperienceTranslation;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Retains NFC trust and persistence ports while supplying Core-typed dependencies.</summary>
internal static class CoreExperienceDependencies
{
    internal sealed class PackagePolicy : C.IProductPackagePolicy
    {
        public bool IsSafeRelativePayloadPath(string path)
        {
            return ManagedPathSafety.IsSafeRelativePayloadPath(path);
        }

        public bool TryReadManifest(ReadOnlyMemory<byte> exactBytes, C.ManagedAppVersion expectedVersion,
            IReadOnlyCollection<string>? archivePaths, out C.PackageManifest? manifest)
        {
            A.ManagedAppVersion version = ToNfc(expectedVersion);
            bool accepted = ManagedPackageVerifier.TryReadCanonicalManifest(
                exactBytes.ToArray(), version, archivePaths, out ReleaseManifestDocument? parsed);
            manifest = accepted ? ToCore(parsed!, version) : null;
            return accepted;
        }
    }

    internal sealed class AdmissionCodec(CoreExperienceTranslation translation) : R.IManagedVersionAdmissionCodec
    {
        // Reuse NFC's wire document and generated metadata; generic identity checks remain in Core.
        private static readonly VersionManagementJsonContext JsonContext = new(new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            PropertyNameCaseInsensitive = false,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            WriteIndented = true,
        });

        public ReadOnlyMemory<byte> Encode(C.ManagedVersionAdmission admission)
        {
            ArgumentNullException.ThrowIfNull(admission);
            return JsonSerializer.SerializeToUtf8Bytes(new ManagedVersionAdmissionFileDocument(
                admission.Version.ToString(), admission.AdmissionIdentity, admission.ReleaseManifestSha256),
                JsonContext.ManagedVersionAdmissionFileDocument);
        }

        public bool TryDecode(ReadOnlyMemory<byte> exactBytes, out C.ManagedVersionAdmission? admission)
        {
            ManagedVersionAdmissionFileDocument? document = JsonSerializer.Deserialize(
                exactBytes.Span, JsonContext.ManagedVersionAdmissionFileDocument);
            admission = document is not null && A.ManagedAppVersion.TryParse(document.Version, out A.ManagedAppVersion version)
                ? translation.ToCore(new A.ManagedVersionAdmission(version, document.AdmissionIdentity, document.ReleaseManifestSha256))
                : null;
            return admission is not null;
        }
    }

    internal sealed class InstalledLauncherLease(C.IManagedExecutableLaunchLease source) : A.IManagedExecutableLaunchLease
    {
        public string ExecutablePath => source.ExecutablePath;
        public string WorkingDirectory => source.WorkingDirectory;

        public bool TryValidateForStart()
        {
            return source.TryValidateForStart();
        }

        public void Dispose()
        {
            source.Dispose();
        }
    }

    // Core borrows this projection through startup; the NFC caller retains the source lease's lifetime.
    internal sealed class ExecutableLease(A.IManagedExecutableLaunchLease source) : C.IManagedExecutableLaunchLease
    {
        public string ExecutablePath => source.ExecutablePath;
        public string WorkingDirectory => source.WorkingDirectory;

        public bool TryValidateForStart()
        {
            return source.TryValidateForStart();
        }

        public void Dispose()
        {
            source.Dispose();
        }
    }

    internal sealed class StateStore(
        A.IVersionManagerStateStore source, CoreExperienceTranslation translation,
        Func<TimeSpan, CancellationToken, ValueTask<P.VersionManagerWriteLeaseResult>> acquireWriter)
        : P.IVersionManagerStateStore
    {
        public ValueTask<P.VersionManagerWriteLeaseResult> TryAcquireWriteLeaseAsync(
            TimeSpan waitTimeout, CancellationToken cancellationToken)
        {
            return acquireWriter(waitTimeout, cancellationToken);
        }

        public async ValueTask<M.VersionManagerStateLoadResult> LoadAsync(CancellationToken cancellationToken)
        {
            A.VersionManagerStateLoadResult result = await source.LoadAsync(cancellationToken).ConfigureAwait(false);
            return new(result.State is { } state ? translation.ToCore(state) : null,
                (M.VersionManagerStateLoadIssue)result.Issue);
        }

        public ValueTask SaveAsync(M.VersionManagerState state, CancellationToken cancellationToken)
        {
            return source.SaveAsync(translation.ToNfc(state), cancellationToken);
        }

        public async ValueTask<M.VersionManagerStateSaveResult> TrySaveAsync(
            M.VersionManagerState state, CancellationToken cancellationToken)
        {
            A.VersionManagerStateSaveResult result = await source.TrySaveAsync(
                translation.ToNfc(state), cancellationToken).ConfigureAwait(false);
            return new((M.VersionManagerStateSaveIssue)result.Issue);
        }
    }

    internal sealed class Catalog(A.IUpdateCatalogSource source, CoreExperienceTranslation translation)
        : I.IUpdateCatalogSource
    {
        public async ValueTask<I.UpdateCatalogLoadResult> LoadAsync(string sourceRoot, CancellationToken cancellationToken)
        {
            return translation.ToCore(await source.LoadAsync(sourceRoot, cancellationToken).ConfigureAwait(false));
        }

        public async ValueTask<I.UpdateCatalogLoadResult> LoadCatalogAsync(string catalogPath, CancellationToken cancellationToken)
        {
            return translation.ToCore(await source.LoadCatalogAsync(catalogPath, cancellationToken).ConfigureAwait(false));
        }
    }

    internal sealed class Repository(A.IManagedVersionRepository source, CoreExperienceTranslation translation)
        : M.IManagedVersionRepository
    {
        public async ValueTask<C.ManagedPackageVerificationResult> VerifyPackageAsync(
            string sourceRoot, C.UpdateCatalogVersionSnapshot package, CancellationToken cancellationToken)
        {
            return translation.ToCore(await source.VerifyPackageAsync(
                sourceRoot, translation.ToNfc(package), cancellationToken).ConfigureAwait(false));
        }

        public async ValueTask<C.ManagedVersionInstallResult> InstallAsync(
            string managedRoot, string sourceRoot, C.UpdateCatalogVersionSnapshot package, CancellationToken cancellationToken)
        {
            return translation.ToCore(await source.InstallAsync(
                managedRoot, sourceRoot, translation.ToNfc(package), cancellationToken).ConfigureAwait(false));
        }

        public async ValueTask<M.ManagedVersionInventoryReadResult> InventoryAsync(
            string managedRoot, IReadOnlyList<C.ManagedVersionAdmission> admissions,
            C.ManagedAppVersion? activeVersion, C.ManagedAppVersion? lastKnownGoodVersion,
            C.ManagedAppVersion? failedActivationVersion, CancellationToken cancellationToken)
        {
            return translation.ToCore(await source.InventoryAsync(managedRoot,
                [.. admissions.Select(translation.ToNfc)], ToNfc(activeVersion), ToNfc(lastKnownGoodVersion),
                ToNfc(failedActivationVersion), cancellationToken).ConfigureAwait(false));
        }

        public async ValueTask<M.ManagedVersionDeleteIssue> DeleteAsync(
            string managedRoot, C.ManagedVersionAdmission admission, C.ManagedAppVersion? activeVersion,
            CancellationToken cancellationToken)
        {
            return (M.ManagedVersionDeleteIssue)await source.DeleteAsync(
                managedRoot, translation.ToNfc(admission), ToNfc(activeVersion), cancellationToken).ConfigureAwait(false);
        }
    }

    internal sealed class Fence(A.ILauncherMutationFence source, CoreExperienceTranslation translation)
        : M.ILauncherMutationFence
    {
        public async ValueTask<M.LauncherMutationProtection> LoadAsync(CancellationToken cancellationToken)
        {
            return translation.ToCore(await source.LoadAsync(cancellationToken).ConfigureAwait(false));
        }

        public async ValueTask<M.LauncherMutationFenceIssue> RetireLastKnownGoodOwnerAsync(
            C.ManagedVersionAdmission expectedOwner, CancellationToken cancellationToken)
        {
            return (M.LauncherMutationFenceIssue)await source.RetireLastKnownGoodOwnerAsync(
                translation.ToNfc(expectedOwner), cancellationToken).ConfigureAwait(false);
        }
    }

    internal sealed class Registry(A.IUpdateSourceRegistry source, CoreExperienceTranslation translation)
        : I.IUpdateSourceRegistry
    {
        public async ValueTask<I.UpdateSourceRegistryLoadResult> LoadAsync(CancellationToken cancellationToken)
        {
            return translation.ToCore(await source.LoadAsync(cancellationToken).ConfigureAwait(false));
        }
    }

    internal sealed class Retention(CoreExperienceTranslation translation) : Q.IManagedRetentionPolicy
    {
        public bool ShouldOfferRetentionReview(M.ManagedVersionInventory inventory, bool updateSucceeded)
        {
            return A.VersionManagementPolicy.ShouldOfferRetentionReview(translation.ToNfc(inventory), updateSucceeded);
        }

        public bool ShouldClearRetentionReview(M.ManagedVersionInventory inventory)
        {
            return inventory.HealthyCount <= A.VersionManagementPolicy.DefaultHealthyVersionReminderThreshold;
        }
    }
}
