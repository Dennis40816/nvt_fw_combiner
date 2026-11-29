using System.Security.Cryptography;
using System.Text;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;

namespace NvtFwCombiner.Infrastructure.Files;

public sealed partial class SavedRuleDocumentStorage : ISavedRuleFileStorage
{
    // Protects compare/stage/commit across all v1 adapter instances in this process.
    // No application lifecycle state or identity is stored in this adapter gate.
    private static readonly SemaphoreSlim FileOperations = new(1, 1);
    private static readonly Encoding FileEncoding = new UTF8Encoding(false, true);
    internal const int MaximumRuleFileBytes = 1024 * 1024;

    internal SavedRuleFileStorageSeams FileSeams { get; init; } = new(AtomicFileWriteScope.Open);

    /// <inheritdoc />
    public async ValueTask<SavedRuleFileReadResult> ReadFileAsync(string documentReference, CancellationToken cancellationToken)
    {
        try
        {
            string path = ResolveFilePath(documentReference);
            return await ObserveFileAsync(path, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (IsFileFailure(exception))
        {
            return new SavedRuleFileReadResult(ClassifyFileFailure(exception));
        }
    }

    /// <inheritdoc />
    public async ValueTask<SavedRuleFileReadResult> CompareExchangeAsync(
        string documentReference, string canonicalText, SavedRuleFileRevision expectedRevision,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(canonicalText);
        ArgumentNullException.ThrowIfNull(expectedRevision);
        try
        {
            await FileOperations.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                return await PublishFileAsync(documentReference, canonicalText, expectedRevision, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _ = FileOperations.Release();
            }
        }
        catch (RevisionConflictException conflict)
        {
            return conflict.Result;
        }
        catch (Exception exception) when (IsFileFailure(exception))
        {
            return new SavedRuleFileReadResult(ClassifyFileFailure(exception));
        }
    }

    private async ValueTask<SavedRuleFileReadResult> PublishFileAsync(
        string reference, string text, SavedRuleFileRevision expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string path = ResolveFilePath(reference);
        if (Location(path).IsTrustedCatalog)
        {
            return new SavedRuleFileReadResult(SavedRuleFileStatus.AccessDenied);
        }

        // The codec owns canonicalization; storage rejects rather than repairs a bad port caller.
        if (text.Length == 0 || text[^1] != '\n' || text.Contains('\r') || text[0] == '\uFEFF')
        {
            return new SavedRuleFileReadResult(SavedRuleFileStatus.InvalidEncoding);
        }

        byte[] bytes = FileEncoding.GetBytes(text);
        if (bytes.Length > MaximumRuleFileBytes)
        {
            return new SavedRuleFileReadResult(SavedRuleFileStatus.TooLarge);
        }

        // Form the receipt before the irreversible commit; no fallible read follows it.
        SavedRuleFileReadResult receipt = new(SavedRuleFileStatus.Success, path, text,
            new SavedRuleFileRevision(Convert.ToHexStringLower(SHA256.HashData(bytes))));
        await RequireRevisionAsync(path, expected, cancellationToken).ConfigureAwait(false);
        using IAtomicFileWriteScope scope = FileSeams.OpenWriteScope(path);
        await scope.WriteAsync(bytes, expected.ContentHash is null ? LocalFileWriteMode.CreateNew : LocalFileWriteMode.ReplaceExisting,
            token => RequireRevisionAsync(path, expected, token), cancellationToken).ConfigureAwait(false);
        return receipt;
    }

    private async ValueTask RequireRevisionAsync(string path, SavedRuleFileRevision expected, CancellationToken cancellationToken)
    {
        string resolved = ResolveFilePath(path);
        SavedRuleFileReadResult current = await ObserveFileAsync(resolved, cancellationToken, decodeText: false).ConfigureAwait(false);
        if (current.Status is not (SavedRuleFileStatus.Success or SavedRuleFileStatus.NotFound))
        {
            throw new RevisionConflictException(current);
        }

        if (current.Revision != expected)
        {
            SavedRuleFileStatus status = current.Revision?.ContentHash is null
                ? SavedRuleFileStatus.DeletedOnDisk
                : expected.ContentHash is null ? SavedRuleFileStatus.AlreadyExists : SavedRuleFileStatus.ChangedOnDisk;
            throw new RevisionConflictException(current with { Status = status });
        }

        if (current.Status == SavedRuleFileStatus.Success && (File.GetAttributes(resolved) & FileAttributes.ReadOnly) != 0)
        {
            throw new UnauthorizedAccessException("A read-only saved rule cannot be replaced.");
        }
    }

    private string ResolveFilePath(string reference)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reference);
        string path = Path.GetFullPath(reference);
        // Reuse the existing device-name/component policy on every path segment.
        string root = Path.GetPathRoot(path) ?? string.Empty;
        foreach (string component in path[root.Length..].Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries))
        {
            string? issue = AtomicBundlePathRules.GetWindowsNameIssueCode(component);
            if (issue == CompositionOutputBundleValidationIssueCodes.PathTooLong)
            {
                throw new PathTooLongException("Saved rule path component exceeds supported limits.");
            }

            if (issue is not null)
            {
                throw new ArgumentException("Saved rule path contains an invalid or reserved component.", nameof(reference));
            }
        }

