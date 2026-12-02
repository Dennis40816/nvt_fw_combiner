// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Infrastructure.Files;

namespace NvtFwCombiner.Infrastructure.UserScripts;

/// <summary>Shared custody, bounded reads, lock and atomic-write mechanism for user-script stores.</summary>
internal sealed partial class UserScriptUserFolder
{
    private readonly TimeProvider _timeProvider;

    internal UserScriptUserFolder(string root, TimeProvider timeProvider)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        ArgumentNullException.ThrowIfNull(timeProvider);
        if (!Path.IsPathFullyQualified(root))
        {
            throw new ArgumentException("The caller must select an absolute user folder.", nameof(root));
        }

        Root = Path.GetFullPath(root);
        _timeProvider = timeProvider;
    }

    internal string Root { get; }

    internal static void EnsureDirectory(string path)
    {
        RejectLinkedAncestors(path);
        _ = Directory.CreateDirectory(path);
        RejectLinkedAncestors(path);
    }

    internal async ValueTask<FileStream> LockAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EnsureDirectory(Root);
        string path = Path.Combine(Root, ".user-scripts.lock");
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RejectLinkedAncestors(path);
            try
            {
                FileStream stream = new(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                try
                {
                    RegularFileGuard.RequireOpenHandle(stream.SafeFileHandle, path);
                    RejectLinkedAncestors(path);
                    return stream;
                }
                catch
                {
                    stream.Dispose();
                    throw;
                }
            }
            catch (IOException exception) when ((exception.HResult & 0xFFFF) is 11 or 32 or 33 or 35)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(10), _timeProvider, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    internal static async ValueTask<byte[]> ReadAsync(string path, int maximumBytes, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        RejectLinkedAncestors(path);
        _ = File.GetAttributes(path); // Preserve typed missing-file failures on every platform.
        RegularFileGuard.RequirePath(path);
        await using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete,
            4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
        RegularFileGuard.RequireOpenHandle(stream.SafeFileHandle, path);
        if (stream.Length > maximumBytes)
        {
            throw new StoreException(UserScriptStoreFailure.TooLarge);
        }

        using MemoryStream buffer = new();
        byte[] block = new byte[8192];
        while (true)
        {
            int count = await stream.ReadAsync(block, cancellationToken).ConfigureAwait(false);
            if (count == 0)
            {
                break;
            }

            if (buffer.Length + count > maximumBytes)
            {
                throw new StoreException(UserScriptStoreFailure.TooLarge);
            }

            buffer.Write(block, 0, count);
        }

        RejectLinkedAncestors(path);
        return buffer.ToArray();
    }

    internal static async ValueTask WriteAsync(string path, ReadOnlyMemory<byte> bytes, bool createNew, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        RejectLinkedAncestors(path);
        using IAtomicFileWriteScope scope = AtomicFileWriteScope.Open(path);
        await scope.WriteAsync(bytes, createNew ? LocalFileWriteMode.CreateNew : LocalFileWriteMode.ReplaceExisting,
            cancellationToken).ConfigureAwait(false);
    }

    internal static void RejectLinkedAncestors(string path)
    {
        string? current = Path.GetFullPath(path);
        while (current is not null)
        {
            FileSystemInfo info = Directory.Exists(current) ? new DirectoryInfo(current) : new FileInfo(current);
            if (info.LinkTarget is not null || (info.Exists && (info.Attributes & FileAttributes.ReparsePoint) != 0))
            {
                throw new StoreException(UserScriptStoreFailure.UnsafePath);
            }

            current = Path.GetDirectoryName(current);
        }
    }

    internal static UserScriptStoreFailure Failure(Exception exception)
    {
        return exception switch
        {
            StoreException store => store.Failure,
            FileNotFoundException or DirectoryNotFoundException => UserScriptStoreFailure.NotFound,
            UnauthorizedAccessException => UserScriptStoreFailure.UnsafePath,
            _ => UserScriptStoreFailure.Unavailable,
        };
    }

    internal sealed class StoreException(UserScriptStoreFailure failure) : IOException
    {
        internal UserScriptStoreFailure Failure { get; } = failure;
    }
}
