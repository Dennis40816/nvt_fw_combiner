// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Infrastructure.Files;

internal sealed partial class ProtectedCompositionDestinationProvider
{
    private static AtomicBundlePlannedArtifact[] CreatePlannedArtifacts(CompositionExecutionDestinationRequest request)
    {
        List<AtomicBundlePlannedArtifact> artifacts = [];
        if (request.BundleDelivery?.AdditionalDelivery is { } additional)
        {
            artifacts.Add(new("additional-delivery", additional.DeliveryKind, additional.FileName));
        }
        if (request.Intermediate is { } intermediate)
        {
            artifacts.Add(new(intermediate.Role, intermediate.BindingId, intermediate.SuggestedFileName));
        }
        return [.. artifacts];
    }

    private static void EnsureIntermediateDestination(CompositionExecutionDestinationRequest request,
        List<ProtectedPathGuard.ProtectedPath> protectedPaths)
    {
        if (request.Intermediate is not { } intermediate) { return; }
        try
        {
            AtomicBundlePathRules.EnsureWindowsName(intermediate.SuggestedFileName, "Intermediate filename", nameof(request));
            if (request.BundleDelivery is not null)
            {
                if (StringComparer.OrdinalIgnoreCase.Equals(request.OutputFileName, intermediate.SuggestedFileName) ||
                    StringComparer.OrdinalIgnoreCase.Equals(request.BundleDelivery.AdditionalDelivery?.FileName, intermediate.SuggestedFileName))
                {
                    throw new ArgumentException("The intermediate must have a distinct output filename.");
                }
                return;
            }
            string path = ProtectedPathGuard.CombineFullPath(request.OutputDirectory, intermediate.SuggestedFileName);
            ProtectedPathGuard.EnsureDoesNotAlias(path, "Intermediate output", protectedPaths, nameof(request));
            if (File.Exists(path) || Directory.Exists(path))
            {
                throw new IOException("The mandatory intermediate already exists; no output may be overwritten implicitly.");
            }
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException)
        {
            throw new CompositionPreRunRefusalException([
                new CompositionIssue("ab-merge.intermediate.destination-refused",
                    $"The mandatory intermediate destination failed protection checks ({exception.GetType().Name})."),
            ]);
        }
    }

    private static ProtectedPathGuard.ProtectedPath[] GetDeliveryProtectedPaths(
        CompositionExecutionDestinationRequest request, List<ProtectedPathGuard.ProtectedPath> protectedPaths)
    {
        return [.. protectedPaths, .. request.Intermediate is not { } intermediate || request.BundleDelivery is not null
            ? Array.Empty<ProtectedPathGuard.ProtectedPath>()
            : [new ProtectedPathGuard.ProtectedPath(
                ProtectedPathGuard.CombineFullPath(request.OutputDirectory, intermediate.SuggestedFileName), "mandatory intermediate")]];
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
            ICompositionOutputBundleWriter writer = _inner as ICompositionOutputBundleWriter ??
                throw new InvalidOperationException("A mandatory intermediate requires the shared transactional output writer.");
            return writer.CommitBundleAsync(fileName, outputBytes, additionalArtifacts, cancellationToken);
        }
    }
}
