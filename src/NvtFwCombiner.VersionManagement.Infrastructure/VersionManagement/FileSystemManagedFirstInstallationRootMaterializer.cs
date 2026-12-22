using Nvt.Core.Launcher.Setup;
using Nvt.Core.Launcher.Activation;
using CoreMaterializer = Nvt.Core.Launcher.Recovery.FileSystemManagedFirstInstallationRootMaterializer;
using static NvtFwCombiner.Infrastructure.VersionManagement.CoreExperienceTranslation;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Delegates fresh-root transactions to Core with NFC's strict codecs and layout.</summary>
public sealed class FileSystemManagedFirstInstallationRootMaterializer : IManagedFirstInstallationRootMaterializer
{
    /// <summary>The immutable user-facing distribution Launcher in the managed root.</summary>
    public const string DistributionLauncherFileName = "NvtFwCombiner.DistributionLauncher.exe";
    /// <summary>The immutable Root Bootstrap in the managed root.</summary>
    public const string BootstrapFileName = "NvtFwCombiner.Bootstrap.exe";
    /// <summary>The unbound canonical seed imported only by Root Bootstrap.</summary>
    public const string SeedFileName = "version-manager.seed.v1.json";

    private readonly CoreMaterializer _materializer;

    /// <summary>Creates the Core materializer with NFC's existing product policy and wire codecs.</summary>
    public FileSystemManagedFirstInstallationRootMaterializer()
    {
        _materializer = new(CoreExperienceDependencies.CreateVersionRepository(PackageLimits),
            SetupLayout, CoreExperienceDependencies.CreateSeedStore, new CoreExperienceDependencies.SetupMarkerCodec(),
            ManagedSetupTransactionCodec.MaximumDocumentBytes, MaximumSetupDescriptorBytes,
            Nvt.Core.Launcher.Contracts.ManagedImmutableBootstrapIdentity.MaximumExecutableBytes);
    }

    /// <inheritdoc />
    public ValueTask<ManagedFirstInstallationMaterializationIssue> AdmitDestinationAsync(
        string managedRoot, CancellationToken cancellationToken)
    {
        return _materializer.AdmitDestinationAsync(managedRoot, cancellationToken);
    }

    /// <inheritdoc />
    public ValueTask<ManagedFirstInstallationMaterializationResult> MaterializeAsync(
        string managedRoot, string statePathIdentity, IManagedDistributionPayloadCapture payload,
        FreshInstallationCandidate candidate, VersionManagerState seed, CancellationToken cancellationToken)
    {
        return MaterializeAsync(managedRoot, statePathIdentity, payload, candidate, seed, null, cancellationToken);
    }

    /// <inheritdoc />
    public ValueTask<ManagedFirstInstallationMaterializationResult> MaterializeAsync(
        string managedRoot, string statePathIdentity, IManagedDistributionPayloadCapture payload,
        FreshInstallationCandidate candidate, VersionManagerState seed,
        IProgress<ManagedFirstInstallationProgress>? progress, CancellationToken cancellationToken)
    {
        return _materializer.MaterializeAsync(managedRoot, statePathIdentity,
            payload, candidate, seed, progress, cancellationToken);
    }
}
