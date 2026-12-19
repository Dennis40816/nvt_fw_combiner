// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Runtime.CompilerServices;
using A = NvtFwCombiner.Application.VersionManagement;
using C = Nvt.Core.Launcher.Contracts;
using I = Nvt.Core.Launcher.Integration;
using R = Nvt.Core.Launcher.Recovery;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>One translation boundary, retaining identity for immutable values returned to their original owner.</summary>
internal sealed class CoreExperienceTranslation
{
    // ConditionalWeakTable protects concurrent translations; entries live only as long as either value is in use.
    private readonly ConditionalWeakTable<object, object> _pairs = [];

    /// <summary>Only admitted launcher executable path.</summary>
    internal const string LauncherExecutablePath = "launcher/NvtFwCombiner.Launcher.exe";

    internal static I.VersionManagementLimits Limits => A.VersionManagementCoreLimits.Value;

    internal static C.ProductDescriptor Product { get; } = new(
        "NVT FW Combiner", "win-x64", A.UpdateSourceRegistrySnapshot.ProductionRegistryId,
        "NvtFwCombiner.exe", LauncherExecutablePath,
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
        C.ManagedImmutableBootstrapIdentity.MaximumExecutableBytes,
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

    internal static A.VersionManagementSnapshot ToNfc(I.VersionManagementSnapshot value)
    {
        return new(value.State, value.Inventory, value.Catalog, value.VerifiedCandidate,
            (A.VersionSourceStatus)value.SourceStatus, value.CatalogIssue,
            value.Generation, value.ShouldPromptForUpdate, value.StateIssue,
            value.InventoryIssue, (A.VersionRegistryStatus)value.RegistryStatus,
            (A.UpdateSourceRegistryIssue)value.RegistryIssue);
    }

    internal static A.VersionInstallOperationResult ToNfc(I.VersionInstallOperationResult value)
    {
        return new(value.Install, ToNfc(value.Snapshot));
    }

    internal static A.VersionDeleteOperationResult ToNfc(I.VersionDeleteOperationResult value)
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
}
