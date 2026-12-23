// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Publishes a primary output together with its required artifacts.</summary>
internal static class CompositionIntermediatePublication
{
    internal static void RefuseEqualNames(CompositionOutputBundleCommitArtifact? intermediate, string outputFileName)
    {
        if (intermediate is not null &&
            StringComparer.OrdinalIgnoreCase.Equals(outputFileName, intermediate.SuggestedFileName))
        {
            throw new CompositionPreRunRefusalException([
                new CompositionIssue(CompositionRunIssueCodes.AbIntermediatePathCollision,
                    "The primary override and mandatory Dummy intermediate must have distinct filenames."),
            ]);
        }
    }

    internal static ValueTask<CompositionOutputCommitReceipt> CommitAsync(
        ICompositionOutputWriter? outputWriter,
        string fileName,
        ReadOnlyMemory<byte> outputBytes,
        CompositionAdditionalDeliveryPlan? delivery,
        ReadOnlyMemory<byte> deliveryBytes,
        CompositionOutputBundleCommitArtifact? intermediate,
        CancellationToken cancellationToken)
    {
        ICompositionOutputBundleWriter writer = outputWriter as ICompositionOutputBundleWriter ??
            throw new CompositionPreRunRefusalException([
                new CompositionIssue(CompositionRunIssueCodes.OutputArtifactWriterUnavailable,
                    "The required output artifacts need a writer that stages their complete delivery."),
            ]);
        List<CompositionOutputBundleCommitArtifact> artifacts = [];
        if (delivery is not null)
        {
            artifacts.Add(new(CompositionOutputBundleCommitArtifact.AdditionalDeliveryRole,
                delivery.DeliveryKind, delivery.FileName, deliveryBytes));
        }
        if (intermediate is not null)
        {
            artifacts.Add(intermediate);
        }

        return writer.CommitBundleAsync(fileName, outputBytes, artifacts, cancellationToken);
    }
}
