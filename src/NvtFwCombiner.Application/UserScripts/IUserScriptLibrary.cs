// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Application.UserScripts;

/// <summary>Stable user-data storage failures. A failure can never grant approval.</summary>
public enum UserScriptStoreFailure
{
    /// <summary>The imported name is not a supported plain source filename.</summary>
    InvalidName,
    /// <summary>A name differs only in case from an existing imported name.</summary>
    NameCaseConflict,
    /// <summary>A path is linked, reparsed or not a regular file/directory.</summary>
    UnsafePath,
    /// <summary>The source or stored document exceeds its protocol bound.</summary>
    TooLarge,
    /// <summary>The requested script is absent.</summary>
    NotFound,
    /// <summary>Stored bytes do not match the exact requested hash.</summary>
    HashMismatch,
    /// <summary>The approval file violates the strict versioned schema.</summary>
    InvalidApprovalDocument,
    /// <summary>A filesystem operation or lock acquisition failed, or a catalog operation was cancelled.</summary>
    Unavailable,
    /// <summary>The edit was based on an obsolete catalog revision.</summary>
    StaleRevision,
    /// <summary>The global list contains the same imported version more than once.</summary>
    DuplicateScript,
    /// <summary>The timeout is outside the existing host bounds or is not a whole number of seconds.</summary>
    InvalidTimeout,
    /// <summary>The interpreter identity is absent from the known application list.</summary>
    InterpreterNotFound,
    /// <summary>The selected interpreter has a different language from the script.</summary>
    InterpreterLanguageMismatch,
    /// <summary>The imported version is referenced by a rule or the global list.</summary>
    InUse,
    /// <summary>The replacement list is uninitialized or contains a null entry or script.</summary>
    InvalidGlobals,
    /// <summary>A configured interpreter path is neither null nor fully qualified.</summary>
    InvalidInterpreterPath,
}

/// <summary>An owned source snapshot, or a typed failure without source bytes.</summary>
public sealed class UserScriptLibraryResult
{
    private UserScriptLibraryResult(UserScriptIdentity? identity, ReadOnlyMemory<byte> bytes, UserScriptStoreFailure? failure)
    {
        Identity = identity;
        Bytes = bytes.ToArray();
        Failure = failure;
    }

    /// <summary>The verified imported identity on success.</summary>
    public UserScriptIdentity? Identity { get; }
    /// <summary>Owned verified bytes, empty on failure.</summary>
    public ReadOnlyMemory<byte> Bytes { get; }
    /// <summary>A stable failure, or null on success.</summary>
    public UserScriptStoreFailure? Failure { get; }

    /// <summary>Creates a verified source snapshot.</summary>
    public static UserScriptLibraryResult Success(UserScriptIdentity identity, ReadOnlyMemory<byte> bytes)
    {
        ArgumentNullException.ThrowIfNull(identity);
        return new(identity, bytes, null);
    }

    /// <summary>Creates a refusal without script bytes.</summary>
    public static UserScriptLibraryResult Refused(UserScriptStoreFailure failure)
    {
        return new(null, ReadOnlyMemory<byte>.Empty, failure);
    }
}

/// <summary>Imports and reads immutable source versions in a caller-selected NFC user folder.</summary>
public interface IUserScriptLibrary
{
    /// <summary>Copies a bounded regular .py or .ps1 source; never replaces an existing version.</summary>
    ValueTask<UserScriptLibraryResult> ImportAsync(string name, string sourcePath, CancellationToken cancellationToken);

    /// <summary>Reads a regular source file and verifies its complete SHA-256.</summary>
    ValueTask<UserScriptLibraryResult> ReadAsync(UserScriptIdentity identity, CancellationToken cancellationToken);
}

/// <summary>Typed approval observation. Any failure means not approved.</summary>
public sealed record UserScriptApprovalResult
{
    /// <summary>Creates an observation; failure always clears approval.</summary>
    public UserScriptApprovalResult(bool approved, UserScriptStoreFailure? failure = null)
    {
        Approved = failure is null && approved;
        Failure = failure;
    }

    /// <summary>True only for a successfully read or persisted exact-hash approval.</summary>
    public bool Approved { get; }
    /// <summary>Typed storage failure, when present.</summary>
    public UserScriptStoreFailure? Failure { get; }
}

/// <summary>Extends the existing host approval port with typed persistence and revocation.</summary>
public interface IUserScriptApprovalRepository : IUserScriptApprovalStore
{
    /// <summary>Reads exact-hash approval without hiding corrupt storage.</summary>
    ValueTask<UserScriptApprovalResult> ReadApprovalAsync(string sha256, CancellationToken cancellationToken);

    /// <summary>Explicitly adds or removes one exact-hash approval under an interprocess lock.</summary>
    ValueTask<UserScriptApprovalResult> SetApprovalAsync(string sha256, bool approved, CancellationToken cancellationToken);
}

/// <summary>Bounds for the imported source and approval document.</summary>
public static class UserScriptStorageLimits
{
    /// <summary>Maximum imported source length: one MiB.</summary>
    public const int MaximumSourceBytes = 1024 * 1024;
    /// <summary>Maximum persisted approval document length: one MiB.</summary>
    public const int MaximumApprovalBytes = 1024 * 1024;
}
