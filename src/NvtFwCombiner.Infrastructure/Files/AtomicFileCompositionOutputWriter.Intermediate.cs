// Copyright (c) 2026. All rights reserved.

using Nvt.Core.Files;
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

        string primaryPath = RootedPathGuard.ResolveFileNameUnderRoot(fileName, _outputRoot);
        EnsurePairDestinationCanCommit(primaryPath, "primary");
        EnsurePairIntermediateDestinations(fileName, additionalArtifacts);
        CompositionOutputCommitReceipt receipt = CreateBundleReceipt(_outputRoot, [
            CreateArtifactReceipt(CompositionOutputBundleCommitArtifact.PrimaryRole, null, fileName, outputBytes.Span),
            .. additionalArtifacts.Select(static artifact => CreateArtifactReceipt(
                artifact.Role, artifact.BindingId, artifact.SuggestedFileName, artifact.Bytes.Span)),
        ]);
        List<(string Name, ReadOnlyMemory<byte> Bytes)> files = [
            .. additionalArtifacts.Select(static artifact => (artifact.SuggestedFileName, artifact.Bytes)),
            (fileName, outputBytes),
        ];
        List<(string Staged, string Destination, byte[]? Previous)> staged = [];
        List<(string Destination, byte[]? Previous)> promoted = [];
        string? intermediateFailureCode = null;
        try
        {
            foreach ((string name, ReadOnlyMemory<byte> bytes) in files)
            {
                bool isIntermediate = !StringComparer.OrdinalIgnoreCase.Equals(name, fileName);
                intermediateFailureCode = isIntermediate ? CompositionRunIssueCodes.AbIntermediateCommitFailed : null;
                await StagePairFileAsync(name, bytes, isIntermediate, staged, cancellationToken).ConfigureAwait(false);
            }
            cancellationToken.ThrowIfCancellationRequested();
            intermediateFailureCode = CompositionRunIssueCodes.AbIntermediateCommitFailed;
            foreach ((string stagedPath, string destination, byte[]? previous) in staged.Take(staged.Count - 1))
            {
                File.Move(stagedPath, destination, _overwrite);
                promoted.Add((destination, previous));
            }
            intermediateFailureCode = null;
            // Once publication starts, finish the pair even if cancellation is requested.
            EnsurePublishedIntermediatesDoNotAliasPrimary(primaryPath, promoted);
            File.Move(staged[^1].Staged, primaryPath, _overwrite);
            return receipt;
        }
        catch (Exception exception)
        {
            // Compensate every file owned by this run, including staging, for any publication failure.
            List<CompositionIssue> cleanupIssues = await CompensatePairAsync(promoted, staged, exception).ConfigureAwait(false);
            if (cleanupIssues.Count != 0)
            {
                throw new CompositionPreRunRefusalException([
                    new CompositionIssue(CompositionRunIssueCodes.AbIntermediateCommitFailed,
                        $"The loose delivery failed ({exception.GetType().Name}): {exception.Message}"),
                    .. cleanupIssues,
                ]);
            }
            if (intermediateFailureCode is not null &&
                (exception is IOException or UnauthorizedAccessException or ArgumentException))
            {
                throw CreateIntermediateRefusal(intermediateFailureCode,
                    "The mandatory intermediate could not be published", exception);
            }
            throw;
        }
    }

    private void EnsurePairIntermediateDestinations(string primaryFileName,
        IReadOnlyList<CompositionOutputBundleCommitArtifact> artifacts)
    {
        HashSet<string> names = new(StringComparer.OrdinalIgnoreCase) { primaryFileName };
        foreach (CompositionOutputBundleCommitArtifact artifact in artifacts)
        {
            if (!names.Add(artifact.SuggestedFileName))
            {
                throw new IOException("Additional outputs require distinct destinations.");
            }
            try
            {
                string path = RootedPathGuard.ResolveFileNameUnderRoot(artifact.SuggestedFileName, _outputRoot);
                EnsurePairDestinationCanCommit(path, "intermediate");
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
            {
                throw CreateIntermediateRefusal("ab-merge.intermediate.destination-refused",
                    "The mandatory intermediate could not be published", exception);
            }
        }
    }

    private async ValueTask StagePairFileAsync(string fileName, ReadOnlyMemory<byte> bytes, bool isIntermediate,
        List<(string Staged, string Destination, byte[]? Previous)> staged, CancellationToken cancellationToken)
    {
        string destination = RootedPathGuard.ResolveFileNameUnderRoot(fileName, _outputRoot);
        byte[]? previous = isIntermediate && File.Exists(destination)
            ? await File.ReadAllBytesAsync(destination, cancellationToken).ConfigureAwait(false)
            : null;
        string temporaryPath = TemporaryPath();
        staged.Add((temporaryPath, destination, previous));
        await WriteStagedFileAsync(temporaryPath, bytes, cancellationToken).ConfigureAwait(false);
    }

    private void EnsurePublishedIntermediatesDoNotAliasPrimary(string primaryPath,
        List<(string Destination, byte[]? Previous)> promoted)
    {
        // A short-name alias can first appear when an intermediate is promoted.
        foreach ((string intermediatePath, byte[]? _) in promoted)
        {
            if (RefersToSameFile(primaryPath, intermediatePath))
            {
                throw new CompositionPreRunRefusalException([
                    new CompositionIssue(CompositionRunIssueCodes.AbIntermediatePathCollision,
                        $"The primary destination aliases the published intermediate '{intermediatePath}'."),
                ]);
            }
        }
    }

    private async ValueTask<List<CompositionIssue>> CompensatePairAsync(
        List<(string Destination, byte[]? Previous)> promoted,
        List<(string Staged, string Destination, byte[]? Previous)> staged, Exception exception)
    {
        List<CompositionIssue> cleanupIssues = [];
        foreach ((string path, byte[]? previous) in promoted.AsEnumerable().Reverse()
            .Concat(staged.Select(static entry => (entry.Staged, (byte[]?)null))))
        {
            try
            {
                if (previous is null)
                {
                    DeleteFile(path);
                }
                else
                {
                    // Reuse the atomic single-file writer to restore an overwritten intermediate.
                    _ = await CommitAsync(Path.GetFileName(path), previous, CancellationToken.None).ConfigureAwait(false);
                }
            }
            catch (Exception cleanupException) when (cleanupException is IOException or UnauthorizedAccessException)
            {
                exception.Data[$"OutputPairCleanupFailure:{path}"] = cleanupException;
                cleanupIssues.Add(new CompositionIssue(CompositionRunIssueCodes.AbIntermediateCleanupFailed,
                    $"Output cleanup failed; leftover path '{path}' ({cleanupException.GetType().Name})."));
            }
        }
        return cleanupIssues;
    }

    internal static CompositionPreRunRefusalException CreateIntermediateRefusal(string code, string reason, Exception exception)
    {
        return new CompositionPreRunRefusalException([
            new CompositionIssue(code, $"{reason} ({exception.GetType().Name}): {exception.Message}"),
        ]);
    }

    private void EnsurePairDestinationCanCommit(string path, string role)
    {
        if (Directory.Exists(path) || (!_overwrite && File.Exists(path)))
        {
            throw new IOException($"The {role} output destination cannot be replaced.");
        }
        if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0)
        {
            throw new UnauthorizedAccessException($"A read-only {role} output cannot be replaced.");
        }
    }
}
