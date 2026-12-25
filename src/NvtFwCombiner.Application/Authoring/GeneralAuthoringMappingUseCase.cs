using System.Diagnostics.CodeAnalysis;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Authoring;

/// <summary>Owns parsed Customized Merge mapping drafts.</summary>
public static class GeneralAuthoringMappingUseCase
{
    /// <summary>Report reason shared by manual UI and CLI mappings.</summary>
    public const string DefaultMappingReason = "Copy explicit Customized Merge mapping.";

    /// <summary>Parses one Customized Merge authoring row through the canonical mapping policy.</summary>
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
        ArgumentException.ThrowIfNullOrWhiteSpace(mappingId);
        if (!AuthoringByteRangeCodec.TryParseStartAndLength(
                sourceStart, length, out ByteRange sourceRange, out AuthoringRangeTextIssue? issue) ||
            !AuthoringByteRangeCodec.TryParseStartAndLength(targetStart, length, out ByteRange targetRange, out issue))
        {
            return new(mappingId, null, new AuthoringMappingIssue(AuthoringMappingIssueCodes.RangeInvalid, issue!.Message));
        }

        try
        {
            return new(mappingId, new GeneralMappingDraftRow(
                mappingId, filePath, sourceRange, targetRange, alignment, reason ?? DefaultMappingReason,
                provenance, GeneralMappingFileRangePreset.SourceSlice, acceptedFileStamp), null);
        }
        catch (ArgumentException exception)
        {
            return new(mappingId, null, new AuthoringMappingIssue(AuthoringMappingIssueCodes.MappingInvalid, exception.Message));
        }
    }

    /// <summary>Creates one typed Customized Merge mapping draft.</summary>
    public static bool TryCreateGeneralMergeAuthoringDraft(
        IReadOnlyList<AuthoringMappingState> states,
        [NotNullWhen(true)] out GeneralMappingDraftState? draft,
        out IReadOnlyList<CompositionIssue> issues)
    {
        ArgumentNullException.ThrowIfNull(states);
        const string code = CompositionPlanningIssueCodes.GeneralMergeRangeInvalid;
        List<CompositionIssue> failures = [];
        foreach (AuthoringMappingState state in states)
        {
            if (!state.IsValid)
            {
                failures.Add(new CompositionIssue(code,
                    $"Customized Merge mapping '{state.MappingId}' is invalid: {state.Issue!.Message}", state.MappingId));
            }
        }

        if (failures.Count == 0)
        {
            try
            {
                draft = new GeneralMappingDraftState(states.Select(static state => state.Mapping!));
                issues = [];
                return true;
            }
            catch (ArgumentException exception)
            {
                failures.Add(new CompositionIssue(code, exception.Message, "mapping"));
            }
        }

        draft = null;
        issues = failures;
        return false;
    }
}
