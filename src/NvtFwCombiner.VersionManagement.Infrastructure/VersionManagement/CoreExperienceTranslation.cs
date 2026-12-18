// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Runtime.CompilerServices;
using A = NvtFwCombiner.Application.VersionManagement;
using C = Nvt.Core.Launcher.Contracts;
using M = Nvt.Core.Launcher.Activation;
using I = Nvt.Core.Launcher.Integration;
using S = Nvt.Core.Launcher.Setup;
using R = Nvt.Core.Launcher.Recovery;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>One translation boundary, retaining identity for immutable values returned to their original owner.</summary>
internal sealed class CoreExperienceTranslation
{
    // ConditionalWeakTable protects concurrent translations; entries live only as long as either value is in use.
    private readonly ConditionalWeakTable<object, object> _pairs = [];

    internal static I.VersionManagementLimits Limits { get; } = new(
        A.UpdateCatalogValidator.MaximumVersionCount, A.UpdateCatalogValidator.MaximumPackageBytes,
        A.UpdateCatalogValidator.MaximumReleaseNotesBytes,
        NvtFwCombiner.Contracts.VersionManagement.ManagedRelativePathRules.MaximumCharacters,
        FileSystemUpdateSourceRegistry.MaximumEntries, 128);

    internal static C.ProductDescriptor Product { get; } = new(
        "NVT FW Combiner", "win-x64", A.UpdateSourceRegistrySnapshot.ProductionRegistryId,
        "NvtFwCombiner.exe", A.ManagedLauncherIdentity.ExecutablePath,
        FileSystemManagedFirstInstallationRootMaterializer.BootstrapFileName,
        ArchiveRootName, InheritedManagedProcessLifetime.ProtocolNames);

    internal const int MaximumBootstrapIdentityCharacters = 128;

    internal static Nvt.Core.Launcher.Transport.InheritedManagedBootstrapIdentityContext BootstrapIdentityContext { get; } =
        new(Product, MaximumBootstrapIdentityCharacters);

    internal static C.PackageVerificationLimits PackageLimits { get; } = new(
        FileSystemManagedVersionRepository.MaximumArchiveEntries,
        A.UpdateCatalogValidator.MaximumPackageBytes,
        FileSystemManagedVersionRepository.MaximumExpandedBytes,
        FileSystemManagedVersionRepository.MaximumManifestBytes,
        FileSystemManagedVersionRepository.MaximumAdmissionBytes,
        A.ManagedLauncherIdentity.MaximumExecutableBytes,
        FileSystemManagedVersionRepository.MaximumInstalledDirectories);

    internal static C.PackageManifest ToCore(ReleaseManifestDocument manifest, A.ManagedAppVersion version)
    {
        return new(manifest.Product!, manifest.RuntimeIdentifier!, ToCore(version),
            [.. manifest.Files!.Select(file => new C.PackageFile(file.Path, file.Size, file.Sha256))],
            manifest.Launcher is { } launcher
                ? new(ToCore(A.ManagedAppVersion.Parse(launcher.LauncherVersion!)), launcher.ProtocolVersion!.Value,
                    launcher.ExecutableRelativePath!, launcher.Size!.Value, launcher.Sha256!)
                : null);
    }

    private A.ManagedLauncherIdentity ToNfc(C.ManagedLauncherIdentity value)
    {
        return Pair(value, item => A.ManagedLauncherIdentity.Create(ToNfc(item.OwnerAppVersion),
            item.OwnerAdmissionIdentity, item.OwnerReleaseManifestSha256, ToNfc(item.LauncherVersion),
            item.ProtocolVersion, item.ExecutableRelativePath, item.Size, item.Sha256));
    }

    internal C.ManagedLauncherIdentity ToCore(A.ManagedLauncherIdentity value)
    {
        return Pair(value, item => C.ManagedLauncherIdentity.Create(Product, PackageLimits.MaximumExecutableBytes, ToCore(item.OwnerAppVersion),
            item.OwnerAdmissionIdentity, item.OwnerReleaseManifestSha256, ToCore(item.LauncherVersion),
            item.ProtocolVersion, item.ExecutableRelativePath, item.Size, item.Sha256));
    }

