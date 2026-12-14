// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain;

namespace NvtFwCombiner.Infrastructure.UserScripts;

/// <summary>Versioned imported source storage under the explicit caller-selected NFC user folder.</summary>
public sealed partial class UserScriptLibrary : IUserScriptLibrary
{
    private readonly UserScriptUserFolder _folder;

    /// <summary>Creates a library without resolving machine-specific folders.</summary>
    public UserScriptLibrary(string userFolder, TimeProvider timeProvider)
    {
        _folder = new(userFolder, timeProvider);
    }

    /// <inheritdoc />
    public async ValueTask<UserScriptLibraryResult> ImportAsync(string name, string sourcePath, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!IsSupportedName(name) || string.IsNullOrWhiteSpace(sourcePath) ||
            !string.Equals(Path.GetExtension(sourcePath), Path.GetExtension(name), StringComparison.OrdinalIgnoreCase))
        {
            return UserScriptLibraryResult.Refused(UserScriptStoreFailure.InvalidName);
        }

        try
        {
            byte[] bytes = await UserScriptUserFolder.ReadAsync(sourcePath, UserScriptStorageLimits.MaximumSourceBytes,
                cancellationToken).ConfigureAwait(false);
            UserScriptIdentity identity = new(name, CanonicalSha256.Compute(bytes));
            using FileStream custody = await _folder.LockAsync(cancellationToken).ConfigureAwait(false);
            string directory = ResolveNameDirectory(name);
            UserScriptUserFolder.EnsureDirectory(directory);
            string destination = Path.Combine(directory, identity.Sha256);
            if (Path.Exists(destination) || new FileInfo(destination).LinkTarget is not null)
            {
                return await ReadAsync(identity, cancellationToken).ConfigureAwait(false);
            }

            _ = await _folder.AdvanceRevisionAsync(cancellationToken).ConfigureAwait(false);
            await UserScriptUserFolder.WriteAsync(destination, bytes, true, cancellationToken).ConfigureAwait(false);
            return UserScriptLibraryResult.Success(identity, bytes);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return UserScriptLibraryResult.Refused(UserScriptUserFolder.Failure(exception));
        }
    }

    /// <inheritdoc />
    public async ValueTask<UserScriptLibraryResult> ReadAsync(UserScriptIdentity identity, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(identity);
        if (!IsSupportedName(identity.Name))
        {
            return UserScriptLibraryResult.Refused(UserScriptStoreFailure.InvalidName);
        }

        try
        {
            string path = Path.Combine(ResolveNameDirectory(identity.Name), identity.Sha256);
            byte[] bytes = await UserScriptUserFolder.ReadAsync(path, UserScriptStorageLimits.MaximumSourceBytes,
                cancellationToken).ConfigureAwait(false);
            return string.Equals(CanonicalSha256.Compute(bytes), identity.Sha256, StringComparison.Ordinal)
                ? UserScriptLibraryResult.Success(identity, bytes)
                : UserScriptLibraryResult.Refused(UserScriptStoreFailure.HashMismatch);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return UserScriptLibraryResult.Refused(UserScriptUserFolder.Failure(exception));
        }
    }

    private string ResolveNameDirectory(string name)
    {
        string scripts = Path.Combine(_folder.Root, "scripts");
        UserScriptUserFolder.RejectLinkedAncestors(scripts);
        if (Directory.Exists(scripts))
        {
            foreach (string path in Directory.EnumerateFileSystemEntries(scripts))
            {
                string existing = Path.GetFileName(path);
                if (string.Equals(existing, name, StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(existing, name, StringComparison.Ordinal))
                {
                    throw new UserScriptUserFolder.StoreException(UserScriptStoreFailure.NameCaseConflict);
                }
            }
        }

        return Path.Combine(scripts, name);
    }

    private static bool IsSupportedName(string? name)
    {
        if (name is null || !UserScriptIdentity.IsValidName(name) ||
            string.Equals(name, "nfc_script.py", StringComparison.OrdinalIgnoreCase) ||
            (!name.EndsWith(".py", StringComparison.OrdinalIgnoreCase) && !name.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        string stem = name.Split('.')[0];
        string[] reserved = ["CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"];
        return !reserved.Contains(stem, StringComparer.OrdinalIgnoreCase);
    }
}
