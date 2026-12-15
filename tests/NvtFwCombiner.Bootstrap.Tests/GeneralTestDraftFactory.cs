using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Creates canonical typed General drafts for focused test scenarios.</summary>
internal static class GeneralTestDraftFactory
{
    internal static GeneralMergeDraftState CreateMergeDraft(
        string outputLength,
        IReadOnlyList<AuthoringMappingState> mappings,
        string? outputFillByte = null)
    {
        if (!GeneralMergeAuthoringUseCase.TryResolveOutputInitializer(
                outputLength,
                outputFillByte,
                out GeneralMergeInitializer? initializer))
        {
            throw new InvalidOperationException("Test input must contain a valid Customized Merge initializer.");
        }

        GeneralMappingDraftState mappingDraft = GeneralAuthoringMappingUseCase.TryCreateGeneralMergeAuthoringDraft(
                mappings,
                out GeneralMappingDraftState? draft,
                out IReadOnlyList<CompositionIssue> issues)
            ? draft
            : throw new InvalidOperationException(
                string.Join("; ", issues.Select(static issue => issue.Message)));

        return GeneralMergeAuthoringUseCase.CreateDraft(initializer, mappingDraft);
    }
}
