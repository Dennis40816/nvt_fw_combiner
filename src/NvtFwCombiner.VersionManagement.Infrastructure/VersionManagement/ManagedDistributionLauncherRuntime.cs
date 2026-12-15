using Nvt.Core.Launcher.Repository;
using NvtFwCombiner.Application.VersionManagement;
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
    public async ValueTask<ManagedDistributionPayloadEntryAdmissionResult> AdmitEntryAsync(CancellationToken cancellationToken)
    {
        Nvt.Core.Launcher.Setup.ManagedDistributionPayloadEntryAdmissionResult result = await _source.AdmitEntryAsync(cancellationToken).ConfigureAwait(false);
        return new(ToNfc(result.LauncherVersion), result.Bootstrap is { } bootstrap ? ToNfc(bootstrap) : null, (ManagedDistributionPayloadIssue)result.Issue);
    }

    /// <inheritdoc />
    public async ValueTask<ManagedDistributionPayloadInspectionResult> InspectAsync(CancellationToken cancellationToken)
    {
        Nvt.Core.Launcher.Setup.ManagedDistributionPayloadInspectionResult result = await _source.InspectAsync(cancellationToken).ConfigureAwait(false);
        return new(result.Identity is { } identity ? ToNfc(identity) : null, (ManagedDistributionPayloadIssue)result.Issue);
    }

    /// <inheritdoc />
    public async ValueTask<ManagedDistributionPayloadCaptureResult> CaptureExactAsync(ManagedDistributionPayloadIdentity expected, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(expected);
        Nvt.Core.Launcher.Setup.ManagedDistributionPayloadCaptureResult result = await _source.CaptureExactAsync(ToCore(expected), cancellationToken).ConfigureAwait(false);
#pragma warning disable CA2000 // The result transfers captured custody to the NFC caller.
        return new(result.Capture is { } capture ? new CoreExperienceDependencies.PayloadCapture(capture) : null, (ManagedDistributionPayloadIssue)result.Issue);
#pragma warning restore CA2000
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
    private readonly Func<string, ManagedInstallationRootObservation> _observe;

    /// <summary>Creates the production bounded local filesystem probe.</summary>
    public FileSystemManagedInstallationRootProbe()
        : this(ObserveCore)
    {
    }

    internal FileSystemManagedInstallationRootProbe(
        Func<string, ManagedInstallationRootObservation> observe)
    {
        _observe = observe ?? throw new ArgumentNullException(nameof(observe));
    }

    /// <inheritdoc />
    public async ValueTask<ManagedInstallationRootObservation> ObserveAsync(
        string managedRoot,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Task<ManagedInstallationRootObservation> observation = Task.Factory.StartNew(
            () => _observe(managedRoot),
            CancellationToken.None,
            TaskCreationOptions.DenyChildAttach,
            TaskScheduler.Default);
        return await observation.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    private static ManagedInstallationRootObservation ObserveCore(string managedRoot)
    {
        ManagedInstallationRootStatus admission = AdmitRoot(managedRoot, out string root);
        if (admission != ManagedInstallationRootStatus.Absent)
        {
            return new(admission);
        }

        try
        {
            FileSystemEntryState marker = ObserveExactEntry(GetTransactionMarkerPath(root));
            FileSystemEntryState staging = ObserveExactEntry(GetStagingContainerPath(root));
            if (marker != FileSystemEntryState.Absent || staging != FileSystemEntryState.Absent)
            {
                return new(ManagedInstallationRootStatus.Residue);
            }

            FileSystemEntryState destination = ObserveExactEntry(root);
            return new(destination switch
            {
                FileSystemEntryState.Absent => ManagedInstallationRootStatus.Absent,
                FileSystemEntryState.Directory => ManagedInstallationRootStatus.Present,
                FileSystemEntryState.File or FileSystemEntryState.Unsafe =>
                    ManagedInstallationRootStatus.InvalidDestination,
                _ => throw new InvalidOperationException("Undefined filesystem entry state."),
            });
        }
        catch (UnauthorizedAccessException)
        {
            return new(ManagedInstallationRootStatus.PermissionDenied);
        }
        catch (Exception exception) when (exception is IOException or NotSupportedException)
        {
            return new(ManagedInstallationRootStatus.Unavailable);
        }
    }

    internal static string GetTransactionMarkerPath(string managedRoot)
    {
        return NormalizeRoot(managedRoot) + TransactionMarkerSuffix;
    }

    internal static string GetStagingContainerPath(string managedRoot)
    {
        return NormalizeRoot(managedRoot) + StagingContainerSuffix;
    }

    internal static ManagedInstallationRootStatus AdmitRoot(
        string? value,
        out string normalized)
    {
        normalized = string.Empty;
        if (!RepositoryPathSafety.TryNormalizeExactAbsolutePath(value, out string root))
        {
            return ManagedInstallationRootStatus.InvalidDestination;
        }

        try
        {
            string? driveRoot = Path.GetPathRoot(root);
            if (string.IsNullOrWhiteSpace(driveRoot) ||
                ManagedPathSafety.PathComparer.Equals(NormalizeRoot(driveRoot), NormalizeRoot(root)) ||
                new DriveInfo(driveRoot).DriveType != DriveType.Fixed)
            {
                return ManagedInstallationRootStatus.InvalidDestination;
            }

            string? existing = root;
            while (existing is not null && !EntryExists(existing))
            {
                existing = Path.GetDirectoryName(existing);
            }
            if (existing is null ||
                (File.GetAttributes(existing) & FileAttributes.Directory) == 0 ||
                RepositoryPathSafety.HasReparseComponent(existing))
            {
                return ManagedInstallationRootStatus.InvalidDestination;
            }

            normalized = NormalizeRoot(root);
            return ManagedInstallationRootStatus.Absent;
        }
        catch (UnauthorizedAccessException)
        {
            return ManagedInstallationRootStatus.PermissionDenied;
        }
        catch (IOException)
        {
            return ManagedInstallationRootStatus.Unavailable;
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
        {
            return ManagedInstallationRootStatus.InvalidDestination;
        }
    }

    private static bool EntryExists(string path)
    {
        try
        {
            _ = File.GetAttributes(path);
            return true;
        }
        catch (FileNotFoundException)
        {
            return false;
        }
        catch (DirectoryNotFoundException)
        {
            return false;
        }
    }

    private static FileSystemEntryState ObserveExactEntry(string path)
    {
        try
        {
            FileAttributes attributes = File.GetAttributes(path);
            return (attributes & FileAttributes.ReparsePoint) != 0
                ? FileSystemEntryState.Unsafe
                : (attributes & FileAttributes.Directory) != 0
                    ? FileSystemEntryState.Directory
                    : FileSystemEntryState.File;
        }
        catch (FileNotFoundException)
        {
            return FileSystemEntryState.Absent;
        }
        catch (DirectoryNotFoundException)
        {
            return FileSystemEntryState.Absent;
        }
    }

    private static string NormalizeRoot(string managedRoot)
    {
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(managedRoot));
    }

    private enum FileSystemEntryState
    {
        Absent,
        File,
        Directory,
        Unsafe,
    }
}
