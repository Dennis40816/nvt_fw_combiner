// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Publishes a primary output together with its required artifacts.</summary>
internal static class CompositionIntermediatePublication
{
    internal static CompositionRefusal? RefuseEqualNames(CompositionOutputSet outputs)
    {
        return outputs.Required.Any(output => output.HasFixedName &&
            StringComparer.OrdinalIgnoreCase.Equals(outputs.Primary.FileName, output.FileName))
            ? new CompositionRefusal([
                new CompositionIssue(CompositionRunIssueCodes.AbIntermediatePathCollision,
                    "The primary override and mandatory Dummy intermediate must have distinct filenames."),
            ])
            : null;
    }

    internal static async ValueTask<(CompositionOutputCommitReceipt? Receipt, CompositionRefusal? Refusal)> CommitAsync(
        ICompositionOutputWriter? outputWriter,
        CompositionOutputSet outputs,
        CancellationToken cancellationToken)
    {
        return outputWriter is ICompositionOutputBundleWriter writer
            ? await writer.CommitBundleAsync(outputs.Primary.FileName, outputs.Primary.RequireBytes(),
                [
                    .. outputs.Required.Select(static output => new CompositionOutputBundleCommitArtifact(
                        output.Role, output.BindingId!, output.FileName, output.RequireBytes())),
                ],
                cancellationToken).ConfigureAwait(false)
            : (null, new CompositionRefusal([
                new CompositionIssue(CompositionRunIssueCodes.OutputArtifactWriterUnavailable,
                    "The required output artifacts need a writer that stages their complete delivery."),
            ]));
    }
}
