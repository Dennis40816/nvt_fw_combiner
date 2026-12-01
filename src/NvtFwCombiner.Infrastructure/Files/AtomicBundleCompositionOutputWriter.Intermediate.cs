// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Ports;

namespace NvtFwCombiner.Infrastructure.Files;

internal sealed partial class AtomicBundleCompositionOutputWriter
{
    private static void ValidateArtifactPath(string directory, string fileName,
        IReadOnlyList<ProtectedPathGuard.ProtectedPath> protectedPaths, string parameterName, bool isIntermediate)
    {
        try
        {
            string sourcePath = Path.Combine(directory, fileName);
            AtomicBundlePathRules.EnsureSupportedPathLength(sourcePath, "Bundle source path");
            ProtectedPathGuard.EnsureDoesNotAlias(sourcePath, "Bundle source path", protectedPaths, parameterName);
        }
        catch (Exception exception) when (isIntermediate &&
            (exception is IOException or UnauthorizedAccessException or ArgumentException))
        {
            throw AtomicFileCompositionOutputWriter.CreateIntermediateRefusal("ab-merge.intermediate.destination-refused",
                "The mandatory intermediate destination failed protection checks", exception);
        }
    }

    private async ValueTask WriteAdditionalArtifactAsync(string path, CompositionOutputBundleCommitArtifact artifact,
        CancellationToken cancellationToken)
    {
        try
        {
            await _fileWriter.WriteAsync(path, artifact.Bytes, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (StringComparer.Ordinal.Equals(artifact.Role, "intermediate") &&
            (exception is IOException or UnauthorizedAccessException or ArgumentException))
        {
            throw AtomicFileCompositionOutputWriter.CreateIntermediateRefusal("ab-merge.intermediate.commit-failed",
                "The required output pair could not be published", exception);
        }
    }
}
