using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using NvtFwCombiner.Application.VersionManagement;
using Nvt.Core.Launcher.Contracts;
using ManagedAppVersion = Nvt.Core.Launcher.Contracts.ManagedAppVersion;

namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>
/// Product admission of one release manifest. Core owns archive, content and installed-tree verification.
/// </summary>
internal static class ManagedPackageVerifier
{
    private static readonly JsonSerializerOptions ManifestJsonOptions = new(JsonSerializerDefaults.Web)
    {
        MaxDepth = 32,
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };
    private static readonly VersionManagementJsonContext ManifestJsonContext = new(ManifestJsonOptions);

    internal static bool TryReadCanonicalManifest(
        byte[] manifestBytes,
        ManagedAppVersion version,
        IEnumerable<string>? archivePaths,
        [NotNullWhen(true)] out ReleaseManifestDocument? manifest)
    {
        manifest = null;
        ReleaseManifestDocument? parsed;
        try
        {
            using JsonDocument manifestJson = EmbeddedVersionManagementSchema.ParseStrict(
                manifestBytes,
                maximumDepth: 32);
            if (!ReleaseManifestSchema.IsValid(manifestJson.RootElement))
            {
                return false;
            }
            parsed = JsonSerializer.Deserialize(
                manifestBytes,
                ManifestJsonContext.ReleaseManifestDocument);
        }
        catch (JsonException)
        {
            return false;
        }
        if (parsed?.Files is null)
        {
            return false;
        }
        IEnumerable<string> expectedPaths = archivePaths ?? parsed.Files
            .Select(static file => file.Path)
            .Append("RELEASE-MANIFEST.json")
            .Append("SHA256SUMS.txt");
        if (!ValidateManifest(parsed, version, expectedPaths))
        {
            return false;
        }
        manifest = parsed;
        return true;
    }

    private static bool ValidateManifest(
        ReleaseManifestDocument manifest,
        ManagedAppVersion version,
        IEnumerable<string> archivePaths)
    {
        if (manifest.SchemaVersion is not ("1.1" or "1.2") ||
            !string.Equals(manifest.Product, "NVT FW Combiner", StringComparison.Ordinal) ||
            !string.Equals(manifest.Version, version.ToString(), StringComparison.Ordinal) ||
            !string.Equals(manifest.SourceTag, $"v{version}", StringComparison.Ordinal) ||
            !string.Equals(manifest.RuntimeIdentifier, "win-x64", StringComparison.Ordinal) ||
            !IsAcceptedLicense(manifest.LicenseSpdx) ||
            !ManagedDistributionPayloadIdentity.IsLowerHex(manifest.SourceCommit, 40) ||
            !ManagedDistributionPayloadIdentity.IsLowerHex(manifest.ProcessorBundleSha256, 64) ||
            !ManagedDistributionPayloadIdentity.IsLowerHex(manifest.EmbeddedProfileCatalogSha256, 64) ||
            !ManagedDistributionPayloadIdentity.IsLowerHex(manifest.EmbeddedSchemaBundleSha256, 64) ||
            manifest.WorkerProtocolVersions is null ||
            manifest.WorkerProtocolVersions.Count == 0 ||
            manifest.Files is null ||
            !IsSafeFileName(manifest.SbomAsset) ||
            !IsSafeFileName(manifest.ProvenanceAsset))
        {
            return false;
        }

        if (!ValidateLauncherContract(manifest))
        {
            return false;
        }

        var declared = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (ReleaseManifestFileDocument file in manifest.Files)
        {
            if (!ManagedPathSafety.IsSafeRelativePayloadPath(file.Path) ||
                file.Path.Equals(FileSystemManagedVersionRepository.AdmissionFileName, StringComparison.OrdinalIgnoreCase) ||
                file.Size <= 0 ||
                !ManagedDistributionPayloadIdentity.IsLowerHex(file.Sha256, 64) ||
                !declared.Add(file.Path))
            {
                return false;
            }
        }
        var expectedArchive = new HashSet<string>(declared, StringComparer.OrdinalIgnoreCase)
        {
            "RELEASE-MANIFEST.json",
            "SHA256SUMS.txt",
        };
        return expectedArchive.SetEquals(archivePaths);
    }

    /// <summary>
    /// Accepts the two exact release licenses. Releases declare MIT until the license switch.
    /// Installed verifiers also accept the later proprietary license.
    /// </summary>
    internal static bool IsAcceptedLicense(string? licenseSpdx)
    {
        return licenseSpdx is "MIT" or "LicenseRef-Proprietary";
    }

    private static bool ValidateLauncherContract(ReleaseManifestDocument manifest)
    {
        if (string.Equals(manifest.SchemaVersion, "1.1", StringComparison.Ordinal))
        {
            return manifest.VersionManagementProtocolVersion is null && manifest.Launcher is null;
        }

        LauncherReleaseIdentityDocument? launcher = manifest.Launcher;
        if (manifest.VersionManagementProtocolVersion != ManagedLauncherIdentity.SupportedProtocolVersion ||
            launcher?.ProtocolVersion != ManagedLauncherIdentity.SupportedProtocolVersion ||
            !ManagedAppVersion.TryParse(launcher.LauncherVersion, out _) ||
            !string.Equals(
                launcher.ExecutableRelativePath,
                CoreExperienceTranslation.LauncherExecutablePath,
                StringComparison.Ordinal) ||
            launcher.Size is null or <= 0 or > Nvt.Core.Launcher.Contracts.ManagedImmutableBootstrapIdentity.MaximumExecutableBytes ||
            !ManagedDistributionPayloadIdentity.IsLowerHex(launcher.Sha256, 64))
        {
            return false;
        }

        ReleaseManifestFileDocument[] launcherFiles =
        [.. manifest.Files!.Where(file => string.Equals(file.Role, "launcher", StringComparison.Ordinal))];
        return launcherFiles is
        [
        { Path: CoreExperienceTranslation.LauncherExecutablePath } file,
        ] &&
        file.Size == launcher.Size &&
        string.Equals(file.Sha256, launcher.Sha256, StringComparison.Ordinal);
    }

    private static bool IsSafeFileName(string? value)
    {
        return !string.IsNullOrWhiteSpace(value) &&
               value.Length <= 200 &&
               !value.Contains('/') &&
               !value.Contains('\\');
    }
}


internal sealed partial record ReleaseManifestDocument(
    string? SchemaVersion,
    string? Product,
    string? Version,
    string? SourceCommit,
    string? SourceTag,
    string? RuntimeIdentifier,
    string? LicenseSpdx,
    IReadOnlyList<string>? WorkerProtocolVersions,
    IReadOnlyList<string>? ApprovedProcessorIds,
    string? ProcessorBundleSha256,
    string? EmbeddedProfileCatalogSha256,
    string? EmbeddedSchemaBundleSha256,
    IReadOnlyList<ReleaseManifestFileDocument>? Files,
    string? SbomAsset,
    string? ProvenanceAsset,
    int? VersionManagementProtocolVersion = null,
    LauncherReleaseIdentityDocument? Launcher = null);

internal sealed record LauncherReleaseIdentityDocument(
    string? LauncherVersion,
    int? ProtocolVersion,
    string? ExecutableRelativePath,
    long? Size,
    string? Sha256);

internal sealed record ReleaseManifestFileDocument(
    string Path,
    long Size,
    string Sha256,
    string Role,
    string? SigningIdentity = null);
