// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Ports;

namespace NvtFwCombiner.Infrastructure.Files;

internal sealed partial class ProtectedCompositionDestinationProvider
{
    private static AtomicBundlePlannedArtifact[] CreatePlannedArtifacts(CompositionExecutionDestinationRequest request)
    {
        List<AtomicBundlePlannedArtifact> artifacts = [];
        if (request.BundleDelivery?.AdditionalDelivery is { } additional)
        {
            artifacts.Add(new(CompositionOutputBundleCommitArtifact.AdditionalDeliveryRole,
                additional.DeliveryKind, additional.FileName));
        }
        if (request.Intermediate is { } intermediate)
        {
            artifacts.Add(new(intermediate.Role, intermediate.BindingId, intermediate.SuggestedFileName));
        }
        return [.. artifacts];
    }

    private static (string? Path, CompositionRefusal? Refusal) EnsureIntermediateDestination(
        CompositionExecutionDestinationRequest request,
        List<ProtectedPathGuard.ProtectedPath> protectedPaths)
    {
        if (request.Intermediate is not { } intermediate) { return (null, null); }
        try
        {
            AtomicBundlePathRules.EnsureWindowsName(intermediate.SuggestedFileName, "Intermediate filename", nameof(request));
            if (request.BundleDelivery is { } bundle)
            {
                return AtomicBundlePathRules.IntermediateNameConflict(bundle, intermediate.SuggestedFileName) is { } conflict
                    ? throw new ArgumentException(conflict.Message)
                    : (null, null);
            }
            string path = ProtectedPathGuard.CombineFullPath(request.OutputDirectory, intermediate.SuggestedFileName);
            ProtectedPathGuard.EnsureDoesNotAlias(path, "Intermediate output", protectedPaths, nameof(request));
            return (path, null);
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException)
        {
            return (null, AtomicFileCompositionOutputWriter.CreateIntermediateRefusal("ab-merge.intermediate.destination-refused",
                "The mandatory intermediate destination failed protection checks", exception));
        }
    }

    private sealed partial class ProtectedCompositionOutputWriter
    {
        public async ValueTask<(CompositionOutputCommitReceipt? Receipt, CompositionRefusal? Refusal)> CommitBundleAsync(string fileName,
            ReadOnlyMemory<byte> outputBytes, IReadOnlyList<CompositionOutputBundleCommitArtifact> additionalArtifacts,
            CancellationToken cancellationToken)
        {
            (string? primary, CompositionRefusal? refusal) = EnsurePrimaryOutputPath(fileName);
            if (primary is null)
            {
                return (null, refusal);
            }

            foreach (CompositionOutputBundleCommitArtifact artifact in additionalArtifacts)
            {
                (string? path, refusal) = EnsurePrimaryOutputPath(artifact.SuggestedFileName);
                if (path is null)
                {
                    return (null, refusal);
                }

                ProtectedPathGuard.EnsureDoesNotAlias(path, "Intermediate output",
                    [new ProtectedPathGuard.ProtectedPath(primary, "primary output")], nameof(additionalArtifacts));
            }
            return await _inner.CommitBundleAsync(fileName, outputBytes, additionalArtifacts, cancellationToken).ConfigureAwait(false);
        }
    }
}
