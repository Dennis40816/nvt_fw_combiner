using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Authoring;

/// <summary>Owns typed Customized Merge initializer and draft authoring.</summary>
public static class GeneralMergeAuthoringUseCase
{
    /// <summary>Prepares a draft while retaining initializer and mapping refusals.</summary>
    public static GeneralMergeDraftPreparation PrepareDraft(
        string? outputLength,
        string? outputFillByte,
        IReadOnlyList<AuthoringMappingState> states)
    {
        _ = new GeneralMergeInitializerInput(outputLength, outputFillByte).TryResolve(
            out GeneralMergeOutputInitializer? initializer, out CompositionIssue? initializerIssue);
        _ = GeneralAuthoringMappingUseCase.TryCreateGeneralMergeAuthoringDraft(
            states, out GeneralMappingDraftState? mappings, out IReadOnlyList<CompositionIssue> draftIssues);
        return new GeneralMergeDraftPreparation(initializer, initializerIssue, mappings, draftIssues);
    }

    /// <summary>Gets the deterministic default output filename.</summary>
    public static string GetDefaultOutputFileName(string icId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(icId);
        return $"{icId.ToLowerInvariant()}-{ExperienceIds.GeneralMerge}.bin";
    }
}
