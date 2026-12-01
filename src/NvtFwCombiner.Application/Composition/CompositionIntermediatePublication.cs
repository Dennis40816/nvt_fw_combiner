// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Publishes a primary output together with its required artifacts and types every refusal.</summary>
internal static class CompositionIntermediatePublication
{
    internal static void EnsurePreflight(
        ICompositionOutputCommitPreflight preflight, OutputNameResolution outputName, bool hasIntermediate)
    {
        try
        {
            preflight.EnsureCanCommit(outputName.FileName, outputName.Summary);
        }
        catch (Exception exception) when (hasIntermediate && exception is
            IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw CreateRefusal("ab-merge.intermediate.destination-refused", exception);
        }
    }

    internal static void RefuseEqualNames(CompositionOutputBundleCommitArtifact? intermediate, string outputFileName)
    {
        if (intermediate is not null &&
            StringComparer.OrdinalIgnoreCase.Equals(outputFileName, intermediate.SuggestedFileName))
        {
            throw new CompositionPreRunRefusalException([
                new CompositionIssue("ab-merge.intermediate.path-collision",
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
                new CompositionIssue("output.artifact-writer-unavailable",
                    "The required output artifacts need a writer that stages their complete delivery."),
            ]);
        try
        {
            return await writer.CommitBundleAsync(
                fileName, outputBytes, CreateArtifacts(delivery, deliveryBytes, intermediate), cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception exception) when (intermediate is not null && exception is
            IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw CreateRefusal("ab-merge.intermediate.commit-failed", exception);
        }
    }

    private static CompositionPreRunRefusalException CreateRefusal(string code, Exception exception)
    {
        return new CompositionPreRunRefusalException([
            new CompositionIssue(code,
                $"The required output pair could not be published ({exception.GetType().Name}): {exception.Message}"),
        ]);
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
