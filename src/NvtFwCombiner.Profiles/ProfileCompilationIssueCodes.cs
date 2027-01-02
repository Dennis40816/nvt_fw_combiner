namespace NvtFwCombiner.Profiles;

/// <summary>Stable profile compilation and admission issue codes.</summary>
public static class ProfileCompilationIssueCodes
{
    /// <summary>The selection belongs to a stale profile publication.</summary>
    public const string SelectionStale = "profile.v2.selection.stale";
    internal const string RetiredExperience = "profile.v2.plan.retired-experience";
    internal const string VersionSourceEnvelopeNotAdmitted = "profile.v2.compile.version-source-envelope-not-admitted";

    /// <summary>The requested inputs are invalid for the selected plan.</summary>
    public const string InputSelectionInvalid = "profile.v2.plan.input-selection-invalid";

    /// <summary>The selected view cannot authorize the requested operation.</summary>
    public const string InvalidView = "profile.v2.plan.invalid-view";

    /// <summary>Plan operations overlap outside the declared policy.</summary>
    public const string OperationOverlap = "profile.v2.plan.operation-overlap";

    /// <summary>The route does not declare the requested runtime specialization.</summary>
    public const string RuntimeSpecializationNotDeclared = "profile.ic.runtime-specialization.not-declared";
}
