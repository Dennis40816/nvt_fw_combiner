// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using System.Text.Json.Serialization;
using R = Nvt.Core.Launcher.Repository;
using Recovery = Nvt.Core.Launcher.Recovery;
using S = Nvt.Core.Launcher.Setup;
using T = Nvt.Core.Launcher.Transport;
using A = NvtFwCombiner.Application.VersionManagement;
using C = Nvt.Core.Launcher.Contracts;
using M = Nvt.Core.Launcher.Activation;
using I = Nvt.Core.Launcher.Integration;
using P = Nvt.Core.Launcher.Persistence;
using Q = Nvt.Core.Launcher.Coordination;
using static NvtFwCombiner.Infrastructure.VersionManagement.CoreExperienceTranslation;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Retains NFC trust and persistence ports while supplying Core-typed dependencies.</summary>
internal static partial class CoreExperienceDependencies
{
    internal static Recovery.FileSystemManagedSetupRecoveryExecution CreateRecoveryExecution(string statePath)
    {
        CoreExperienceTranslation translation = new();
        return new(CreateRecoveryStateStore(new JsonVersionManagerStateStore(statePath), translation),
            ".launcher-bootstrap.v1.json", new LauncherStateStore(new JsonLauncherBootstrapStateStore(statePath), translation),
            SetupLayout, CreateSeedStore, new PackagePolicy(), PackageLimits, new AdmissionCodec(translation));
    }

    internal static StateStore CreateRecoveryStateStore(JsonVersionManagerStateStore source, CoreExperienceTranslation translation)
    {
        return CreateStateStore(source, ((A.IManagedSetupRecoveryStateReader)source).StatePathIdentity, translation);
    }

    private static StateStore CreateStateStore(JsonVersionManagerStateStore source, string path, CoreExperienceTranslation translation)
    {
        return new(source, translation, path,
            (timeout, token) => P.FileSystemVersionManagerWriteLease.TryAcquireAsync(path, timeout, token));
    }

    internal sealed class RecoveryRootProbe(A.IManagedInstallationRootProbe source) : S.IManagedInstallationRootProbe
    {
        public async ValueTask<S.ManagedInstallationRootObservation> ObserveAsync(string managedRoot, CancellationToken cancellationToken)
        {
            A.ManagedInstallationRootObservation result = await source.ObserveAsync(managedRoot, cancellationToken).ConfigureAwait(false);
            return new((S.ManagedInstallationRootStatus)result.Status);
        }
    }

    internal sealed class RecoveryLifetimeProbe(A.IManagedProcessLifetimeProbe source) : Recovery.IManagedProcessLifetimeProbe
    {
        public async ValueTask<Q.ManagedProcessLifetimeStatus> ObserveAsync(
            string statePath, Q.ManagedProcessLifetimeKind kind, CancellationToken cancellationToken)
        {
            return (Q.ManagedProcessLifetimeStatus)await source.ObserveAsync(
                statePath, (A.ManagedProcessLifetimeKind)kind, cancellationToken).ConfigureAwait(false);
        }
    }

    internal sealed class LauncherStateStore(A.ILauncherBootstrapStateStore source, CoreExperienceTranslation translation)
        : M.ILauncherBootstrapStateStore
    {
        public async ValueTask<M.LauncherBootstrapStateLoadResult> LoadAsync(CancellationToken cancellationToken)
        {
            return translation.ToCore(await source.LoadAsync(cancellationToken).ConfigureAwait(false));
        }

        public async ValueTask<M.LauncherBootstrapStateSaveResult> TrySaveAsync(M.LauncherBootstrapState state, CancellationToken cancellationToken)
        {
            A.LauncherBootstrapStateSaveResult result = await source.TrySaveAsync(
                translation.ToNfc(state), cancellationToken).ConfigureAwait(false);
            return new((M.LauncherBootstrapStateSaveIssue)result.Issue);
        }
    }

