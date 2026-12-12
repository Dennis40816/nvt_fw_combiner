using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain;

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
        CompositionOutputCommitReceipt receipt = CompositionOutputCommitReceipt.CreateLoose(destinationPath, fileName, outputBytes.Span);
        string tempPath = TemporaryPath();
        try
        {
            await WriteStagedFileAsync(tempPath, outputBytes, cancellationToken).ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(tempPath, destinationPath, _overwrite);
            return receipt;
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

    private string TemporaryPath()
    {
        return Path.Combine(_outputRoot, $".{Guid.NewGuid():N}.tmp");
    }

    internal static CompositionOutputBundleArtifactReceipt CreateArtifactReceipt(
        string role, string? bindingId, string fileName, ReadOnlySpan<byte> bytes)
    {
        return new(role, bindingId, fileName, bytes.Length, CanonicalSha256.Compute(bytes));
    }

    internal static CompositionOutputCommitReceipt CreateBundleReceipt(
        string directory, IReadOnlyList<CompositionOutputBundleArtifactReceipt> artifacts)
    {
        CompositionOutputBundleArtifactReceipt primary = artifacts[0];
        return new(Path.Combine(directory, primary.DeliveredFileName), primary.DeliveredFileName,
            primary.Size, primary.Sha256, new CompositionOutputBundleCommitReceipt(directory, artifacts));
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
