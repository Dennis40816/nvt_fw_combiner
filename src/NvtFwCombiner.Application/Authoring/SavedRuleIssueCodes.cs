namespace NvtFwCombiner.Application.Authoring;

/// <summary>Stable Saved Rule validation and authoring issue codes shared by typed clients.</summary>
public static class SavedRuleIssueCodes
{
    /// <summary>The Saved Rule destination refers to a selected input BIN.</summary>
    public const string DestinationInput = "saved-rule.destination.input";

    /// <summary>A required Saved Rule slot has no binding.</summary>
    public const string SlotMissing = "saved-rule.slot.missing";

    /// <summary>A required Saved Rule string is missing.</summary>
    public const string StringRequired = "saved-rule.string.required";

    /// <summary>The Saved Rule could not be written.</summary>
    public const string WriteFailed = "saved-rule.write.failed";

    /// <summary>The Saved Rule file was not found.</summary>
    public const string FileNotFound = "saved-rule.file-not-found";

    /// <summary>The Saved Rule JSON is invalid.</summary>
    public const string JsonInvalid = "saved-rule.json.invalid";

    /// <summary>The Saved Rule file could not be read.</summary>
    public const string FileReadFailed = "saved-rule.file-read-failed";

    /// <summary>The Saved Rule schema version is unsupported.</summary>
    public const string SchemaVersionUnsupported =
        "saved-rule.schema-version.unsupported";

    /// <summary>The Saved Rule uses the retired V2 contract.</summary>
    public const string V2Retired = "saved-rule.v2.unsupported";

    /// <summary>The Saved Rule violates the V3 contract.</summary>
    public const string V3ContractInvalid = "saved-rule.v3.contract-invalid";

    /// <summary>The Saved Rule IC does not offer Customized Merge.</summary>
    public const string IcUnavailable = "saved-rule.ic.unavailable";
}