    internal M.LauncherBootstrapStateLoadResult ToCore(A.LauncherBootstrapStateLoadResult value)
    {
        A.LauncherBootstrapState? state = value.State;
        return new(state is null ? null : M.LauncherBootstrapState.Create(state.ManagedRootIdentity,
            state.Active is { } active ? ToCore(active) : null,
            state.LastKnownGood is { } previous ? ToCore(previous) : null,
            state.Pending is { } pending ? M.PendingLauncherActivation.Create(ToCore(pending.Candidate),
                pending.PreviousActive is { } priorActive ? ToCore(priorActive) : null,
                pending.PreviousLastKnownGood is { } priorGood ? ToCore(priorGood) : null,
                (M.LauncherActivationPhase)pending.Phase) : null,
            state.Failed is { } failed ? ToCore(failed) : null), (M.LauncherBootstrapStateLoadIssue)value.Issue);
    }

    internal A.LauncherBootstrapState ToNfc(M.LauncherBootstrapState value)
    {
        return A.LauncherBootstrapState.Create(value.ManagedRootIdentity,
            value.Active is { } active ? ToNfc(active) : null,
            value.LastKnownGood is { } previous ? ToNfc(previous) : null,
            value.Pending is { } pending ? A.PendingLauncherActivation.Create(ToNfc(pending.Candidate),
                pending.PreviousActive is { } priorActive ? ToNfc(priorActive) : null,
                pending.PreviousLastKnownGood is { } priorGood ? ToNfc(priorGood) : null,
                (A.LauncherActivationPhase)pending.Phase) : null,
            value.Failed is { } failed ? ToNfc(failed) : null);
    }

    internal A.InstalledLauncherResult ToNfc(C.InstalledLauncherResult value)
    {
        return new(value.Identity is { } identity ? ToNfc(identity) : null, (A.InstalledLauncherIssue)value.Issue);
    }

    internal A.InstalledLauncherLaunchResult ToNfc(C.InstalledLauncherLaunchResult value)
    {
#pragma warning disable CA2000 // Ownership transfers to the returned launch result.
        return new(value.Identity is { } identity ? ToNfc(identity) : null,
            value.Lease is { } lease ? new CoreExperienceDependencies.InstalledLauncherLease(lease) : null,
            (A.InstalledLauncherIssue)value.Issue);
#pragma warning restore CA2000
    }

    private static string ArchiveRootName(C.ManagedAppVersion version)
    {
        return $"NvtFwCombiner-v{version}-win-x64";
    }

    private TDestination Pair<TSource, TDestination>(TSource source, Func<TSource, TDestination> create)
        where TSource : class
        where TDestination : class
    {
        return (TDestination)_pairs.GetValue(source, value =>
        {
            TDestination translated = create((TSource)value);
            _pairs.Add(translated, value);
            return translated;
        });
    }

    internal static C.ManagedAppVersion ToCore(A.ManagedAppVersion value)
    {
        return value.CoreValue;
    }

    internal static A.ManagedAppVersion ToNfc(C.ManagedAppVersion value)
    {
        return new(value);
    }

    internal static C.ManagedAppVersion? ToCore(A.ManagedAppVersion? value)
    {
        return value is { } version ? ToCore(version) : null;
    }

    internal static A.ManagedAppVersion? ToNfc(C.ManagedAppVersion? value)
    {
        return value is { } version ? ToNfc(version) : null;
    }

    internal C.ManagedVersionAdmission ToCore(A.ManagedVersionAdmission value)
    {
        return Pair(value, item => new C.ManagedVersionAdmission(
            ToCore(item.Version), item.AdmissionIdentity, item.ReleaseManifestSha256));
    }

    internal A.ManagedVersionAdmission ToNfc(C.ManagedVersionAdmission value)
    {
        return Pair(value, item => new A.ManagedVersionAdmission(
            ToNfc(item.Version), item.AdmissionIdentity, item.ReleaseManifestSha256));
    }

    private static M.PendingVersionActivation? ToCore(A.PendingVersionActivation? value)
    {
        return value is null ? null : new(ToCore(value.CandidateVersion), value.CandidateAdmissionIdentity,
            ToCore(value.PreviousActiveVersion), ToCore(value.PreviousLastKnownGoodVersion),
            (M.VersionActivationPhase)value.Phase);
    }

