namespace NvtFwCombiner.Infrastructure.Composition;

/// <summary>Stable Saved Rule validation issue codes used by Bootstrap CLI contracts.</summary>
internal static class SavedRuleIssueCodes
{
    public const string FileNotFound = "saved-rule.file-not-found";
    public const string JsonInvalid = "saved-rule.json.invalid";
    public const string FileReadFailed = "saved-rule.file-read-failed";
    public const string SchemaVersionUnsupported =
        "saved-rule.schema-version.unsupported";
    public const string V2Retired = "saved-rule.v2.unsupported";
    public const string V3ContractInvalid = "saved-rule.v3.contract-invalid";
    public const string IcUnavailable = "saved-rule.ic.unavailable";
}