        // Budget includes the same-folder staging/lease suffix used by the existing writer.
        if (OperatingSystem.IsWindows())
        {
            AtomicBundlePathRules.EnsureSupportedPathLength(path + new string('_', 40), "Saved rule staging path");
        }

        if (AtomicBundlePathRules.GetWindowsNameIssueCode(Path.GetFileName(path) + new string('_', 40)) ==
            CompositionOutputBundleValidationIssueCodes.PathTooLong)
        {
            throw new PathTooLongException("Saved rule staging name exceeds supported limits.");
        }

        if (new FileInfo(path).LinkTarget is not null)
        {
            throw new UnsafeRulePathException();
        }

        try
        {
            return FileSystemPathGuard.ResolveFileUnderRoots(path, _allRoots, mustExist: false);
        }
        catch (UnauthorizedAccessException exception) when (
            (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) || HasLinkedParent(path))
        {
            throw new UnsafeRulePathException(exception);
        }
    }

    private static bool HasLinkedParent(string path)
    {
        DirectoryInfo? parent = Directory.GetParent(path);
        while (parent is not null)
        {
            if (parent.Exists && (parent.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                return true;
            }

            parent = parent.Parent;
        }

        return false;
    }

    private static async ValueTask<SavedRuleFileReadResult> ObserveFileAsync(string path, CancellationToken cancellationToken, bool decodeText = true)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            _ = File.GetAttributes(path);
            RegularFileGuard.RequirePath(path);
            await using FileStream stream = new(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete, 65536, FileOptions.Asynchronous | FileOptions.SequentialScan);
            RegularFileGuard.RequireOpenHandle(stream.SafeFileHandle, path);
            RegularFileGuard.RequirePath(path);
            long admittedLength = stream.Length;
            DateTime admittedWriteTime = File.GetLastWriteTimeUtc(stream.SafeFileHandle);
            if (stream.Length > MaximumRuleFileBytes)
            {
                return new SavedRuleFileReadResult(SavedRuleFileStatus.TooLarge);
            }

            using MemoryStream snapshot = new();
            byte[] buffer = new byte[65536];
            int read;
            while ((read = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) != 0)
            {
                if (snapshot.Length + read > MaximumRuleFileBytes)
                {
                    return new SavedRuleFileReadResult(SavedRuleFileStatus.TooLarge);
                }

                snapshot.Write(buffer, 0, read);
            }

            RegularFileGuard.RequirePath(path);
            byte[] bytes = snapshot.ToArray();
            if (bytes.Length != admittedLength || stream.Length != admittedLength ||
                File.GetLastWriteTimeUtc(stream.SafeFileHandle) != admittedWriteTime)
            {
                return new SavedRuleFileReadResult(SavedRuleFileStatus.IoFailure);
            }

            SavedRuleFileRevision revision = new(Convert.ToHexStringLower(SHA256.HashData(bytes)));
            return decodeText && bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF
                ? new SavedRuleFileReadResult(SavedRuleFileStatus.InvalidEncoding, path, Revision: revision)
                : new SavedRuleFileReadResult(SavedRuleFileStatus.Success, path, decodeText ? FileEncoding.GetString(bytes) : null, revision);
        }
        catch (FileNotFoundException)
        {
            return new SavedRuleFileReadResult(SavedRuleFileStatus.NotFound, path, Revision: new SavedRuleFileRevision(null));
        }
    }

    private sealed class RevisionConflictException(SavedRuleFileReadResult result) : IOException
    {
        internal SavedRuleFileReadResult Result { get; } = result;
    }

    private sealed class UnsafeRulePathException(Exception? inner = null) : IOException("Saved rule links and reparse points are refused.", inner)
    {
    }
}

internal sealed record SavedRuleFileStorageSeams(Func<string, IAtomicFileWriteScope> OpenWriteScope);