    private static A.PendingVersionActivation? ToNfc(M.PendingVersionActivation? value)
    {
        return value is null ? null : new(ToNfc(value.CandidateVersion), value.CandidateAdmissionIdentity,
            ToNfc(value.PreviousActiveVersion), ToNfc(value.PreviousLastKnownGoodVersion),
            (A.VersionActivationPhase)value.Phase);
    }

    internal M.VersionManagerState ToCore(A.VersionManagerState value)
    {
        return Pair(value, item => M.VersionManagerState.Create(
            item.UpdateSource, ToCore(item.ActiveVersion), ToCore(item.LastKnownGoodVersion),
            item.Admissions.Select(ToCore), ToCore(item.PendingActivation), ToCore(item.FailedActivationVersion),
            item.RetentionReviewDue,
            item.PendingMutation is { } mutation
                ? new((M.ManagedVersionMutationKind)mutation.Kind, ToCore(mutation.Admission)) : null,
            item.ManagedRootIdentity,
            item.SourceRegistryState is { } registry
                ? new(registry.AcceptedRevision, registry.AcceptedDigest, registry.IsManualPin) : null));
    }

    internal A.VersionManagerState ToNfc(M.VersionManagerState value)
    {
        return Pair(value, item => A.VersionManagerState.Create(
            item.UpdateSource, ToNfc(item.ActiveVersion), ToNfc(item.LastKnownGoodVersion),
            item.Admissions.Select(ToNfc), ToNfc(item.PendingActivation), ToNfc(item.FailedActivationVersion),
            item.RetentionReviewDue,
            item.PendingMutation is { } mutation
                ? new((A.ManagedVersionMutationKind)mutation.Kind, ToNfc(mutation.Admission)) : null,
            item.ManagedRootIdentity,
            item.SourceRegistryState is { } registry
                ? new(registry.AcceptedRevision, registry.AcceptedDigest, registry.IsManualPin) : null));
    }

    internal C.UpdateCatalogVersionSnapshot ToCore(A.UpdateCatalogVersionSnapshot value)
    {
        return Pair(value, item => C.UpdateCatalogVersionSnapshot.Create(
            Limits.MaximumPackageBytes, Limits.MaximumReleaseNoteBytes, ToCore(item.Version), item.PublishedAt,
            new(item.PackagePath.Value), item.PackageSize, item.PackageSha256, item.ReleaseManifestSha256,
            item.ReleaseNotes, (C.UpdateNotificationPolicy)item.NotificationPolicy));
    }

    internal A.UpdateCatalogVersionSnapshot ToNfc(C.UpdateCatalogVersionSnapshot value)
    {
        return Pair(value, item => new A.UpdateCatalogVersionSnapshot(
            ToNfc(item.Version), item.PublishedAt, new(item.PackagePath.Value!), item.PackageSize,
            item.PackageSha256, item.ReleaseManifestSha256, item.ReleaseNotes,
            (A.UpdateNotificationPolicy)item.NotificationPolicy));
    }

    private I.UpdateCatalogSnapshot ToCore(A.UpdateCatalogSnapshot value)
    {
        return Pair(value, item => I.UpdateCatalogSnapshot.Create(Limits, [.. item.Versions.Select(ToCore)]));
    }

    private A.UpdateCatalogSnapshot ToNfc(I.UpdateCatalogSnapshot value)
    {
        return Pair(value, item => new A.UpdateCatalogSnapshot([.. item.Versions.Select(ToNfc)]));
    }

    internal I.UpdateCatalogLoadResult ToCore(A.UpdateCatalogLoadResult value)
    {
        return new(value.Snapshot is { } catalog ? ToCore(catalog) : null, (I.UpdateCatalogLoadIssue)value.Issue,
            value.ContentIdentity is { } identity ? new(identity.SchemaVersion, identity.Sha256) : null);
    }

    private C.VerifiedUpdateCandidate ToCore(A.VerifiedUpdateCandidate value)
    {
        return Pair(value, item => new C.VerifiedUpdateCandidate(ToCore(item.Version), item.AdmissionIdentity, item.ReleaseNotes));
    }

