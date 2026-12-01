// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Ports;

namespace NvtFwCombiner.Infrastructure.Files;

public sealed partial class AtomicFileCompositionOutputWriter
{
    /// <summary>Stages all files before publication; additional files are create-only and roll back if primary promotion fails.</summary>
    public async ValueTask<CompositionOutputCommitReceipt> CommitBundleAsync(
        string fileName,
        ReadOnlyMemory<byte> outputBytes,
        IReadOnlyList<CompositionOutputBundleCommitArtifact> additionalArtifacts,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(additionalArtifacts);
        if (additionalArtifacts.Count == 0)
        {
            return await CommitAsync(fileName, outputBytes, cancellationToken).ConfigureAwait(false);
        }

        string primaryPath = FileSystemPathGuard.ResolveFileNameUnderRoot(fileName, _outputRoot);
        HashSet<string> names = new(StringComparer.OrdinalIgnoreCase) { fileName };
        foreach (CompositionOutputBundleCommitArtifact artifact in additionalArtifacts)
        {
            string path = FileSystemPathGuard.ResolveFileNameUnderRoot(artifact.SuggestedFileName, _outputRoot);
            if (!names.Add(artifact.SuggestedFileName) || File.Exists(path) || Directory.Exists(path))
            {
                throw new IOException("Additional outputs require distinct, unoccupied destinations.");
            }
        }

        CompositionOutputCommitReceipt receipt = CreatePairReceipt(primaryPath, fileName, outputBytes, additionalArtifacts);
        List<(string Name, ReadOnlyMemory<byte> Bytes)> files = [
            .. additionalArtifacts.Select(static artifact => (artifact.SuggestedFileName, artifact.Bytes)),
            (fileName, outputBytes),
        ];
        List<(string Staged, string Destination)> staged = [];
        List<string> promoted = [];
        try
        {
            AtomicFileCompositionOutputWriter stagingWriter = new(_outputRoot);
            foreach ((string name, ReadOnlyMemory<byte> bytes) in files)
            {
                string temporaryName = $".{Guid.NewGuid():N}.tmp";
                string temporaryPath = FileSystemPathGuard.ResolveFileNameUnderRoot(temporaryName, _outputRoot);
                staged.Add((temporaryPath, FileSystemPathGuard.ResolveFileNameUnderRoot(name, _outputRoot)));
                _ = await stagingWriter.CommitAsync(temporaryName, bytes, cancellationToken).ConfigureAwait(false);
            }
            cancellationToken.ThrowIfCancellationRequested();
            foreach ((string stagedPath, string destination) in staged.Take(staged.Count - 1))
            {
                File.Move(stagedPath, destination, overwrite: false);
                promoted.Add(destination);
            }
            File.Move(staged[^1].Staged, primaryPath, _overwrite);
            return receipt;
        }
        catch (Exception exception)
        {
            // Preserve the original failure and every cleanup failure; never mask a failed rollback.
            foreach (string path in promoted.Concat(staged.Select(static entry => entry.Staged)))
            {
                try
                {
                    File.Delete(path);
                }
                catch (Exception cleanupException) when (cleanupException is IOException or UnauthorizedAccessException)
                {
                    exception.Data[$"OutputPairCleanupFailure:{path}"] = cleanupException;
                }
            }
            throw;
        }
    }

    private CompositionOutputCommitReceipt CreatePairReceipt(string primaryPath, string fileName,
        ReadOnlyMemory<byte> outputBytes, IReadOnlyList<CompositionOutputBundleCommitArtifact> additionalArtifacts)
    {
        CompositionOutputCommitReceipt primary = CompositionOutputCommitReceipt.CreateLoose(primaryPath, fileName, outputBytes.Span);
        List<CompositionOutputBundleArtifactReceipt> receipts = [
            new("output", null, fileName, primary.OutputSize, primary.OutputSha256),
        ];
        foreach (CompositionOutputBundleCommitArtifact artifact in additionalArtifacts)
        {
            CompositionOutputCommitReceipt evidence = CompositionOutputCommitReceipt.CreateLoose(
                artifact.SuggestedFileName, artifact.SuggestedFileName, artifact.Bytes.Span);
            receipts.Add(new(artifact.Role, artifact.BindingId, artifact.SuggestedFileName, evidence.OutputSize, evidence.OutputSha256));
        }
        return new CompositionOutputCommitReceipt(primary.OutputId, fileName, primary.OutputSize, primary.OutputSha256,
            new CompositionOutputBundleCommitReceipt(_outputRoot, receipts));
    }

}
