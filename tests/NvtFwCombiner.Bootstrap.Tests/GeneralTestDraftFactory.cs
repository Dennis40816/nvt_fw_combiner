using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Creates canonical typed General drafts for focused test scenarios.</summary>
internal static class GeneralTestDraftFactory
{
    internal static GeneralMergeDraftState CreateMergeDraft(
        string outputLength,
        IReadOnlyList<AuthoringMappingState> mappings,
        string? outputFillByte = null)
    {
        GeneralMergeDraftPreparation result = GeneralMergeAuthoringUseCase.PrepareDraft(outputLength, outputFillByte, mappings);
        return result.Draft ?? throw new InvalidOperationException(
            string.Join("; ", result.Issues.Select(static issue => issue.Message)));
    }
}