    internal static T.LauncherBootstrapRuntimeServices CreateBootstrapServices(string managedRoot, string statePath)
    {
        CoreExperienceTranslation translation = new();
        string seedPath = Path.Combine(managedRoot, FileSystemManagedFirstInstallationRootMaterializer.SeedFileName);
        return new(CreateRecoveryStateStore(new JsonVersionManagerStateStore(statePath), translation),
            CreateStateStore(new JsonVersionManagerStateStore(seedPath), seedPath, translation),
            new LauncherStateStore(new JsonLauncherBootstrapStateStore(statePath), translation),
            CreateVersionRepository(translation, PackageLimits),
            CreateInstalledLauncherRepository(translation));
    }

    internal static R.FileSystemInstalledLauncherRepository CreateInstalledLauncherRepository(CoreExperienceTranslation translation)
    {
        return new(Product, new PackagePolicy(), PackageLimits, new AdmissionCodec(translation));
    }

    internal static R.FileSystemManagedVersionRepository CreateVersionRepository(
        CoreExperienceTranslation translation, C.PackageVerificationLimits limits)
    {
        return new(Product, new PackagePolicy(), limits, new AdmissionCodec(translation));
    }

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
        internal A.IManagedExecutableLaunchLease Source { get; } = source;
        public string ExecutablePath => Source.ExecutablePath;
        public string WorkingDirectory => Source.WorkingDirectory;

        public bool TryValidateForStart()
        {
            return Source.TryValidateForStart();
        }

