// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Infrastructure.Files;

public sealed partial class AtomicFileCompositionOutputWriter
{
    /// <summary>Stages a non-atomic loose delivery, publishes the primary last, and reports any failed compensation.</summary>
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
        EnsurePairPrimaryCanCommit(primaryPath);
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
            foreach ((string name, ReadOnlyMemory<byte> bytes) in files)
            {
                string temporaryName = $".{Guid.NewGuid():N}.tmp";
                string temporaryPath = FileSystemPathGuard.ResolveFileNameUnderRoot(temporaryName, _outputRoot);
                staged.Add((temporaryPath, FileSystemPathGuard.ResolveFileNameUnderRoot(name, _outputRoot)));
                await WriteStagedFileAsync(temporaryPath, bytes, cancellationToken).ConfigureAwait(false);
            }
            cancellationToken.ThrowIfCancellationRequested();
            foreach ((string stagedPath, string destination) in staged.Take(staged.Count - 1))
            {
                File.Move(stagedPath, destination, overwrite: false);
                promoted.Add(destination);
            }
            // Once publication starts, finish the pair even if cancellation is requested.
            // A short-name alias can first appear when an intermediate is promoted.
            foreach (string intermediatePath in promoted)
            {
                if (RefersToSameFile(primaryPath, intermediatePath))
                {
                    throw new CompositionPreRunRefusalException([
                        new CompositionIssue("ab-merge.intermediate.path-collision",
                            $"The primary destination aliases the published intermediate '{intermediatePath}'."),
                    ]);
                }
            }
            File.Move(staged[^1].Staged, primaryPath, _overwrite);
            return receipt;
        }
        catch (Exception exception)
        {
            // Compensate every file owned by this run, including staging, for any publication failure.
            List<CompositionIssue> cleanupIssues = [];
            foreach (string path in promoted.Concat(staged.Select(static entry => entry.Staged)))
            {
                try
                {
                    DeleteFile(path);
                }
                catch (Exception cleanupException) when (cleanupException is IOException or UnauthorizedAccessException)
                {
                    exception.Data[$"OutputPairCleanupFailure:{path}"] = cleanupException;
                    cleanupIssues.Add(new CompositionIssue("ab-merge.intermediate.cleanup-failed",
                        $"Output cleanup failed; leftover path '{path}' ({cleanupException.GetType().Name})."));
                }
            }
            if (cleanupIssues.Count != 0)
            {
                throw new CompositionPreRunRefusalException([
                    new CompositionIssue("ab-merge.intermediate.commit-failed",
                        $"The loose delivery failed ({exception.GetType().Name}): {exception.Message}"),
                    .. cleanupIssues,
                ]);
            }
            throw;
        }
    }

    private void EnsurePairPrimaryCanCommit(string primaryPath)
    {
        if (Directory.Exists(primaryPath) || (!_overwrite && File.Exists(primaryPath)))
        {
            throw new IOException("The primary output destination cannot be replaced.");
        }
        if (File.Exists(primaryPath) && (File.GetAttributes(primaryPath) & FileAttributes.ReadOnly) != 0)
        {
            throw new UnauthorizedAccessException("A read-only primary output cannot be replaced.");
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
