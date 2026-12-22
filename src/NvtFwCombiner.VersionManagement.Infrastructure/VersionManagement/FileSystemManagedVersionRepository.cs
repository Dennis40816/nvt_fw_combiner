using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Supplies this product's package policy, limits, and admission codec to the Core managed-version repository.</summary>
public sealed class FileSystemManagedVersionRepository : IManagedVersionRepository
{
    internal const string VersionsDirectoryName = "versions";
    internal const string AdmissionFileName = ".managed-admission.v1.json";
    internal const int MaximumArchiveEntries = 4096;
    internal const long MaximumExpandedBytes = 512L * 1024 * 1024;
    internal const int MaximumManifestBytes = 1024 * 1024;
    internal const int MaximumAdmissionBytes = 4096;
    internal const int MaximumInstalledDirectories = MaximumArchiveEntries;

    private readonly Nvt.Core.Launcher.Repository.FileSystemManagedVersionRepository _core;

    /// <summary>Creates the production repository with the owner-approved 512 MiB expanded-byte ceiling.</summary>
    public FileSystemManagedVersionRepository()
        : this(MaximumExpandedBytes)
    {
    }

    internal FileSystemManagedVersionRepository(long maximumExpandedBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumExpandedBytes);
        _core = CoreExperienceDependencies.CreateVersionRepository(
            CoreExperienceTranslation.PackageLimits with { MaximumExpandedBytes = maximumExpandedBytes });
    }

    /// <inheritdoc />
    public ValueTask<ManagedExecutableLaunchLeaseResult> AcquireApplicationLaunchLeaseAsync(
        string managedRoot,
        ManagedVersionAdmission admission,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(admission);
        return _core.AcquireApplicationLaunchLeaseAsync(managedRoot, admission, cancellationToken);
    }

    /// <inheritdoc />
    public ValueTask<ManagedPackageVerificationResult> VerifyPackageAsync(
        string sourceRoot,
        UpdateCatalogVersionSnapshot package,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(package);
        return _core.VerifyPackageAsync(sourceRoot, package, cancellationToken);
    }

    /// <inheritdoc />
    public ValueTask<ManagedVersionInstallResult> InstallAsync(
        string managedRoot,
        string sourceRoot,
        UpdateCatalogVersionSnapshot package,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(package);
        return _core.InstallAsync(managedRoot, sourceRoot, package, cancellationToken);
    }

    /// <inheritdoc />
    public ValueTask<ManagedVersionInventoryReadResult> InventoryAsync(
        string managedRoot,
        IReadOnlyList<ManagedVersionAdmission> admissions,
        ManagedAppVersion? activeVersion,
        ManagedAppVersion? lastKnownGoodVersion,
        ManagedAppVersion? failedActivationVersion,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(admissions);
        return _core.InventoryAsync(
            managedRoot, [.. admissions], activeVersion, lastKnownGoodVersion, failedActivationVersion, cancellationToken);
    }

    /// <inheritdoc />
    public ValueTask<ManagedVersionDeleteIssue> DeleteAsync(
        string managedRoot,
        ManagedVersionAdmission admission,
        ManagedAppVersion? activeVersion,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(admission);
        return _core.DeleteAsync(managedRoot, admission, activeVersion, cancellationToken);
    }
}

internal sealed record ManagedVersionAdmissionFileDocument(
    string Version,
    string AdmissionIdentity,
    string ReleaseManifestSha256);