    private A.VerifiedUpdateCandidate ToNfc(C.VerifiedUpdateCandidate value)
    {
        return Pair(value, item => new A.VerifiedUpdateCandidate(ToNfc(item.Version), item.AdmissionIdentity, item.ReleaseNotes));
    }

    internal C.ManagedPackageVerificationResult ToCore(A.ManagedPackageVerificationResult value)
    {
        return new(value.Candidate is { } candidate ? ToCore(candidate) : null, (C.ManagedVersionInstallIssue)value.Issue)
        {
            HasSupportedManagedLauncher = value.HasSupportedManagedLauncher,
        };
    }

    internal C.ManagedVersionInstallResult ToCore(A.ManagedVersionInstallResult value)
    {
        return new(value.Admission is { } admission ? ToCore(admission) : null,
            (C.ManagedVersionInstallIssue)value.Issue, value.WasAlreadyInstalled)
        {
            FailureDetail = value.FailureDetail,
        };
    }

    internal A.ManagedPackageVerificationResult ToNfc(C.ManagedPackageVerificationResult value)
    {
        return new(value.Candidate is { } candidate ? ToNfc(candidate) : null, (A.ManagedVersionInstallIssue)value.Issue)
        {
            HasSupportedManagedLauncher = value.HasSupportedManagedLauncher,
        };
    }

    internal A.ManagedVersionInstallResult ToNfc(C.ManagedVersionInstallResult value)
    {
        return new(value.Admission is { } admission ? ToNfc(admission) : null,
            (A.ManagedVersionInstallIssue)value.Issue, value.WasAlreadyInstalled)
        {
            FailureDetail = value.FailureDetail,
        };
    }

    internal A.ManagedVersionInventoryReadResult ToNfc(M.ManagedVersionInventoryReadResult value)
    {
        return value.IsSuccess ? A.ManagedVersionInventoryReadResult.Success(ToNfc(value.Inventory!))
            : A.ManagedVersionInventoryReadResult.Unavailable();
    }

    private M.ManagedVersionInventory ToCore(A.ManagedVersionInventory value)
    {
        return Pair(value, item => M.ManagedVersionInventory.Create(item.Versions.Select(row => new M.InstalledVersionSnapshot(
            ToCore(row.Version), row.AdmissionIdentity, (M.ManagedVersionIntegrity)row.Integrity,
            (M.ManagedVersionDamageReason?)row.DamageReason, row.IsActive, row.IsLastKnownGood,
            (M.ManagedVersionAdmissionState)row.AdmissionState,
            row.ObservedAdmission is { } admission ? ToCore(admission) : null))));
    }

    internal A.ManagedVersionInventory ToNfc(M.ManagedVersionInventory value)
    {
        return Pair(value, item => A.ManagedVersionInventory.Create(item.Versions.Select(row => new A.InstalledVersionSnapshot(
            ToNfc(row.Version), row.AdmissionIdentity, (A.ManagedVersionIntegrity)row.Integrity,
            (A.ManagedVersionDamageReason?)row.DamageReason, row.IsActive, row.IsLastKnownGood,
            (A.ManagedVersionAdmissionState)row.AdmissionState,
            row.ObservedAdmission is { } admission ? ToNfc(admission) : null))));
    }

    internal M.ManagedVersionInventoryReadResult ToCore(A.ManagedVersionInventoryReadResult value)
    {
        return value.IsSuccess ? M.ManagedVersionInventoryReadResult.Success(ToCore(value.Inventory!))
            : M.ManagedVersionInventoryReadResult.Unavailable();
    }

    internal M.LauncherMutationProtection ToCore(A.LauncherMutationProtection value)
    {
        return new((M.LauncherMutationFenceIssue)value.Issue, value.HasPendingActivation,
            value.ActiveOwner is { } active ? ToCore(active) : null,
            value.LastKnownGoodOwner is { } previous ? ToCore(previous) : null,
            [.. value.PendingOwners.Select(ToCore)]);
    }

