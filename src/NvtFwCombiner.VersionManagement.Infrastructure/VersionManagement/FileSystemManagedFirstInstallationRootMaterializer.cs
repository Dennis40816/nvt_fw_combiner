using NvtFwCombiner.Application.VersionManagement;
using CoreMaterializer = Nvt.Core.Launcher.Recovery.FileSystemManagedFirstInstallationRootMaterializer;
using static NvtFwCombiner.Infrastructure.VersionManagement.CoreExperienceTranslation;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Delegates fresh-root transactions to Core with NFC's strict codecs and layout.</summary>
public sealed partial class FileSystemManagedFirstInstallationRootMaterializer : IManagedFirstInstallationRootMaterializer
{
    /// <summary>The immutable user-facing distribution Launcher in the managed root.</summary>
    public const string DistributionLauncherFileName = "NvtFwCombiner.DistributionLauncher.exe";
    /// <summary>The immutable Root Bootstrap in the managed root.</summary>
    public const string BootstrapFileName = "NvtFwCombiner.Bootstrap.exe";
    /// <summary>The unbound canonical seed imported only by Root Bootstrap.</summary>
    public const string SeedFileName = "version-manager.seed.v1.json";

    private readonly CoreExperienceTranslation _translation = new();
    private readonly CoreMaterializer _materializer;

    /// <summary>Creates the Core materializer with NFC's existing product policy and wire codecs.</summary>
    public FileSystemManagedFirstInstallationRootMaterializer()
    {
        _materializer = new(new Nvt.Core.Launcher.Repository.FileSystemManagedVersionRepository(
            Product, new CoreExperienceDependencies.PackagePolicy(), PackageLimits,
            new CoreExperienceDependencies.AdmissionCodec(_translation)),
            SetupLayout, CoreExperienceDependencies.CreateSeedStore, new CoreExperienceDependencies.SetupMarkerCodec(),
            ManagedSetupTransactionCodec.MaximumDocumentBytes, MaximumSetupDescriptorBytes,
            ManagedImmutableBootstrapIdentity.MaximumExecutableBytes);
    }

    /// <inheritdoc />
    public async ValueTask<ManagedFirstInstallationMaterializationIssue> AdmitDestinationAsync(
        string managedRoot, CancellationToken cancellationToken)
    {
        return (ManagedFirstInstallationMaterializationIssue)await _materializer.AdmitDestinationAsync(
            managedRoot, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public ValueTask<ManagedFirstInstallationMaterializationResult> MaterializeAsync(
        string managedRoot, string statePathIdentity, IManagedDistributionPayloadCapture payload,
        FreshInstallationCandidate candidate, VersionManagerState seed, CancellationToken cancellationToken)
    {
        return MaterializeAsync(managedRoot, statePathIdentity, payload, candidate, seed, null, cancellationToken);
    }

    /// <inheritdoc />
    public async ValueTask<ManagedFirstInstallationMaterializationResult> MaterializeAsync(
        string managedRoot, string statePathIdentity, IManagedDistributionPayloadCapture payload,
        FreshInstallationCandidate candidate, VersionManagerState seed,
        IProgress<ManagedFirstInstallationProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (payload is not CoreExperienceDependencies.PayloadCapture capture)
        {
            return new(null, ManagedFirstInstallationMaterializationIssue.SourceChanged);
        }
        return _translation.ToNfc(await _materializer.MaterializeAsync(managedRoot, statePathIdentity,
            capture.Source, _translation.ToCore(candidate), _translation.ToCore(seed),
            progress is null ? null : new CoreExperienceDependencies.SetupProgress(progress), cancellationToken).ConfigureAwait(false));
    }
}
