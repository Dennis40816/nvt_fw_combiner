namespace NvtFwCombiner.Application.VendorOptions;

/// <summary>Stable issue codes for vendor option selection and editing.</summary>
public static class VendorOptionsIssueCodes
{
    /// <summary>The enabled vendor footer requires a selected method.</summary>
    public const string MethodRequired = "vendor-options.method-required";

    /// <summary>The selected vendor setting cannot be changed.</summary>
    public const string ReadOnly = "vendor-options.read-only";

    /// <summary>The selected vendor capability is unavailable.</summary>
    public const string Unavailable = "vendor-options.unavailable";

    /// <summary>The selected value is not a declared vendor choice.</summary>
    public const string UnknownChoice = "vendor-options.unknown-choice";

    /// <summary>The requested vendor capability or setting is unknown.</summary>
    public const string UnknownSetting = "vendor-options.unknown-setting";

    /// <summary>The requested vendor is unknown.</summary>
    public const string UnknownVendor = "vendor-options.unknown-vendor";
}
