using System.Globalization;
using System.Text;
using NvtFwCombiner.Contracts.VersionManagement;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Integration;

namespace NvtFwCombiner.Application.VersionManagement;

/// <summary>Validates configured-folder catalog facts without filesystem or source-path authority.</summary>
public static class UpdateCatalogValidator
{
    /// <summary>The strict Catalog v1 schema version.</summary>
    public const int CurrentSchemaVersion = 1;
    /// <summary>The strict Catalog v2 schema version.</summary>
    public const int V2SchemaVersion = 2;
    /// <summary>The maximum number of catalog entries processed.</summary>
    public const int MaximumVersionCount = 128;
    /// <summary>The maximum UTF-8 release-note length per entry.</summary>
    public const int MaximumReleaseNotesBytes = 64 * 1024;
    /// <summary>The temporary maximum declared complete release-package length in bytes.</summary>
    public const long MaximumPackageBytes = 134_217_728;
    private const string Product = "NVT FW Combiner";
    private const string RuntimeIdentifier = "win-x64";

    /// <summary>Validates and snapshots an untrusted catalog document.</summary>
    /// <param name="document">The deserialized catalog document.</param>
    /// <returns>A fail-closed validation result.</returns>
    public static UpdateCatalogValidationResult Validate(UpdateCatalogDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return ValidateCore(
            document.SchemaVersion,
            CurrentSchemaVersion,
            document.Product,
            document.RuntimeIdentifier,
            document.Versions?.Select(static entry => entry is null
                ? null
                : new CatalogEntry(
                    entry.Version,
                    entry.PublishedAt,
                    entry.PackagePath,
                    entry.PackageSize,
                    entry.PackageSha256,
                    entry.ReleaseManifestSha256,
                    entry.ReleaseNotes,
                    UpdateNotificationPolicy.Notify)).ToArray());
    }

    /// <summary>Validates and snapshots an untrusted strict Catalog v2 document.</summary>
    public static UpdateCatalogValidationResult Validate(UpdateCatalogV2Document document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return ValidateCore(
            document.SchemaVersion,
            V2SchemaVersion,
            document.Product,
            document.RuntimeIdentifier,
            document.Versions?.Select(static entry => entry is null
                ? null
                : new CatalogEntry(
                    entry.Version,
                    entry.PublishedAt,
                    entry.PackagePath,
                    entry.PackageSize,
                    entry.PackageSha256,
                    entry.ReleaseManifestSha256,
                    entry.ReleaseNotes,
                    ParseNotificationPolicy(entry.NotificationPolicy))).ToArray());
    }

