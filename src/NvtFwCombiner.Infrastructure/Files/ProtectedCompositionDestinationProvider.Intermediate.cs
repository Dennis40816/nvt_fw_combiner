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

    private static string? EnsureIntermediateDestination(CompositionExecutionDestinationRequest request,
        List<ProtectedPathGuard.ProtectedPath> protectedPaths)
    {
        if (request.Intermediate is not { } intermediate) { return null; }
        try
        {
            AtomicBundlePathRules.EnsureWindowsName(intermediate.SuggestedFileName, "Intermediate filename", nameof(request));
            if (request.BundleDelivery is { } bundle)
            {
                return AtomicBundlePathRules.IntermediateNameConflict(bundle, intermediate.SuggestedFileName) is { } conflict
                    ? throw new ArgumentException(conflict.Message)
                    : null;
            }
            string path = ProtectedPathGuard.CombineFullPath(request.OutputDirectory, intermediate.SuggestedFileName);
            ProtectedPathGuard.EnsureDoesNotAlias(path, "Intermediate output", protectedPaths, nameof(request));
            return path;
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException)
        {
            throw AtomicFileCompositionOutputWriter.CreateIntermediateRefusal("ab-merge.intermediate.destination-refused",
                "The mandatory intermediate destination failed protection checks", exception);
        }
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
