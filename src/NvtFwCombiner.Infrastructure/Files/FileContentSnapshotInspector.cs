using Nvt.Core.Files;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;

namespace NvtFwCombiner.Infrastructure.Files;

/// <summary>
/// Inspects complete host-file content under configured roots. Filesystem
/// names and timestamps are returned only as presentation hints.
/// </summary>
public sealed class FileContentSnapshotInspector
    : ISelectedFileContentInspector
{
    private readonly string[]? _allowedRoots;

    internal FileContentSnapshotInspector()
    {
    }

    /// <summary>Creates a selected-file inspector constrained to allowed roots.</summary>
    public FileContentSnapshotInspector(IEnumerable<string> allowedRoots)
    {
        ArgumentNullException.ThrowIfNull(allowedRoots);
        _allowedRoots = [.. allowedRoots.Select(RootedPathGuard.ResolveExistingRoot)];
        if (_allowedRoots.Length == 0)
        {
            throw new ArgumentException(
                "At least one allowed root is required.",
                nameof(allowedRoots));
        }
    }

    /// <inheritdoc />
    public async ValueTask<SelectedFileContentInspection> InspectAsync(
        string selectedPath,
        long maximumBytes,
        CancellationToken cancellationToken,
        SelectedFileContentInspectionMode mode = SelectedFileContentInspectionMode.CaptureBytes)
    {
        BoundedReadResult result = await TranslateReadAsync(BoundedFileReader.ReadFileAsync(
            selectedPath, _allowedRoots, maximumBytes, (FileCaptureMode)mode, cancellationToken)).ConfigureAwait(false);
        return new SelectedFileContentInspection(
            new FileStamp(result.Length, Convert.ToHexStringLower(result.Sha256!)),
            Path.GetFileName(selectedPath),
            acceptedBytes: result.Bytes is null ? (ReadOnlyMemory<byte>?)null : new ReadOnlyMemory<byte>(result.Bytes));
    }

    private static async ValueTask<BoundedReadResult> TranslateReadAsync(ValueTask<BoundedReadResult> read)
    {
        try
        {
            return await read.ConfigureAwait(false);
        }
        catch (FileSizeLimitExceededException error)
        {
            throw new SelectedFileSizeLimitExceededException(
                error.ObservedBytes, error.MaximumBytes, error.IsCaptureStorageLimit);
        }
        catch (FileChangedDuringReadException error)
        {
            throw new SelectedFileChangedDuringInspectionException((SelectedFileContentChangeKind)error.ChangeKind);
        }
    }

    /// <summary>
    /// Hashes exactly the admitted length and probes at most one trailing byte,
    /// so concurrent growth cannot turn inspection into an unbounded read.
    /// </summary>
    internal static async ValueTask<byte[]> HashExactLengthAsync(
        Stream stream,
        long observedLength,
        CancellationToken cancellationToken)
    {
        (_, byte[] sha256) = await ReadAndHashExactLengthAsync(
            stream, observedLength, SelectedFileContentInspectionMode.IdentityOnly, cancellationToken).ConfigureAwait(false);
        return sha256;
    }

    internal static async ValueTask<(byte[]? AcceptedBytes, byte[] Sha256)>
        ReadAndHashExactLengthAsync(
            Stream stream,
            long observedLength,
            SelectedFileContentInspectionMode mode,
            CancellationToken cancellationToken)
    {
        BoundedReadResult result = await TranslateReadAsync(BoundedFileReader.ReadAndHashAsync(
            stream, observedLength, (FileCaptureMode)mode, cancellationToken)).ConfigureAwait(false);
        return (result.Bytes, result.Sha256!);
    }
}