    private static UpdateCatalogValidationResult ValidateCore(
        int schemaVersion,
        int expectedSchemaVersion,
        string? product,
        string? runtimeIdentifier,
        IReadOnlyList<CatalogEntry?>? documentVersions)
    {
        var issues = new List<UpdateCatalogIssue>();
        if (schemaVersion != expectedSchemaVersion)
        {
            issues.Add(new(UpdateCatalogIssueCode.InvalidSchemaVersion));
        }
        if (!string.Equals(product, Product, StringComparison.Ordinal))
        {
            issues.Add(new(UpdateCatalogIssueCode.InvalidProduct));
        }
        if (!string.Equals(runtimeIdentifier, RuntimeIdentifier, StringComparison.Ordinal))
        {
            issues.Add(new(UpdateCatalogIssueCode.InvalidRuntimeIdentifier));
        }

        IReadOnlyList<CatalogEntry?> versions = documentVersions ?? [];
        if (versions.Count == 0)
        {
            issues.Add(new(UpdateCatalogIssueCode.EmptyVersions));
        }
        if (versions.Count > MaximumVersionCount)
        {
            issues.Add(new(UpdateCatalogIssueCode.TooManyVersions));
        }

        var admitted = new List<UpdateCatalogVersionSnapshot>(Math.Min(versions.Count, MaximumVersionCount));
        var seen = new HashSet<ManagedAppVersion>();
        foreach (CatalogEntry? entry in versions.Take(MaximumVersionCount))
        {
            if (entry is null)
            {
                issues.Add(new(UpdateCatalogIssueCode.InvalidVersion));
                continue;
            }
            string? versionText = entry.Version;
            if (!ManagedAppVersion.TryParse(versionText, out ManagedAppVersion version))
            {
                issues.Add(new(UpdateCatalogIssueCode.InvalidVersion, versionText));
                continue;
            }
            if (!seen.Add(version))
            {
                issues.Add(new(UpdateCatalogIssueCode.DuplicateVersion, versionText));
            }

            bool publishedValid = TryParseUtc(entry.PublishedAt, out DateTimeOffset publishedAt);
            if (!publishedValid)
            {
                issues.Add(new(UpdateCatalogIssueCode.InvalidPublishedAt, versionText));
            }

            bool pathValid = TryCreatePackagePath(entry.PackagePath, out UpdateCatalogPackagePath packagePath);
            if (!pathValid)
            {
                issues.Add(new(UpdateCatalogIssueCode.UnsafePackagePath, versionText));
            }

            bool sizeValid = entry.PackageSize is > 0 and <= MaximumPackageBytes;
            if (!sizeValid)
            {
                issues.Add(new(UpdateCatalogIssueCode.InvalidPackageSize, versionText));
            }

            bool packageHashValid = UpdateSourceRegistrySnapshot.IsLowerSha256(entry.PackageSha256);
            bool manifestHashValid = UpdateSourceRegistrySnapshot.IsLowerSha256(entry.ReleaseManifestSha256);
            if (!packageHashValid || !manifestHashValid)
            {
                issues.Add(new(UpdateCatalogIssueCode.InvalidSha256, versionText));
            }

            string? releaseNotes = entry.ReleaseNotes;
            bool releaseNotesPresent = releaseNotes is not null;
            bool releaseNotesValid = releaseNotesPresent &&
                                     Encoding.UTF8.GetByteCount(releaseNotes!) <= MaximumReleaseNotesBytes;
            if (!releaseNotesPresent)
            {
                issues.Add(new(UpdateCatalogIssueCode.MissingReleaseNotes, versionText));
            }
            else if (!releaseNotesValid)
            {
                issues.Add(new(UpdateCatalogIssueCode.ReleaseNotesTooLarge, versionText));
            }

            bool policyValid = entry.NotificationPolicy is not null;
            if (!policyValid)
            {
                issues.Add(new(UpdateCatalogIssueCode.InvalidNotificationPolicy, versionText));
            }

            if (publishedValid && pathValid && sizeValid && packageHashValid && manifestHashValid &&
                releaseNotesValid && policyValid)
            {
                admitted.Add(UpdateCatalogVersionSnapshot.Create(
                    VersionManagementCoreLimits.Value.MaximumPackageBytes,
                    VersionManagementCoreLimits.Value.MaximumReleaseNoteBytes,
                    version,
                    publishedAt,
                    packagePath,
                    entry.PackageSize,
                    entry.PackageSha256!,
                    entry.ReleaseManifestSha256!,
                    releaseNotes!,
                    entry.NotificationPolicy!.Value));
            }
        }

        return issues.Count > 0
            ? UpdateCatalogValidationResult.Failure(issues)
            : UpdateCatalogValidationResult.Success(
                UpdateCatalogSnapshot.Create(VersionManagementCoreLimits.Value, admitted));
    }

    private static UpdateNotificationPolicy? ParseNotificationPolicy(string? value)
    {
        return value switch
        {
            "manual-only" => UpdateNotificationPolicy.ManualOnly,
            "notify" => UpdateNotificationPolicy.Notify,
            _ => null,
        };
    }

    private sealed record CatalogEntry(
        string? Version,
        string? PublishedAt,
        string? PackagePath,
        long PackageSize,
        string? PackageSha256,
        string? ReleaseManifestSha256,
        string? ReleaseNotes,
        UpdateNotificationPolicy? NotificationPolicy);

    private static bool TryParseUtc(string? value, out DateTimeOffset publishedAt)
    {
        publishedAt = default;
        string[] canonicalUtcFormats =
        [
            "yyyy-MM-dd'T'HH:mm:ss'Z'",
            "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'",
        ];
        return value is not null &&
               DateTimeOffset.TryParseExact(
                   value,
                   canonicalUtcFormats,
                   CultureInfo.InvariantCulture,
                   DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                   out publishedAt) &&
               publishedAt.Offset == TimeSpan.Zero;
    }

    private static bool TryCreatePackagePath(string? value, out UpdateCatalogPackagePath path)
    {
        path = default;
        if (value is null ||
            value.Length < 5 ||
            !ManagedRelativePathRules.IsSafeFilePath(value) ||
            !value.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        path = new(value);
        return true;
    }
}
