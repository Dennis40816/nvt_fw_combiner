namespace NvtFwCombiner.Application.Authoring;

/// <summary>Terminal file outcomes; none grants firmware execution or publication authority.</summary>
public enum SavedRuleFileStatus
{
    /// <summary>The operation completed.</summary>
    Success,
    /// <summary>Syntax or declared values were refused.</summary>
    InvalidDocument,
    /// <summary>A legacy saved composition rule must be rebuilt.</summary>
    RebuildRequired,
    /// <summary>The document requires a newer reader.</summary>
    NewerSchemaVersion,
    /// <summary>The requested file does not exist.</summary>
    NotFound,
    /// <summary>The parent directory does not exist.</summary>
    DirectoryMissing,
    /// <summary>The filesystem denied access.</summary>
    AccessDenied,
    /// <summary>The filesystem has insufficient free space.</summary>
    DiskFull,
    /// <summary>A path or component exceeds supported limits.</summary>
    PathTooLong,
    /// <summary>The path is malformed or uses a device name.</summary>
    InvalidPath,
    /// <summary>A link, reparse point or non-regular object was refused.</summary>
    UnsafePath,
    /// <summary>The document exceeds the configured read/write limit.</summary>
    TooLarge,
    /// <summary>The file is not strict UTF-8 without BOM.</summary>
    InvalidEncoding,
    /// <summary>The disk revision changed; an explicit revision choice is required.</summary>
    ChangedOnDisk,
    /// <summary>The opened file was deleted; explicit recreation is required.</summary>
    DeletedOnDisk,
    /// <summary>Save As found an existing file; explicit replacement is required.</summary>
    AlreadyExists,
    /// <summary>The operation was canceled before publication.</summary>
    Canceled,
    /// <summary>A new document needs a destination.</summary>
    RequiresSaveAs,
    /// <summary>Closing would discard canonical content changes.</summary>
    DirtyCloseRefused,
    /// <summary>Save cannot change the opened logical rule identity.</summary>
    RuleIdChanged,
    /// <summary>The lifecycle or platform cannot provide the v1 route.</summary>
    Unavailable,
    /// <summary>An unclassified filesystem failure occurred.</summary>
    IoFailure,
}

/// <summary>Migration information separate from filesystem success.</summary>
public enum SavedRuleFileMigrationNotice
{
    /// <summary>No migration was necessary.</summary>
    None,
    /// <summary>Legacy JSON cannot be automatically migrated.</summary>
    RebuildRequired,
}

/// <summary>A located admission diagnostic projected by the canonical format owner.</summary>
public sealed record SavedRuleFileDiagnostic(string Code, string Subject, int Line, int Column, string? Detail);

/// <summary>Immutable admitted document with canonical text supplied by the format owner.</summary>
public sealed record SavedRuleFileDocument(string RuleId, string CanonicalText);

/// <summary>A disk observation; a null hash explicitly denotes absence, never an empty file.</summary>
public sealed record SavedRuleFileRevision(string? ContentHash);

/// <summary>Canonical admission result, without any filesystem or execution authority.</summary>
public sealed record SavedRuleFileValidation(
    SavedRuleFileStatus Status,
    SavedRuleFileDocument? Document,
    SavedRuleFileMigrationNotice MigrationNotice,
    IReadOnlyList<SavedRuleFileDiagnostic> Diagnostics);

/// <summary>Immutable editor snapshot; callers replace it when adopting a successful operation.</summary>
public sealed record SavedRuleFileSession(
    SavedRuleFileDocument Document,
    string? DocumentReference,
    SavedRuleFileRevision Revision,
    string? BaselineCanonicalText,
    string OriginalRuleId)
{
    /// <summary>Undo to the same canonical content clears dirty state without a mutable flag.</summary>
    public bool IsDirty => !StringComparer.Ordinal.Equals(Document.CanonicalText, BaselineCanonicalText);
}

/// <summary>Operation receipt; conflicts carry the exact observed revision for an explicit retry.</summary>
public sealed record SavedRuleFileResult(
    SavedRuleFileStatus Status,
    SavedRuleFileSession? Session = null,
    SavedRuleFileRevision? ObservedRevision = null,
    SavedRuleFileMigrationNotice MigrationNotice = SavedRuleFileMigrationNotice.None,
    IReadOnlyList<SavedRuleFileDiagnostic>? Diagnostics = null);
