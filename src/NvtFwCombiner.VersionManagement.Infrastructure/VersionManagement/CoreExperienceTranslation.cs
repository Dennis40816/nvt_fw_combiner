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

    internal static I.VersionManagementLimits Limits => A.VersionManagementCoreLimits.Value;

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

    internal static C.PackageManifest ToCore(ReleaseManifestDocument manifest, C.ManagedAppVersion version)
    {
        return new(manifest.Product!, manifest.RuntimeIdentifier!, version,
            [.. manifest.Files!.Select(file => new C.PackageFile(file.Path, file.Size, file.Sha256))],
            manifest.Launcher is { } launcher
                ? new(C.ManagedAppVersion.Parse(launcher.LauncherVersion!), launcher.ProtocolVersion!.Value,
                    launcher.ExecutableRelativePath!, launcher.Size!.Value, launcher.Sha256!)
                : null);
    }

    private A.ManagedLauncherIdentity ToNfc(C.ManagedLauncherIdentity value)
    {
        return Pair(value, item => A.ManagedLauncherIdentity.Create(item.OwnerAppVersion,
            item.OwnerAdmissionIdentity, item.OwnerReleaseManifestSha256, item.LauncherVersion,
            item.ProtocolVersion, item.ExecutableRelativePath, item.Size, item.Sha256));
    }

    internal C.ManagedLauncherIdentity ToCore(A.ManagedLauncherIdentity value)
    {
        return Pair(value, item => C.ManagedLauncherIdentity.Create(Product, PackageLimits.MaximumExecutableBytes, item.OwnerAppVersion,
            item.OwnerAdmissionIdentity, item.OwnerReleaseManifestSha256, item.LauncherVersion,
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
            value.Lease, (A.InstalledLauncherIssue)value.Issue);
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

    private static M.PendingVersionActivation? ToCore(A.PendingVersionActivation? value)
    {
        return value is null ? null : new(value.CandidateVersion, value.CandidateAdmissionIdentity,
            value.PreviousActiveVersion, value.PreviousLastKnownGoodVersion,
            (M.VersionActivationPhase)value.Phase);
    }

    private static A.PendingVersionActivation? ToNfc(M.PendingVersionActivation? value)
    {
        return value is null ? null : new(value.CandidateVersion, value.CandidateAdmissionIdentity,
            value.PreviousActiveVersion, value.PreviousLastKnownGoodVersion,
            (A.VersionActivationPhase)value.Phase);
    }

    internal M.VersionManagerState ToCore(A.VersionManagerState value)
    {
        return Pair(value, item => M.VersionManagerState.Create(
            item.UpdateSource, item.ActiveVersion, item.LastKnownGoodVersion,
            item.Admissions, ToCore(item.PendingActivation), item.FailedActivationVersion,
            item.RetentionReviewDue,
            item.PendingMutation is { } mutation
                ? new((M.ManagedVersionMutationKind)mutation.Kind, mutation.Admission) : null,
            item.ManagedRootIdentity,
            item.SourceRegistryState is { } registry
                ? new(registry.AcceptedRevision, registry.AcceptedDigest, registry.IsManualPin) : null));
    }

    internal A.VersionManagerState ToNfc(M.VersionManagerState value)
    {
        return Pair(value, item => A.VersionManagerState.Create(
            item.UpdateSource, item.ActiveVersion, item.LastKnownGoodVersion,
            item.Admissions, ToNfc(item.PendingActivation), item.FailedActivationVersion,
            item.RetentionReviewDue,
            item.PendingMutation is { } mutation
                ? new((A.ManagedVersionMutationKind)mutation.Kind, mutation.Admission) : null,
            item.ManagedRootIdentity,
            item.SourceRegistryState is { } registry
                ? new(registry.AcceptedRevision, registry.AcceptedDigest, registry.IsManualPin) : null));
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
        return new(value.State is { } state ? ToNfc(state) : null, value.Inventory, value.Catalog, value.VerifiedCandidate,
            (A.VersionSourceStatus)value.SourceStatus, value.CatalogIssue,
            value.Generation, value.ShouldPromptForUpdate, (A.VersionManagerStateLoadIssue)value.StateIssue,
            value.InventoryIssue, (A.VersionRegistryStatus)value.RegistryStatus,
            (A.UpdateSourceRegistryIssue)value.RegistryIssue);
    }

    internal A.VersionInstallOperationResult ToNfc(I.VersionInstallOperationResult value)
    {
        return new(value.Install, ToNfc(value.Snapshot));
    }

    internal A.VersionDeleteOperationResult ToNfc(I.VersionDeleteOperationResult value)
    {
        return new(value.Decision, (A.VersionDeleteOperationIssue)value.OperationIssue, value.RepositoryIssue,
            ToNfc(value.Snapshot));
    }

    internal static A.VersionEnvironmentSelfTestResult ToNfc(I.VersionEnvironmentSelfTestResult value)
    {
        return new((A.UpdateSourceRegistryLoadIssue)value.RegistryIssue,
            [.. value.Attempts.Select(attempt => new A.VersionEnvironmentSelfTestAttempt(attempt.SourceRoot,
                (A.UpdateSourceRegistryEntryStatus)attempt.Status, attempt.CatalogIssue,
                attempt.PackageIssue, attempt.NewestVersion, attempt.IsVerified))],
            [.. value.Replicas.Select(ToNfc)],
            (A.UpdateSourceRegistryIssue)value.AuthorityIssue, value.AcceptedRegistryRevision);
    }

    private static S.FreshInstallationCandidateIdentity ToCore(A.FreshInstallationCandidateIdentity value)
    {
        return new(Limits.MaximumRegistryIdCharacters, value.RegistryId, value.RegistryRevision, value.RegistryDigest,
            value.CatalogSchemaVersion, value.CatalogLatestVersion, value.CatalogDigest, value.CatalogPath,
            value.SourceRoot, (S.FreshInstallationSourceStatus)value.SourceStatus, value.PackagePath, value.PackageSize,
            value.PackageSha256, value.ReleaseManifestSha256);
    }

    private static A.FreshInstallationCandidateIdentity ToNfc(S.FreshInstallationCandidateIdentity value)
    {
        return new(value.RegistryId, value.RegistryRevision, value.RegistryDigest,
            value.CatalogSchemaVersion, value.CatalogLatestVersion, value.CatalogDigest, value.CatalogPath,
            value.SourceRoot, (A.UpdateSourceRegistryEntryStatus)value.SourceStatus, value.PackagePath, value.PackageSize,
            value.PackageSha256, value.ReleaseManifestSha256);
    }

    internal S.FreshInstallationCandidate ToCore(A.FreshInstallationCandidate value)
    {
        return Pair(value, item => new S.FreshInstallationCandidate(ToCore(item.Identity), item.Package,
            new C.VerifiedUpdateCandidate(item.Package.Version, item.Package.Identity, item.Package.ReleaseNotes)));
    }

    internal A.FreshInstallationCandidate ToNfc(S.FreshInstallationCandidate value)
    {
        return Pair(value, item => new A.FreshInstallationCandidate(ToNfc(item.Identity), item.Package,
            new C.VerifiedUpdateCandidate(item.Package.Version, item.Package.Identity, item.Package.ReleaseNotes)));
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
        return new(MaximumSetupDescriptorBytes, value.LauncherVersion, value.SourceCommit,
            value.LauncherSize, value.LauncherSha256, value.DescriptorSize, value.DescriptorSha256, ToCore(value.Bootstrap));
    }

    internal static A.ManagedDistributionPayloadIdentity ToNfc(S.ManagedDistributionPayloadIdentity value)
    {
        return new(value.LauncherVersion, value.SourceCommit, value.LauncherSize, value.LauncherSha256,
            value.DescriptorSize, value.DescriptorSha256, ToNfc(value.Bootstrap));
    }

    internal static A.ManagedFirstInstallationProgress ToNfc(S.ManagedFirstInstallationProgress value)
    {
        return new((A.ManagedFirstInstallationProgressStage)value.Stage, value.CompletedWork, value.TotalWork);
    }

    internal static A.ManagedFirstInstallationMaterializationResult ToNfc(S.ManagedFirstInstallationMaterializationResult value)
    {
#pragma warning disable CA2000 // The returned result transfers promoted custody to the NFC caller.
        return new(value.Installation is { } installation
            ? new CoreExperienceDependencies.PromotedInstallation(installation) : null,
            (A.ManagedFirstInstallationMaterializationIssue)value.Issue);
#pragma warning restore CA2000
    }
}
