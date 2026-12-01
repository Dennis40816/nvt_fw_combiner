using NvtFwCombiner.Application.Ports;
using System.Security.Cryptography;

namespace NvtFwCombiner.Infrastructure.Files;

/// <summary>Commits successful composition output atomically under a configured output directory.</summary>
public sealed partial class AtomicFileCompositionOutputWriter : ICompositionOutputBundleWriter
{
    private readonly bool _overwrite;
    private readonly string _outputRoot;

    internal Func<string, string, bool> RefersToSameFile { get; init; } = LocalFileIdentity.RefersToSameFile;

    internal Action<string> DeleteFile { get; init; } = File.Delete;

    /// <summary>Creates an atomic output writer constrained to one output directory.</summary>
    public AtomicFileCompositionOutputWriter(string outputDirectory, bool overwrite = false)
    {
        _outputRoot = FileSystemPathGuard.ResolveRoot(outputDirectory);
        _overwrite = overwrite;
    }

    /// <inheritdoc />
    public async ValueTask<CompositionOutputCommitReceipt> CommitAsync(
        string fileName,
        ReadOnlyMemory<byte> outputBytes,
        CancellationToken cancellationToken)
    {
        string destinationPath = FileSystemPathGuard.ResolveFileNameUnderRoot(fileName, _outputRoot);
        string tempPath = Path.Combine(
            _outputRoot,
            $".{Guid.NewGuid():N}.tmp");
        try
        {
            await WriteStagedFileAsync(tempPath, outputBytes, cancellationToken).ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(tempPath, destinationPath, _overwrite);
            return new CompositionOutputCommitReceipt(
                destinationPath,
                fileName,
                outputBytes.Length,
                Convert.ToHexStringLower(SHA256.HashData(outputBytes.Span)));
        }
        catch
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }

            throw;
        }
    }

    internal static async ValueTask WriteStagedFileAsync(
        string path,
        ReadOnlyMemory<byte> bytes,
        CancellationToken cancellationToken)
    {
        await using FileStream stream = new(
            path,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 131_072,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        await stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }
}
