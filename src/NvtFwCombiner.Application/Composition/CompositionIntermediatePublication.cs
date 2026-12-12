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

    internal static async ValueTask<CompositionOutputCommitReceipt> CommitAsync(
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
        return await writer.CommitBundleAsync(
            fileName, outputBytes, CreateArtifacts(delivery, deliveryBytes, intermediate), cancellationToken)
            .ConfigureAwait(false);
    }

    private static CompositionOutputBundleCommitArtifact[] CreateArtifacts(
        CompositionAdditionalDeliveryPlan? delivery,
        ReadOnlyMemory<byte> deliveryBytes,
        CompositionOutputBundleCommitArtifact? intermediate)
    {
        return [
            .. delivery is null ? Array.Empty<CompositionOutputBundleCommitArtifact>() : [
                new CompositionOutputBundleCommitArtifact("additional-delivery",
                    delivery.DeliveryKind, delivery.FileName, deliveryBytes),
            ],
            .. intermediate is null ? Array.Empty<CompositionOutputBundleCommitArtifact>() : [intermediate],
        ];
    }
}
