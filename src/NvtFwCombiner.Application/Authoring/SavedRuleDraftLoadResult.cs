namespace NvtFwCombiner.Application.Authoring;

/// <summary>One stable issue produced while loading a Saved Rule draft.</summary>
public sealed record SavedRuleValidationIssue(
    string Code,
    string Message,
    string Path);

/// <summary>One fully admitted Saved Rule v2 document inspection.</summary>
public sealed record SavedRuleV2InspectionResult(
    SavedRuleExecutionIdentity? Identity,
    GeneralMappingDraftState? Mappings,
    IReadOnlyList<SavedRuleValidationIssue> Issues)
{
    /// <summary>True only when exact Parent admission produced mappings.</summary>
    public bool IsValid => Identity is not null && Mappings is not null && Issues.Count == 0;
}
