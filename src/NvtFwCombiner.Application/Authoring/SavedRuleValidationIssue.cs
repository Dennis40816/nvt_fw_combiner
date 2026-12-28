namespace NvtFwCombiner.Application.Authoring;

/// <summary>One stable issue produced while loading a Saved Rule draft.</summary>
public sealed record SavedRuleValidationIssue(
    string Code,
    string Message,
    string Path);
