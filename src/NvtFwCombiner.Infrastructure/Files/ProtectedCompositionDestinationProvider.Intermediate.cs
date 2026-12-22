// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Ports;

namespace NvtFwCombiner.Infrastructure.Files;

internal sealed partial class ProtectedCompositionDestinationProvider
{
    private static List<ProtectedPathGuard.ProtectedPath> EnsureIntermediateDestinations(
        CompositionExecutionDestinationRequest request, List<ProtectedPathGuard.ProtectedPath> protectedPaths)
    {
        List<ProtectedPathGuard.ProtectedPath> looseTargets = [];
        foreach (PreparedOutput intermediate in (request.RequiredOutputs ?? []).Where(static output => output.HasFixedName))
        {
            try
            {
                AtomicBundlePathRules.EnsureWindowsName(intermediate.FileName, "Intermediate filename", nameof(request));
                if (request.BundleDelivery is { } bundle)
                {
                    if (AtomicBundlePathRules.IntermediateNameConflict(bundle, intermediate.FileName) is { } conflict)
                    {
                        throw new ArgumentException(conflict.Message);
                    }
                    continue;
                }
                string path = ProtectedPathGuard.CombineFullPath(request.OutputDirectory, intermediate.FileName);
                ProtectedPathGuard.EnsureDoesNotAlias(path, "Intermediate output", protectedPaths, nameof(request));
                looseTargets.Add(new(path, "mandatory intermediate"));
            }
            catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException)
            {
                throw AtomicFileCompositionOutputWriter.CreateIntermediateRefusal("ab-merge.intermediate.destination-refused",
                    "The mandatory intermediate destination failed protection checks", exception);
            }
        }
        return looseTargets;
    }

    private sealed partial class ProtectedCompositionOutputWriter
    {
        public ValueTask<CompositionOutputCommitReceipt> CommitBundleAsync(string fileName,
            ReadOnlyMemory<byte> outputBytes, IReadOnlyList<CompositionOutputBundleCommitArtifact> additionalArtifacts,
            CancellationToken cancellationToken)
        {
            string primary = EnsurePrimaryOutputPath(fileName);
            foreach (CompositionOutputBundleCommitArtifact artifact in additionalArtifacts)
            {
                string path = EnsurePrimaryOutputPath(artifact.SuggestedFileName);
                ProtectedPathGuard.EnsureDoesNotAlias(path, "Intermediate output",
                    [new ProtectedPathGuard.ProtectedPath(primary, "primary output")], nameof(additionalArtifacts));
            }
            return _inner.CommitBundleAsync(fileName, outputBytes, additionalArtifacts, cancellationToken);
        }
    }
}
