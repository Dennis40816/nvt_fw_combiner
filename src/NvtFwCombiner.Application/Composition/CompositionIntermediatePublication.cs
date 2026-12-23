// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Publishes a primary output together with its required artifacts.</summary>
internal static class CompositionIntermediatePublication
{
    internal static CompositionRefusal? RefuseEqualNames(CompositionOutputBundleCommitArtifact? intermediate, string outputFileName)
    {
        return intermediate is not null &&
            StringComparer.OrdinalIgnoreCase.Equals(outputFileName, intermediate.SuggestedFileName)
            ? new CompositionRefusal([
                new CompositionIssue(CompositionRunIssueCodes.AbIntermediatePathCollision,
                    "The primary override and mandatory Dummy intermediate must have distinct filenames."),
            ])
            : null;
    }

    internal static async ValueTask<(CompositionOutputCommitReceipt? Receipt, CompositionRefusal? Refusal)> CommitAsync(
        ICompositionOutputWriter? outputWriter,
        string fileName,
        ReadOnlyMemory<byte> outputBytes,
        CompositionAdditionalDeliveryPlan? delivery,
        ReadOnlyMemory<byte> deliveryBytes,
        CompositionOutputBundleCommitArtifact? intermediate,
        CancellationToken cancellationToken)
    {
        if (outputWriter is not ICompositionOutputBundleWriter writer)
        {
            return (null, new CompositionRefusal([
                new CompositionIssue(CompositionRunIssueCodes.OutputArtifactWriterUnavailable,
                    "The required output artifacts need a writer that stages their complete delivery."),
            ]));
        }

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

        return await writer.CommitBundleAsync(fileName, outputBytes, artifacts, cancellationToken).ConfigureAwait(false);
    }
}