    private I.UpdateSourceRegistrySnapshot ToCore(A.UpdateSourceRegistrySnapshot value)
    {
        return Pair(value, registry => I.UpdateSourceRegistrySnapshot.Create(
            Limits, Product, registry.RegistryId, registry.RegistryRevision, registry.PublishedAtUtc,
            I.UpdateCatalogPublicationAssertion.Create(registry.CatalogPublication.LatestVersion.ToString(),
                registry.CatalogPublication.CatalogSchemaVersion, registry.CatalogPublication.CatalogSha256),
            registry.ContentDigest,
            [.. registry.Entries.Select(entry => I.UpdateSourceRegistryEntry.Create(entry.CatalogPath,
                (I.UpdateSourceRegistryEntryStatus)entry.Status))]));
    }

    private A.UpdateSourceRegistrySnapshot ToNfc(I.UpdateSourceRegistrySnapshot value)
    {
        return Pair(value, registry => new A.UpdateSourceRegistrySnapshot(
            registry.RegistryId, registry.RegistryRevision, registry.PublishedAtUtc,
            new A.UpdateCatalogPublicationAssertion(registry.CatalogPublication.LatestVersion.ToString(),
                registry.CatalogPublication.CatalogSchemaVersion, registry.CatalogPublication.CatalogSha256),
            registry.ContentDigest,
            [.. registry.Entries.Select(entry => new A.UpdateSourceRegistryEntry(entry.CatalogPath,
                (A.UpdateSourceRegistryEntryStatus)entry.Status))]));
    }

    internal I.UpdateSourceRegistryLoadResult ToCore(A.UpdateSourceRegistryLoadResult value)
    {
        return new(value.Snapshot is { } registry ? ToCore(registry) : null,
            (I.UpdateSourceRegistryLoadIssue)value.Issue,
            value.Replicas is null ? null : [.. value.Replicas.Select(replica => new I.UpdateSourceRegistryReplicaObservation(
                replica.Position, (I.UpdateSourceRegistryLoadIssue)replica.Issue, replica.RegistryRevision, replica.IsSelected))]);
    }

    internal A.UpdateSourceRegistryLoadResult ToNfc(I.UpdateSourceRegistryLoadResult value)
    {
        return new(value.Snapshot is { } registry ? ToNfc(registry) : null,
            (A.UpdateSourceRegistryLoadIssue)value.Issue,
            value.Replicas is null ? null : [.. value.Replicas.Select(ToNfc)]);
    }

    private static A.UpdateSourceRegistryReplicaObservation ToNfc(I.UpdateSourceRegistryReplicaObservation value)
    {
        return new(value.Position, (A.UpdateSourceRegistryLoadIssue)value.Issue, value.RegistryRevision, value.IsSelected);
    }

    internal A.VersionManagementSnapshot ToNfc(I.VersionManagementSnapshot value)
    {
        return new(value.State is { } state ? ToNfc(state) : null, ToNfc(value.Inventory),
            value.Catalog is { } catalog ? ToNfc(catalog) : null,
            value.VerifiedCandidate is { } candidate ? ToNfc(candidate) : null,
            (A.VersionSourceStatus)value.SourceStatus, (A.UpdateCatalogLoadIssue?)value.CatalogIssue,
            value.Generation, value.ShouldPromptForUpdate, (A.VersionManagerStateLoadIssue)value.StateIssue,
            (A.ManagedVersionInventoryReadIssue)value.InventoryIssue, (A.VersionRegistryStatus)value.RegistryStatus,
            (A.UpdateSourceRegistryIssue)value.RegistryIssue);
    }

    internal A.VersionInstallOperationResult ToNfc(I.VersionInstallOperationResult value)
    {
        return new(ToNfc(value.Install), ToNfc(value.Snapshot));
    }

    internal A.VersionDeleteOperationResult ToNfc(I.VersionDeleteOperationResult value)
    {
        return new(new((A.ManagedVersionDeleteBlock)value.Decision.Block, value.Decision.RequiresRollbackLossWarning),
            (A.VersionDeleteOperationIssue)value.OperationIssue, (A.ManagedVersionDeleteIssue?)value.RepositoryIssue,
            ToNfc(value.Snapshot));
    }

