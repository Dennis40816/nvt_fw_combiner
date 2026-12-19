using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Setup;
using CoreSource = Nvt.Core.Launcher.Recovery.EmbeddedManagedDistributionPayloadSource;
using static NvtFwCombiner.Infrastructure.VersionManagement.CoreExperienceTranslation;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Admits NFC's strict descriptor and delegates payload custody and copying to Core.</summary>
public sealed class EmbeddedManagedDistributionPayloadSource : IManagedDistributionPayloadSource
{
    private readonly CoreSource _source;

    /// <summary>Creates a source over exact, independently reopenable embedded resources.</summary>
    public EmbeddedManagedDistributionPayloadSource(string launcherPath, Func<Stream?> openDescriptor, Func<Stream?> openBootstrap)
    {
        _source = new(launcherPath, openDescriptor, openBootstrap, Product,
            new CoreExperienceDependencies.SetupDescriptorReader(), MaximumSetupDescriptorBytes,
            ManagedImmutableBootstrapIdentity.MaximumExecutableBytes);
    }

    /// <summary>Creates a compatibility source over already captured test resources.</summary>
    internal EmbeddedManagedDistributionPayloadSource(string launcherPath, ReadOnlyMemory<byte>? descriptorBytes, ReadOnlyMemory<byte>? bootstrapBytes)
        : this(launcherPath, CreateMemoryFactory(descriptorBytes), CreateMemoryFactory(bootstrapBytes))
    {
    }

    /// <inheritdoc />
    public ValueTask<ManagedDistributionPayloadEntryAdmissionResult> AdmitEntryAsync(CancellationToken cancellationToken)
    {
        return _source.AdmitEntryAsync(cancellationToken);
    }

    /// <inheritdoc />
    public ValueTask<ManagedDistributionPayloadInspectionResult> InspectAsync(CancellationToken cancellationToken)
    {
        return _source.InspectAsync(cancellationToken);
    }

    /// <inheritdoc />
    public ValueTask<ManagedDistributionPayloadCaptureResult> CaptureExactAsync(ManagedDistributionPayloadIdentity expected, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(expected);
        return _source.CaptureExactAsync(expected, cancellationToken);
    }

    private static Func<Stream?> CreateMemoryFactory(ReadOnlyMemory<byte>? bytes)
    {
        byte[]? captured = bytes?.ToArray();
        return () => captured is null ? null : new MemoryStream(captured, writable: false);
    }
}

/// <summary>Performs one bounded, local-only observation of a managed installation root.</summary>
public sealed class FileSystemManagedInstallationRootProbe : IManagedInstallationRootProbe
{
    internal const string TransactionMarkerSuffix = ".managed-setup-transaction.v1.json";
    internal const string StagingContainerSuffix = ".managed-setup-staging";
    private readonly Nvt.Core.Launcher.Recovery.FileSystemManagedInstallationRootProbe _probe = new();

    /// <inheritdoc />
    public ValueTask<ManagedInstallationRootObservation> ObserveAsync(
        string managedRoot,
        CancellationToken cancellationToken)
    {
        return _probe.ObserveAsync(managedRoot, cancellationToken);
    }

    internal static string GetTransactionMarkerPath(string managedRoot)
    {
        return NormalizeRoot(managedRoot) + TransactionMarkerSuffix;
    }

    internal static string GetStagingContainerPath(string managedRoot)
    {
        return NormalizeRoot(managedRoot) + StagingContainerSuffix;
    }

    private static string NormalizeRoot(string managedRoot)
    {
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(managedRoot));
    }

}
