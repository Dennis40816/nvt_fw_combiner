// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Publishes a primary output together with its required artifacts.</summary>
internal static class CompositionIntermediatePublication
{
    internal static void RefuseEqualNames(CompositionOutputSet outputs)
    {
        if (outputs.Required.Any(output => output.HasFixedName &&
            StringComparer.OrdinalIgnoreCase.Equals(outputs.Primary.FileName, output.FileName)))
        {
            throw new CompositionPreRunRefusalException([
                new CompositionIssue(CompositionRunIssueCodes.AbIntermediatePathCollision,
                    "The primary override and mandatory Dummy intermediate must have distinct filenames."),
            ]);
        }
    }

    internal static ValueTask<CompositionOutputCommitReceipt> CommitAsync(
        ICompositionOutputWriter? outputWriter,
        CompositionOutputSet outputs,
        CancellationToken cancellationToken)
    {
        ICompositionOutputBundleWriter writer = outputWriter as ICompositionOutputBundleWriter ??
            throw new CompositionPreRunRefusalException([
                new CompositionIssue(CompositionRunIssueCodes.OutputArtifactWriterUnavailable,
                    "The required output artifacts need a writer that stages their complete delivery."),
            ]);
        return writer.CommitBundleAsync(outputs.Primary.FileName, outputs.Primary.RequireBytes(),
            [
                .. outputs.Required.Select(static output => new CompositionOutputBundleCommitArtifact(
                    output.Role, output.BindingId!, output.FileName, output.RequireBytes())),
            ],
            cancellationToken);
    }
}
