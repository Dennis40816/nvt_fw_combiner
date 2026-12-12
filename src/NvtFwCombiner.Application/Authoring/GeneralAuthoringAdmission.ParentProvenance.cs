using System.Text.Json.Serialization;

namespace NvtFwCombiner.Application.Authoring;

/// <summary>Durable Application report projection of the separately captured executing parent.</summary>
public sealed partial record GeneralAuthoringAdmissionSummary
{
    /// <summary>Executing parent when recorded in a historical report.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SavedRuleParentIdentity? ExecutingParent { get; }
}
