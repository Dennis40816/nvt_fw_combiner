namespace NvtFwCombiner.Application.Authoring;

/// <summary>One stable issue produced while loading a Saved Rule draft.</summary>
public sealed record SavedRuleValidationIssue(
    string Code,
    string Message,
    string Path);

/// <summary>One typed draft projected for Saved Rule v2 inspection.</summary>
public sealed record SavedRuleV2DraftLoadResult<TDraft>(
    TDraft? Draft,
    SavedRuleParentIdentity? ParentBinding,
    SavedRuleExecutionIdentity? ExecutionIdentity,
    IReadOnlyList<SavedRuleValidationIssue> Issues)
    where TDraft : class
{
    /// <summary>True only when the exact Parent and typed draft were resolved.</summary>
    public bool IsValid =>
        Draft is not null &&
        ParentBinding is not null &&
        ExecutionIdentity is not null &&
        Issues.Count == 0;
}

/// <summary>One fully admitted Saved Rule v2 document inspection.</summary>
public sealed record SavedRuleV2InspectionResult(
    SavedRuleExecutionIdentity? Identity,
    GeneralMappingDraftState? Mappings,
    IReadOnlyList<SavedRuleValidationIssue> Issues)
{
    /// <summary>True only when exact Parent admission produced mappings.</summary>
    public bool IsValid => Identity is not null && Mappings is not null && Issues.Count == 0;
}
