// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.VersionManagement;
using A = NvtFwCombiner.Application.VersionManagement;
using C = Nvt.Core.Launcher.Contracts;
using I = Nvt.Core.Launcher.Integration;
using R = Nvt.Core.Launcher.Recovery;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>NFC product composition values and the remaining package and setup wire translations.</summary>
internal static class CoreExperienceTranslation
{
    /// <summary>Only admitted launcher executable path.</summary>
    internal const string LauncherExecutablePath = "launcher/NvtFwCombiner.Launcher.exe";

    internal static I.VersionManagementLimits Limits => A.VersionManagementCoreLimits.Value;

    internal static C.ProductDescriptor Product { get; } = new(
        "NVT FW Combiner", "win-x64", A.VersionManagementCoreLimits.ProductionRegistryId,
        "NvtFwCombiner.exe", LauncherExecutablePath,
        ManagedInstallationFileNames.BootstrapFileName,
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
