using System.Text.Json.Serialization;

namespace NvtFwCombiner.Application.Authoring;

/// <summary>Execution-captured current parent evidence, separate from the rule's recorded parent.</summary>
public sealed partial record GeneralAuthoringAdmissionResult
{
    /// <summary>The current parent admitted for execution when it differs from the recorded parent.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SavedRuleParentIdentity? ExecutingParent { get; private init; }

    internal GeneralAuthoringAdmissionResult WithExecutingParent(SavedRuleParentIdentity? current)
    {
        return this with
        {
            ExecutingParent = IsAdmitted && SavedRule is not null && SavedRule.Parent != current
                ? current
                : null,
        };
    }
}

/// <summary>Durable Application report projection of the separately captured executing parent.</summary>
public sealed partial record GeneralAuthoringAdmissionSummary
{
    /// <summary>Current parent captured by admission; absent for exact-current and historical reports.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SavedRuleParentIdentity? ExecutingParent { get; }
}
