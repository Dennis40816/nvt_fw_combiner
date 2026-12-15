using System.Diagnostics.CodeAnalysis;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Authoring;

/// <summary>Owns parsed General Merge mapping drafts.</summary>
public static class GeneralAuthoringMappingUseCase
{
    /// <summary>Parses one General Merge authoring row through the canonical mapping policy.</summary>
    public static AuthoringMappingState CreateGeneralMergeAuthoringState(
        string mappingId,
        string filePath,
        string sourceStart,
        string targetStart,
        string length,
        int alignment = 1,
        string? reason = null,
        OperationProvenance? provenance = null,
        FileStamp? acceptedFileStamp = null)
    {
        return AuthoringMappingState.Create(
            mappingId,
            ExplicitMappingOperationKind.CopyRange,
            GeneralMappingSource.File(filePath, acceptedFileStamp),
            sourceStart,
            targetStart,
            length,
            CompositionAddressSpaceIds.OutputImage,
            OverlapPolicy.Reject,
            alignment,
            reason ?? "Copy explicit General Merge mapping.",
            GeneralMergeIds.OutputRegionId,
            provenance,
            GeneralMappingFileRangePreset.SourceSlice);
    }

    /// <summary>Creates one typed General Merge mapping draft.</summary>
    public static bool TryCreateGeneralMergeAuthoringDraft(
        IReadOnlyList<AuthoringMappingState> states,
        [NotNullWhen(true)] out GeneralMappingDraftState? draft,
        out IReadOnlyList<CompositionIssue> issues)
    {
        const ExplicitMappingOperationKind expectedOperationKind = ExplicitMappingOperationKind.CopyRange;
        const string issueCode = CompositionPlanningIssueCodes.GeneralMergeRangeInvalid;
        const string issueLabel = "General Merge mapping";
        List<CompositionIssue> issueList =
        [
            .. states.Where(static state => !state.IsValid).Select(state =>
                new CompositionIssue(
                    issueCode,
                    $"{issueLabel} '{state.MappingId}' is invalid: {state.Issue!.Message}",
                    state.MappingId)),
            .. states.Where(state =>
                    state.IsValid && state.Mapping!.OperationKind != expectedOperationKind)
                .Select(state => new CompositionIssue(
                    issueCode,
                    $"{issueLabel} '{state.MappingId}' must use {expectedOperationKind}.",
                    state.MappingId)),
        ];
        return TryCompleteGeneralMappingDraft(
            [.. states.Where(state =>
                    state.IsValid && state.Mapping!.OperationKind == expectedOperationKind)
                .Select(static state => state.Mapping!)],
            issueList,
            issueCode,
            out draft,
            out issues);
    }

    private static bool TryCompleteGeneralMappingDraft(
        List<GeneralMappingDraftRow> rows,
        List<CompositionIssue> issueList,
        string invalidDraftIssueCode,
        [NotNullWhen(true)] out GeneralMappingDraftState? draft,
        out IReadOnlyList<CompositionIssue> issues)
    {
        if (issueList.Count == 0)
        {
            try
            {
                draft = new GeneralMappingDraftState(rows);
                issues = [];
                return true;
            }
            catch (ArgumentException exception)
            {
                issueList.Add(new CompositionIssue(
                    invalidDraftIssueCode,
                    exception.Message,
                    "mapping"));
            }
        }

        draft = null;
        issues = issueList;
        return false;
    }
}
