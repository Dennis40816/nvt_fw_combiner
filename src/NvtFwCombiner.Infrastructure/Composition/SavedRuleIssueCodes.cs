namespace NvtFwCombiner.Infrastructure.Composition;

/// <summary>Stable Saved Rule validation issue codes used by Bootstrap CLI contracts.</summary>
internal static class SavedRuleIssueCodes
{
    public const string FileNotFound = "saved-rule.file-not-found";
    public const string JsonInvalid = "saved-rule.json.invalid";
    public const string FileReadFailed = "saved-rule.file-read-failed";
    public const string SchemaVersionUnsupported =
        "saved-rule.schema-version.unsupported";
    public const string V2ContractInvalid = "saved-rule.v2.contract-invalid";
    public const string V3ContractInvalid = "saved-rule.v3.contract-invalid";
    public const string IcUnavailable = "saved-rule.ic.unavailable";
    public const string V2ParentNarrowingInvalid =
        "saved-rule.v2.parent-narrowing-invalid";
    public const string ProcessorDependencyUnsupported =
        "saved-rule.processor-dependency.unsupported";
    public const string MappingRowInvalid = "saved-rule.mapping-row.invalid";
    public const string MappingRowTargetRegionUnsupported =
        "saved-rule.mapping-row.target-region-unsupported";
    public const string MappingRowOverlapPolicyUnsupported =
        "saved-rule.mapping-row.overlap-policy-unsupported";
    public const string OperationFragmentKindUnsupported =
        "saved-rule.operation-fragment.kind-unsupported";
    public const string StringRequired = "saved-rule.string.required";
    public const string RangeInvalid = "saved-rule.range.invalid";
    public const string RangeOverflow = "saved-rule.range.overflow";
    public const string IntegerNegative = "saved-rule.integer.negative";
    public const string IntegerPositive = "saved-rule.integer.positive";
}
