using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests;

internal static class GeneralWorkflowTestSupport
{
    internal static async ValueTask<CompositionRunResult> RunGeneralMergeAsync(
        CanonicalTestContext canonical,
        string icId,
        GeneralMergeDraftState draft,
        bool build,
        CancellationToken cancellationToken,
        string? outputPath = null)
    {
        GeneralAuthoringSessionPreparation prepared =
            await PrepareGeneralMergeAsync(
                canonical,
                icId,
                draft,
                cancellationToken).ConfigureAwait(false);
        GeneralAuthoringSessionPreparation accepted = prepared.Succeeded
            ? prepared
            : throw new InvalidOperationException(
                CompositionExecutionTestSupport.FormatIssues(prepared.Issues));

        return Assert.IsType<CompositionRunResult>(await CompositionExecutionTestSupport.Create(canonical)
            .ExecuteAsync(
                new AcceptedCompositionExecutionRequest(
                    accepted.AcceptedSession!,
                    CompositionExecutionTestSupport.Destination(build, outputPath, accepted.AcceptedSession!)),
                new CompositionRunProgressFeed(),
                cancellationToken).ConfigureAwait(false));
    }

    internal static ValueTask<GeneralAuthoringSessionPreparation> PrepareGeneralMergeAsync(
        CanonicalTestContext canonical,
        string icId,
        GeneralMergeDraftState draft,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(draft);
        return canonical.GeneralAuthoring
            .PrepareMergeSessionAsync(
            new AuthoringSessionState(ExperienceIds.GeneralMerge),
            icId,
            draft,
            cancellationToken);
    }
}
