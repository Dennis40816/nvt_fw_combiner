// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using System.Text.Json.Serialization;
using NvtFwCombiner.Application.UserScripts;

namespace NvtFwCombiner.Infrastructure.UserScripts;

/// <summary>Strict exact-hash approvals with atomic promotion and interprocess read-modify-write custody.</summary>
public sealed class UserScriptApprovalStore : IUserScriptApprovalRepository
{
    private readonly UserScriptUserFolder _folder;

    /// <summary>Uses the caller's NFC user folder and injected lock-retry clock.</summary>
    public UserScriptApprovalStore(string userFolder, TimeProvider timeProvider)
    {
        _folder = new(userFolder, timeProvider);
    }

    /// <inheritdoc />
    public async ValueTask<bool> IsApprovedAsync(string sha256, CancellationToken cancellationToken)
    {
        UserScriptApprovalResult result = await ReadApprovalAsync(sha256, cancellationToken).ConfigureAwait(false);
        return result.Approved;
    }

    /// <inheritdoc />
    public async ValueTask ApproveAsync(string sha256, CancellationToken cancellationToken)
    {
        UserScriptApprovalResult result = await SetApprovalAsync(sha256, true, cancellationToken).ConfigureAwait(false);
        if (result.Failure is { } failure)
        {
            // The original void port cannot return storage failures; typed callers use SetApprovalAsync.
            throw new UserScriptApprovalPersistenceException(failure);
        }
    }

    /// <inheritdoc />
    public async ValueTask<UserScriptApprovalResult> ReadApprovalAsync(string sha256, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sha256);
        cancellationToken.ThrowIfCancellationRequested();
        string hash = NormalizeHash(sha256);
        try
        {
            HashSet<string> hashes = await ReadHashesAsync(cancellationToken).ConfigureAwait(false);
            return new(hashes.Contains(hash));
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return new(false, Failure(exception));
        }
    }

    /// <inheritdoc />
    public async ValueTask<UserScriptApprovalResult> SetApprovalAsync(string sha256, bool approved, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sha256);
        cancellationToken.ThrowIfCancellationRequested();
        string hash = NormalizeHash(sha256);
        try
        {
            using FileStream custody = await _folder.LockAsync(cancellationToken).ConfigureAwait(false);
            HashSet<string> hashes = await ReadHashesAsync(cancellationToken).ConfigureAwait(false);
            _ = approved ? hashes.Add(hash) : hashes.Remove(hash);

            UserScriptApprovalDocument document = new() { SchemaVersion = 1, ApprovedSha256 = [.. hashes.Order(StringComparer.Ordinal)] };
            byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(document, UserScriptApprovalJson.Default.UserScriptApprovalDocument);
            if (bytes.Length > UserScriptStorageLimits.MaximumApprovalBytes)
            {
                return new(false, UserScriptStoreFailure.TooLarge);
            }

            await UserScriptUserFolder.WriteAsync(Path.Combine(_folder.Root, "script-approvals.json"), bytes, false,
                cancellationToken).ConfigureAwait(false);
            return new(approved);
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return new(false, Failure(exception));
        }
    }

    private async ValueTask<HashSet<string>> ReadHashesAsync(CancellationToken cancellationToken)
    {
        string path = Path.Combine(_folder.Root, "script-approvals.json");
        UserScriptUserFolder.RejectLinkedAncestors(path);
        byte[] bytes;
        try
        {
            bytes = await UserScriptUserFolder.ReadAsync(path, UserScriptStorageLimits.MaximumApprovalBytes,
                cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return new(StringComparer.Ordinal);
        }

        UserScriptApprovalDocument document = JsonSerializer.Deserialize(bytes,
            UserScriptApprovalJson.Default.UserScriptApprovalDocument) ?? throw new JsonException("An approval object is required.");
        if (document.SchemaVersion != 1 || document.ApprovedSha256 is null ||
            document.ApprovedSha256.Any(hash => !IsNormalizedHash(hash)))
        {
            throw new JsonException("Invalid approval schema version or hashes.");
        }

        HashSet<string> hashes = new(document.ApprovedSha256, StringComparer.Ordinal);
        return hashes.Count == document.ApprovedSha256.Length
            ? hashes
            : throw new JsonException("Duplicate approvals are not permitted.");
    }

    private static string NormalizeHash(string hash)
    {
        return UserScriptIdentity.IsValidSha256(hash)
            ? hash.ToLowerInvariant()
            : throw new ArgumentException("An exact SHA-256 is required.", nameof(hash));
    }

    private static bool IsNormalizedHash(string? hash)
    {
        return UserScriptIdentity.IsValidSha256(hash) && string.Equals(hash, hash.ToLowerInvariant(), StringComparison.Ordinal);
    }

    private static UserScriptStoreFailure Failure(Exception exception)
    {
        return exception is JsonException ? UserScriptStoreFailure.InvalidApprovalDocument : UserScriptUserFolder.Failure(exception);
    }
}

/// <summary>Typed persistence failure for the legacy approval port's exception-only write signature.</summary>
public sealed class UserScriptApprovalPersistenceException : IOException
{
    /// <summary>Creates a stable failure without exposing a machine path.</summary>
    public UserScriptApprovalPersistenceException(UserScriptStoreFailure failure)
        : base($"Script approval could not be persisted: {failure}.")
    {
        Failure = failure;
    }

    /// <summary>The exact typed store failure.</summary>
    public UserScriptStoreFailure Failure { get; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record UserScriptApprovalDocument
{
    public required int SchemaVersion { get; init; }
    public required string[] ApprovedSha256 { get; init; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, AllowDuplicateProperties = false, WriteIndented = true)]
[JsonSerializable(typeof(UserScriptApprovalDocument))]
internal sealed partial class UserScriptApprovalJson : JsonSerializerContext;
