// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Domain;

namespace NvtFwCombiner.Infrastructure.UserScripts;

public sealed partial class UserScriptLibrary
{
    // Catalog holds the same folder lock across enumeration, verification and mutation.
    internal async ValueTask<ImmutableArray<UserScriptIdentity>> ListUnderLockAsync(CancellationToken cancellationToken)
    {
        string scripts = Path.Combine(_folder.Root, "scripts");
        UserScriptUserFolder.RejectLinkedAncestors(scripts);
        FileAttributes attributes;
        try
        {
            attributes = File.GetAttributes(scripts);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return [];
        }

        if ((attributes & FileAttributes.Directory) == 0)
        {
            throw new UserScriptUserFolder.StoreException(UserScriptStoreFailure.UnsafePath);
        }

        ImmutableArray<UserScriptIdentity>.Builder identities = ImmutableArray.CreateBuilder<UserScriptIdentity>();
        foreach (string directory in Directory.EnumerateFileSystemEntries(scripts).Order(StringComparer.Ordinal))
        {
            UserScriptUserFolder.RejectLinkedAncestors(directory);
            string name = Path.GetFileName(directory);
            if (!Directory.Exists(directory) || !IsSupportedName(name))
            {
                throw new UserScriptUserFolder.StoreException(UserScriptStoreFailure.UnsafePath);
            }

            _ = ResolveNameDirectory(name);
            foreach (string path in Directory.EnumerateFileSystemEntries(directory).Order(StringComparer.Ordinal))
            {
                UserScriptUserFolder.RejectLinkedAncestors(path);
                string hash = Path.GetFileName(path);
                // An interrupted import leaves only the atomic writer's own siblings. They are not versions.
                if (File.Exists(path) && SiblingDestination(hash) is { } destination &&
                    IsVersionFileName(destination))
                {
                    continue;
                }

                if (!IsVersionFileName(hash))
                {
                    throw new UserScriptUserFolder.StoreException(UserScriptStoreFailure.UnsafePath);
                }

                UserScriptIdentity identity = new(name, hash);
                UserScriptLibraryResult read = await ReadAsync(identity, cancellationToken).ConfigureAwait(false);
                if (read.Failure is { } failure)
                {
                    throw new UserScriptUserFolder.StoreException(failure);
                }

                identities.Add(identity);
            }
        }

        return identities.ToImmutable();
    }

    private static bool IsVersionFileName(string name)
    {
        return CanonicalSha256.IsValid(name);
    }

    private static string? SiblingDestination(string fileName)
    {
        string? suffix = fileName.EndsWith(".tmp", StringComparison.Ordinal) ? ".tmp"
            : fileName.EndsWith(".lease", StringComparison.Ordinal) ? ".lease" : null;
        if (suffix is null || fileName.Length <= suffix.Length || fileName[0] != '.')
        {
            return null;
        }

        string stem = fileName[1..^suffix.Length];
        int separator = stem.LastIndexOf('.');
        return separator > 0 && Guid.TryParseExact(stem[(separator + 1)..], "N", out _) ? stem[..separator] : null;
    }

    internal async ValueTask<long> RemoveUnderLockAsync(UserScriptIdentity identity, CancellationToken cancellationToken)
    {
        UserScriptLibraryResult read = await ReadAsync(identity, cancellationToken).ConfigureAwait(false);
        if (read.Failure is { } failure)
        {
            throw new UserScriptUserFolder.StoreException(failure);
        }

        long revision = await _folder.AdvanceRevisionAsync(cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        _folder.DeleteVersion(Path.Combine(ResolveNameDirectory(identity.Name), identity.Sha256));
        return revision;
    }
}
