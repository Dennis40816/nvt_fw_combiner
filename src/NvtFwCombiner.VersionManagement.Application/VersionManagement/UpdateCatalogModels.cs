using Nvt.Core.Launcher.Integration;

namespace NvtFwCombiner.Application.VersionManagement;

/// <summary>Stable configured-folder catalog validation issue.</summary>
public enum UpdateCatalogIssueCode
{
    /// <summary>The catalog schema version is unsupported.</summary>
    InvalidSchemaVersion,
    /// <summary>The catalog names another product.</summary>
    InvalidProduct,
    /// <summary>The catalog targets another runtime.</summary>
    InvalidRuntimeIdentifier,
    /// <summary>The catalog contains no versions.</summary>
    EmptyVersions,
    /// <summary>The catalog exceeds the bounded entry count.</summary>
    TooManyVersions,
    /// <summary>An entry has a non-canonical version.</summary>
    InvalidVersion,
    /// <summary>The same version appears more than once.</summary>
    DuplicateVersion,
    /// <summary>An entry has an invalid UTC publication timestamp.</summary>
    InvalidPublishedAt,
    /// <summary>An entry has an unsafe or non-canonical relative package path.</summary>
    UnsafePackagePath,
    /// <summary>An entry has an invalid or excessive package size.</summary>
    InvalidPackageSize,
    /// <summary>An entry has a non-canonical SHA-256 digest.</summary>
    InvalidSha256,
    /// <summary>An entry exceeds the bounded release-note size.</summary>
    ReleaseNotesTooLarge,
    /// <summary>An entry omits the required release notes field.</summary>
    MissingReleaseNotes,
    /// <summary>A Catalog v2 entry has a missing or non-canonical notification policy.</summary>
    InvalidNotificationPolicy,
}

/// <summary>One stable catalog issue with an optional entry identity.</summary>
public sealed record UpdateCatalogIssue(UpdateCatalogIssueCode Code, string? Version = null);

/// <summary>Fail-closed validation result: a snapshot or issues, never both.</summary>
public sealed class UpdateCatalogValidationResult
{
    private UpdateCatalogValidationResult(
        UpdateCatalogSnapshot? snapshot,
        IReadOnlyList<UpdateCatalogIssue> issues)
    {
        Snapshot = snapshot;
        Issues = issues;
    }

    /// <summary>Gets whether validation admitted the complete catalog.</summary>
    public bool IsValid => Snapshot is not null;

    /// <summary>Gets the immutable catalog when validation succeeds.</summary>
    public UpdateCatalogSnapshot? Snapshot { get; }

    /// <summary>Gets stable issues when validation fails.</summary>
    public IReadOnlyList<UpdateCatalogIssue> Issues { get; }

    internal static UpdateCatalogValidationResult Success(UpdateCatalogSnapshot snapshot)
    {
        return new(snapshot, []);
    }

    internal static UpdateCatalogValidationResult Failure(IReadOnlyList<UpdateCatalogIssue> issues)
    {
        return new(null, issues);
    }
}
