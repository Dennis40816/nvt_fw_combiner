namespace NvtFwCombiner.Application.Authoring;

/// <summary>Stable issue produced while editable General mapping text becomes a typed row.</summary>
public sealed record AuthoringMappingIssue(string Code, string Message);

/// <summary>Stable issue codes for the shared General mapping authoring seam.</summary>
public static class AuthoringMappingIssueCodes
{
    /// <summary>Start or Length text cannot form the required half-open ranges.</summary>
    public const string RangeInvalid = "authoring.general.mapping.range-invalid";

    /// <summary>The parsed row violates a non-range mapping invariant.</summary>
    public const string MappingInvalid = "authoring.general.mapping.invalid";
}

/// <summary>
/// Immutable editable General mapping state. Adapters retain the text while
/// every valid consumer shares the same typed half-open mapping.
/// </summary>
public sealed record AuthoringMappingState(
    string MappingId,
    GeneralMappingDraftRow? Mapping,
    AuthoringMappingIssue? Issue)
{
    /// <summary>True when this state owns one typed mapping.</summary>
    public bool IsValid => Mapping is not null && Issue is null;
}
