// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

internal sealed partial class CompositionExecutionExperience
{
    private async ValueTask<CompositionIssue[]> CheckBuildSelectedFilesAsync(
        AcceptedCompositionExecutionRequest request,
        IReadOnlyList<InputArtifactBinding> bindings,
        IReadOnlyList<CompositionIssue>? advisoryIssues,
        CancellationToken cancellationToken)
    {
        if (!request.Build)
        {
            return [.. advisoryIssues ?? []];
        }
        if (request.AcceptedSession.WorkflowId is
            ExperienceIds.StandardMerge or ExperienceIds.AbMerge or ExperienceIds.CtrlRamReplace)
        {
            await AcceptedSessionCompositionExecution.VerifySelectedFilesAsync(
                bindings, _contentInspector, cancellationToken).ConfigureAwait(false);
        }
        return request.AcceptedSession.WorkflowId == ExperienceIds.GeneralMerge
            ? [.. advisoryIssues ?? [],
                .. await AcceptedSessionCompositionExecution.WarnChangedGeneralSelectionsAsync(
                    CreateGeneralSelectionCheckBindings(request, bindings), _contentInspector, cancellationToken)
                    .ConfigureAwait(false)]
            : [.. advisoryIssues ?? []];
    }

    private static InputArtifactBinding[] CreateGeneralSelectionCheckBindings(
        AcceptedCompositionExecutionRequest request, IReadOnlyList<InputArtifactBinding> bindings)
    {
        AcceptedGeneralExecutionPlan plan = request.AcceptedSession.ExactCapability?.GeneralExecutionPlan ??
            throw new InvalidOperationException("General selection checks require the accepted mapping plan.");
        Dictionary<string, InputArtifactBinding> bySpace = bindings.ToDictionary(
            static binding => binding.AddressSpaceId, StringComparer.Ordinal);
        // Keep the execution bindings unchanged. The accepted plan owns the row-to-space association.
        return [.. plan.InputBindings.Select(row =>
        {
            InputArtifactBinding accepted = bySpace[row.AddressSpaceId];
            return new InputArtifactBinding(accepted.AddressSpaceId, row.BindingId, accepted.ArtifactId,
                acceptedContentStamp: accepted.AcceptedContentStamp);
        })];
    }
}