    internal static A.VersionEnvironmentSelfTestResult ToNfc(I.VersionEnvironmentSelfTestResult value)
    {
        return new((A.UpdateSourceRegistryLoadIssue)value.RegistryIssue,
            [.. value.Attempts.Select(attempt => new A.VersionEnvironmentSelfTestAttempt(attempt.SourceRoot,
                (A.UpdateSourceRegistryEntryStatus)attempt.Status, (A.UpdateCatalogLoadIssue)attempt.CatalogIssue,
                (A.ManagedVersionInstallIssue?)attempt.PackageIssue, ToNfc(attempt.NewestVersion), attempt.IsVerified))],
            [.. value.Replicas.Select(ToNfc)],
            (A.UpdateSourceRegistryIssue)value.AuthorityIssue, value.AcceptedRegistryRevision);
    }

    private static S.FreshInstallationCandidateIdentity ToCore(A.FreshInstallationCandidateIdentity value)
    {
        return new(Limits.MaximumRegistryIdCharacters, value.RegistryId, value.RegistryRevision, value.RegistryDigest,
            value.CatalogSchemaVersion, ToCore(value.CatalogLatestVersion), value.CatalogDigest, value.CatalogPath,
            value.SourceRoot, (S.FreshInstallationSourceStatus)value.SourceStatus, value.PackagePath, value.PackageSize,
            value.PackageSha256, value.ReleaseManifestSha256);
    }

    private static A.FreshInstallationCandidateIdentity ToNfc(S.FreshInstallationCandidateIdentity value)
    {
        return new(value.RegistryId, value.RegistryRevision, value.RegistryDigest,
            value.CatalogSchemaVersion, ToNfc(value.CatalogLatestVersion), value.CatalogDigest, value.CatalogPath,
            value.SourceRoot, (A.UpdateSourceRegistryEntryStatus)value.SourceStatus, value.PackagePath, value.PackageSize,
            value.PackageSha256, value.ReleaseManifestSha256);
    }

    internal S.FreshInstallationCandidate ToCore(A.FreshInstallationCandidate value)
    {
        return Pair(value, item => new S.FreshInstallationCandidate(ToCore(item.Identity), ToCore(item.Package),
            ToCore(new A.VerifiedUpdateCandidate(item.Package.Version, item.Package.Identity, item.Package.ReleaseNotes))));
    }

    internal A.FreshInstallationCandidate ToNfc(S.FreshInstallationCandidate value)
    {
        return Pair(value, item => new A.FreshInstallationCandidate(ToNfc(item.Identity), ToNfc(item.Package),
            ToNfc(new C.VerifiedUpdateCandidate(item.Package.Version, item.Package.Identity, item.Package.ReleaseNotes))));
    }

    internal A.FreshInstallationCandidateResult ToNfc(S.FreshInstallationCandidateResult value)
    {
        return new(value.Candidate is { } candidate ? ToNfc(candidate) : null, (A.FreshInstallationCandidateIssue)value.Issue);
    }

    internal const int MaximumSetupDescriptorBytes = 64 * 1024;

    internal static R.ManagedSetupMarker ToCore(ManagedSetupTransactionDocument value)
    {
        return new(value.TransactionId, value.ManagedRootIdentity, value.StatePathIdentity,
            new(value.DistributionLauncherExecutable.Size, value.DistributionLauncherExecutable.Sha256,
                value.PayloadAdmission.DescriptorSize, value.PayloadAdmission.DescriptorSha256,
                value.PayloadAdmission.BootstrapInstalledFileName, value.PayloadAdmission.BootstrapSize,
                value.PayloadAdmission.BootstrapSha256),
            new(value.Candidate.RegistryRevision, value.Candidate.RegistryDigest, value.Candidate.CatalogSchemaVersion,
                value.Candidate.CatalogLatestVersion, value.Candidate.CatalogDigest, value.Candidate.CatalogPath,
                value.Candidate.RegistryId, value.Candidate.SourceRoot, value.Candidate.SourceStatus, value.Candidate.Version,
                value.Candidate.PackagePath, value.Candidate.PackageSize, value.Candidate.PackageSha256,
                value.Candidate.ReleaseManifestSha256, value.Candidate.EntryIdentity), value.OwnedPaths, value.Phase);
    }