        public void Dispose()
        {
            Source.Dispose();
        }
    }

    internal sealed class BootstrapLaunch(T.IImmutableBootstrapLaunch source) : A.IImmutableBootstrapLaunch
    {
        public async ValueTask<A.ImmutableBootstrapAdmissionResult> WaitForAdmissionAsync(
            A.ImmutableBootstrapWaitBudget budget, CancellationToken cancellationToken)
        {
            T.ImmutableBootstrapAdmissionResult result = await source.WaitForAdmissionAsync(
                new(budget.RemainingOperation, budget.RemainingTotal), cancellationToken).ConfigureAwait(false);
            return new((A.ImmutableBootstrapAdmissionOutcome)result.Outcome, result.ExitCode,
                (A.ImmutableBootstrapExitIssue)result.ExitIssue);
        }

        public async ValueTask<A.ImmutableBootstrapCompletionResult> WaitForCompletionAsync(
            A.ImmutableBootstrapWaitBudget budget, CancellationToken cancellationToken)
        {
            T.ImmutableBootstrapCompletionResult result = await source.WaitForCompletionAsync(
                new(budget.RemainingOperation, budget.RemainingTotal), cancellationToken).ConfigureAwait(false);
            return new((A.ImmutableBootstrapCompletionOutcome)result.Outcome, result.ExitCode,
                (A.ImmutableBootstrapExitIssue)result.ExitIssue);
        }

        public void Dispose()
        {
            source.Dispose();
        }
    }

    internal sealed class StateStore(
        A.IVersionManagerStateStore source, CoreExperienceTranslation translation, string statePath,
        Func<TimeSpan, CancellationToken, ValueTask<P.VersionManagerWriteLeaseResult>> acquireWriter)
        : Recovery.IManagedSetupRecoveryStateStore
    {
        public string StatePathIdentity => statePath;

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

    internal sealed class SetupMarkerCodec : Recovery.IManagedSetupMarkerCodec
    {
        public ReadOnlyMemory<byte> Encode(Recovery.ManagedSetupMarker marker)
        {
            ArgumentNullException.ThrowIfNull(marker);
            return ManagedSetupTransactionCodec.Serialize(ToNfc(marker));
        }

        public Recovery.ManagedSetupMarker? Decode(ReadOnlyMemory<byte> exactBytes)
        {
            ManagedSetupTransactionDocument? marker = ManagedSetupTransactionCodec.Parse(exactBytes);
            return marker is null ? null : ToCore(marker);
        }
    }

    internal static P.IVersionManagerStateStore CreateSeedStore(string path)
    {
        return CreateStateStore(new JsonVersionManagerStateStore(path, allowUnboundSeedTemplate: true), path, new CoreExperienceTranslation());
    }

    internal sealed class SetupDescriptorReader : Recovery.IManagedSetupPayloadDescriptorReader
    {
        private static readonly VersionManagementJsonContext JsonContext = new(new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            MaxDepth = 12,
            PropertyNameCaseInsensitive = false,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        });

        public Recovery.ManagedSetupPayloadDescriptor? ReadValidated(ReadOnlyMemory<byte> exactBytes)
        {
            using JsonDocument json = EmbeddedVersionManagementSchema.ParseStrict(exactBytes, maximumDepth: 12);
            if (!ManagedSetupPayloadAdmissionSchema.IsValid(json.RootElement))
            {
                return null;
            }
            ManagedSetupPayloadAdmissionDescriptorDocument? document = JsonSerializer.Deserialize(
                json.RootElement, JsonContext.ManagedSetupPayloadAdmissionDescriptorDocument);
            return document is null ? null : new(document.LauncherVersion, document.SourceCommit,
                new(document.Bootstrap.InstalledFileName, document.Bootstrap.Size,
                    document.Bootstrap.Sha256, document.Bootstrap.SourceCommit));
        }
    }

    internal sealed class PayloadCapture(S.IManagedDistributionPayloadCapture source) : A.IManagedDistributionPayloadCapture
    {
        internal S.IManagedDistributionPayloadCapture Source { get; } = source;
        public A.ManagedDistributionPayloadIdentity Identity => ToNfc(Source.Identity);

        public void Dispose()
        {
            Source.Dispose();
        }
    }

    internal sealed class SetupProgress(IProgress<A.ManagedFirstInstallationProgress> source) : IProgress<S.ManagedFirstInstallationProgress>
    {
        public void Report(S.ManagedFirstInstallationProgress value)
        {
            source.Report(ToNfc(value));
        }
    }

    internal sealed class PromotedInstallation(
        S.IManagedPromotedFirstInstallation source, CoreExperienceTranslation translation) : A.IManagedPromotedFirstInstallation
    {
        public string ManagedRoot => source.ManagedRoot;
        public A.ManagedVersionAdmission Admission => translation.ToNfc(source.Admission);

        public async ValueTask<A.ManagedFirstInstallationTransactionIssue> RecordBootstrapLaunchAsync(CancellationToken cancellationToken)
        {
            return (A.ManagedFirstInstallationTransactionIssue)await source.RecordBootstrapLaunchAsync(cancellationToken).ConfigureAwait(false);
        }

        public async ValueTask<A.ManagedExecutableLaunchLeaseResult> AcquireBootstrapLaunchLeaseAsync(
            A.ManagedImmutableBootstrapIdentity expectedIdentity, CancellationToken cancellationToken)
        {
            C.ManagedExecutableLaunchLeaseResult result = await source.AcquireBootstrapLaunchLeaseAsync(
                ToCore(expectedIdentity), cancellationToken).ConfigureAwait(false);
#pragma warning disable CA2000 // The returned result transfers executable custody to the NFC caller.
            return new(result.Lease is { } lease ? new InstalledLauncherLease(lease) : null, (A.ManagedExecutableLaunchIssue)result.Issue);
#pragma warning restore CA2000
        }

        public async ValueTask<A.ManagedFirstInstallationTransactionIssue> CompleteAsync(CancellationToken cancellationToken)
        {
            return (A.ManagedFirstInstallationTransactionIssue)await source.CompleteAsync(cancellationToken).ConfigureAwait(false);
        }

        public void Dispose()
        {
            source.Dispose();
        }
    }
}
