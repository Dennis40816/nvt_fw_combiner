// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Ports;

namespace NvtFwCombiner.Infrastructure.Files;

internal sealed partial class AtomicBundleCompositionOutputWriter
{
    private CompositionRefusal? ValidateArtifactPath(string directory, string fileName,
        IReadOnlyList<ProtectedPathGuard.ProtectedPath> protectedPaths, string parameterName, bool isIntermediate)
    {
        try
        {
            string sourcePath = Path.Combine(directory, fileName);
            AtomicBundlePathRules.EnsureSupportedPathLength(sourcePath, "Bundle source path");
            IReadOnlyList<ProtectedPathGuard.ProtectedPath> artifactProtectedPaths = isIntermediate
                ? [.. protectedPaths, .. _additionalProtectedPaths]
                : protectedPaths;
            ProtectedPathGuard.EnsureDoesNotAlias(sourcePath, "Bundle source path", artifactProtectedPaths, parameterName);
            return null;
        }
        catch (Exception exception) when (isIntermediate &&
            (exception is IOException or UnauthorizedAccessException or ArgumentException))
        {
            return AtomicFileCompositionOutputWriter.CreateIntermediateRefusal(CompositionOutputIssueCodes.AbIntermediateDestinationRefused,
                "The mandatory intermediate destination failed protection checks", exception);
        }
    }

    private async ValueTask<CompositionRefusal?> WriteAdditionalArtifactAsync(
        string path, CompositionOutputBundleCommitArtifact artifact, CancellationToken cancellationToken)
    {
        try
        {
            await _writeFile(path, artifact.Bytes, cancellationToken).ConfigureAwait(false);
            return null;
        }
        catch (Exception exception) when (StringComparer.Ordinal.Equals(artifact.Role, CompositionOutputBundleCommitArtifact.IntermediateRole) &&
            (exception is IOException or UnauthorizedAccessException or ArgumentException))
        {
            return AtomicFileCompositionOutputWriter.CreateIntermediateRefusal(CompositionRunIssueCodes.AbIntermediateCommitFailed,
                "The required output pair could not be published", exception);
        }
    }
}