    internal static ManagedSetupTransactionDocument ToNfc(R.ManagedSetupMarker value)
    {
        return new("1.0", "NVT FW Combiner", 1, value.TransactionId, value.ManagedRootIdentity, value.StatePathIdentity,
            new(value.Payload.LauncherSize, value.Payload.LauncherSha256),
            new(value.Payload.DescriptorSize, value.Payload.DescriptorSha256, value.Payload.BootstrapFileName,
                value.Payload.BootstrapSize, value.Payload.BootstrapSha256),
            new(value.Candidate.RegistryRevision, value.Candidate.RegistryDigest, value.Candidate.CatalogSchemaVersion,
                value.Candidate.CatalogLatestVersion, value.Candidate.CatalogDigest, value.Candidate.CatalogPath,
                value.Candidate.RegistryId, value.Candidate.SourceRoot, value.Candidate.SourceStatus, value.Candidate.Version,
                value.Candidate.PackagePath, value.Candidate.PackageSize, value.Candidate.PackageSha256,
                value.Candidate.ReleaseManifestSha256, value.Candidate.EntryIdentity), [.. value.OwnedPaths], value.Phase);
    }

    internal static R.ManagedSetupLayout SetupLayout { get; } = new(Product,
        FileSystemManagedFirstInstallationRootMaterializer.DistributionLauncherFileName,
        FileSystemManagedFirstInstallationRootMaterializer.SeedFileName, ".nfc-setup-probe-");

    internal static C.ManagedImmutableBootstrapIdentity ToCore(A.ManagedImmutableBootstrapIdentity value)
    {
        return C.ManagedImmutableBootstrapIdentity.Create(Product, value.FileName, value.Length, value.Sha256);
    }

    internal static A.ManagedExecutableLaunchLeaseResult ToNfc(C.ManagedExecutableLaunchLeaseResult value)
    {
#pragma warning disable CA2000 // The returned result transfers executable custody to the NFC caller.
        return new(value.Lease is { } lease ? new CoreExperienceDependencies.InstalledLauncherLease(lease) : null,
            (A.ManagedExecutableLaunchIssue)value.Issue);
#pragma warning restore CA2000
    }

    internal static A.ImmutableBootstrapStartResult ToNfc(Nvt.Core.Launcher.Transport.ImmutableBootstrapStartResult value)
    {
#pragma warning disable CA2000 // The returned result transfers receipt custody to the NFC caller.
        return new(value.Launch is { } launch ? new CoreExperienceDependencies.BootstrapLaunch(launch) : null,
            (A.ImmutableBootstrapStartIssue)value.Issue);
#pragma warning restore CA2000
    }

    internal static A.ManagedImmutableBootstrapIdentity ToNfc(C.ManagedImmutableBootstrapIdentity value)
    {
        return new(value.FileName, value.Length, value.Sha256);
    }

    internal static S.ManagedDistributionPayloadIdentity ToCore(A.ManagedDistributionPayloadIdentity value)
    {
        return new(MaximumSetupDescriptorBytes, ToCore(value.LauncherVersion), value.SourceCommit,
            value.LauncherSize, value.LauncherSha256, value.DescriptorSize, value.DescriptorSha256, ToCore(value.Bootstrap));
    }

    internal static A.ManagedDistributionPayloadIdentity ToNfc(S.ManagedDistributionPayloadIdentity value)
    {
        return new(ToNfc(value.LauncherVersion), value.SourceCommit, value.LauncherSize, value.LauncherSha256,
            value.DescriptorSize, value.DescriptorSha256, ToNfc(value.Bootstrap));
    }

    internal static A.ManagedFirstInstallationProgress ToNfc(S.ManagedFirstInstallationProgress value)
    {
        return new((A.ManagedFirstInstallationProgressStage)value.Stage, value.CompletedWork, value.TotalWork);
    }

    internal A.ManagedFirstInstallationMaterializationResult ToNfc(S.ManagedFirstInstallationMaterializationResult value)
    {
#pragma warning disable CA2000 // The returned result transfers promoted custody to the NFC caller.
        return new(value.Installation is { } installation
            ? new CoreExperienceDependencies.PromotedInstallation(installation, this) : null,
            (A.ManagedFirstInstallationMaterializationIssue)value.Issue);
#pragma warning restore CA2000
    }
}
