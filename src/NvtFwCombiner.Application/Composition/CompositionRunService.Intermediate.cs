// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

public sealed partial class CompositionRunService
{
    private static void EnsurePreparedArtifactPreflight(
        ICompositionOutputCommitPreflight preflight, OutputNameResolution outputName, bool hasIntermediate)
    {
        try
        {
            preflight.EnsureCanCommit(outputName.FileName, outputName.Summary);
        }
        catch (Exception exception) when (hasIntermediate && exception is
            IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw CreateIntermediateRefusal("ab-merge.intermediate.destination-refused", exception);
        }
    }

    private static CompositionPreRunRefusalException CreateIntermediateRefusal(string code, Exception exception)
    {
        return new CompositionPreRunRefusalException([
            new CompositionIssue(code,
                $"The required output pair could not be published ({exception.GetType().Name}): {exception.Message}"),
        ]);
    }

    private static CompositionOutputBundleCommitArtifact[] CreateCommitArtifacts(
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

    private static async ValueTask<CompositionOutputCommitReceipt> CommitPreparedArtifactsAsync(
        ICompositionOutputBundleWriter writer,
        string fileName,
        ReadOnlyMemory<byte> outputBytes,
        CompositionOutputBundleCommitArtifact[] artifacts,
        bool hasIntermediate,
        CancellationToken cancellationToken)
    {
        try
        {
            return await writer.CommitBundleAsync(fileName, outputBytes, artifacts, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (hasIntermediate && exception is
            IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw CreateIntermediateRefusal("ab-merge.intermediate.commit-failed", exception);
        }
    }
}
