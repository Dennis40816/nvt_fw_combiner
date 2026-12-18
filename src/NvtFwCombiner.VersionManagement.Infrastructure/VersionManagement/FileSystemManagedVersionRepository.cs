using NvtFwCombiner.Application.VersionManagement;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Adapts the Core managed-version repository to NFC's version-management types.</summary>
public sealed class FileSystemManagedVersionRepository : IManagedVersionRepository
{
    internal const string VersionsDirectoryName = "versions";
    internal const string AdmissionFileName = ".managed-admission.v1.json";
    internal const int MaximumArchiveEntries = 4096;
    internal const long MaximumExpandedBytes = 512L * 1024 * 1024;
    internal const int MaximumManifestBytes = 1024 * 1024;
    internal const int MaximumAdmissionBytes = 4096;
    internal const int MaximumInstalledDirectories = MaximumArchiveEntries;

    private readonly CoreExperienceTranslation _translation = new();
    private readonly Nvt.Core.Launcher.Repository.FileSystemManagedVersionRepository _core;

    /// <summary>Creates the production repository with the owner-approved 512 MiB expanded-byte ceiling.</summary>
    public FileSystemManagedVersionRepository()
        : this(MaximumExpandedBytes)
    {
    }

    internal FileSystemManagedVersionRepository(long maximumExpandedBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumExpandedBytes);
        _core = new(CoreExperienceTranslation.Product, new CoreExperienceDependencies.PackagePolicy(),
            CoreExperienceTranslation.PackageLimits with { MaximumExpandedBytes = maximumExpandedBytes },
            new CoreExperienceDependencies.AdmissionCodec(_translation));
    }

    /// <inheritdoc />
    public async ValueTask<ManagedExecutableLaunchLeaseResult> AcquireApplicationLaunchLeaseAsync(
        string managedRoot,
        ManagedVersionAdmission admission,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(admission);
        return CoreExperienceTranslation.ToNfc(await _core.AcquireApplicationLaunchLeaseAsync(
            managedRoot, _translation.ToCore(admission), cancellationToken).ConfigureAwait(false));
    }

    /// <inheritdoc />
    public async ValueTask<ManagedPackageVerificationResult> VerifyPackageAsync(
        string sourceRoot,
        UpdateCatalogVersionSnapshot package,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(package);
        return _translation.ToNfc(await _core.VerifyPackageAsync(
            sourceRoot, _translation.ToCore(package), cancellationToken).ConfigureAwait(false));
    }

    /// <inheritdoc />
    public async ValueTask<ManagedVersionInstallResult> InstallAsync(
        string managedRoot,
        string sourceRoot,
        UpdateCatalogVersionSnapshot package,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(package);
        return _translation.ToNfc(await _core.InstallAsync(
            managedRoot, sourceRoot, _translation.ToCore(package), cancellationToken).ConfigureAwait(false));
    }

    /// <inheritdoc />
    public async ValueTask<ManagedVersionInventoryReadResult> InventoryAsync(
        string managedRoot,
        IReadOnlyList<ManagedVersionAdmission> admissions,
        ManagedAppVersion? activeVersion,
        ManagedAppVersion? lastKnownGoodVersion,
        ManagedAppVersion? failedActivationVersion,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(admissions);
        return _translation.ToNfc(await _core.InventoryAsync(
            managedRoot, [.. admissions.Select(_translation.ToCore)],
            CoreExperienceTranslation.ToCore(activeVersion), CoreExperienceTranslation.ToCore(lastKnownGoodVersion),
            CoreExperienceTranslation.ToCore(failedActivationVersion), cancellationToken).ConfigureAwait(false));
    }

    /// <inheritdoc />
    public async ValueTask<ManagedVersionDeleteIssue> DeleteAsync(
        string managedRoot,
        ManagedVersionAdmission admission,
        ManagedAppVersion? activeVersion,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(admission);
        return (ManagedVersionDeleteIssue)await _core.DeleteAsync(
            managedRoot, _translation.ToCore(admission), CoreExperienceTranslation.ToCore(activeVersion),
            cancellationToken).ConfigureAwait(false);
    }
}

internal sealed record ManagedVersionAdmissionFileDocument(
    string Version,
    string AdmissionIdentity,
    string ReleaseManifestSha256);
