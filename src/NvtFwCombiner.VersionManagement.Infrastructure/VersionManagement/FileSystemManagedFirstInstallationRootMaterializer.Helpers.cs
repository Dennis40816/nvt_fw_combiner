using NvtFwCombiner.Application.VersionManagement;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

public sealed partial class FileSystemManagedFirstInstallationRootMaterializer
{
    internal static WindowsStableTreeLimits CreateSetupTreeLimits(
        string root,
        ManagedDistributionPayloadIdentity payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        return CreateSetupTreeLimits(
            root,
            payload.LauncherSize,
            payload.Bootstrap.Length);
    }

    internal static WindowsStableTreeLimits CreateSetupTreeLimits(
        string root,
        ManagedSetupRecoveryPayloadIdentity payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        return CreateSetupTreeLimits(
            root,
            payload.LauncherSize,
            payload.BootstrapSize);
    }

    private static WindowsStableTreeLimits CreateSetupTreeLimits(
        string root,
        long launcherSize,
        long bootstrapSize)
    {
        long seedBytes = new FileInfo(Path.Combine(root, SeedFileName)).Length;
        return new WindowsStableTreeLimits(
            checked(FileSystemManagedVersionRepository.MaximumInstalledFiles + 3),
            checked(FileSystemManagedVersionRepository.MaximumInstalledDirectories + 2),
            checked(
                FileSystemManagedVersionRepository.MaximumInstalledBytes +
                launcherSize +
                bootstrapSize +
                seedBytes));
    }

}
