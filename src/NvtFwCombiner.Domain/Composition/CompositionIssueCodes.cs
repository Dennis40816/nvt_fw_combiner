namespace NvtFwCombiner.Domain.Composition;

/// <summary>Stable issue codes emitted by the shared composition engine.</summary>
public static class CompositionIssueCodes
{
    /// <summary>The compiled artifact and publication cross the firmware source or IC tree boundary.</summary>
    public const string CapabilityCompilationSourceMismatch = "capability.compilation.source-mismatch";

    /// <summary>A footer execution has no captured run instant.</summary>
    public const string ExecutionVendorFooterTimestampRequired = "execution.vendor-footer.timestamp-required";

    /// <summary>The declared footer calculator refused execution.</summary>
    public const string ExecutionVendorFooterFailed = "execution.vendor-footer.failed";

    /// <summary>Equal non-empty exclusive merge contributors produce usable output with a warning.</summary>
    public const string ExecutionExclusiveMergeEqualValues = "execution.exclusive-merge.equal-values";

    /// <summary>Placed slots contribute different non-0xFF values to the same target address.</summary>
    public const string ExecutionExclusiveMergeOverlap = "execution.exclusive-merge.overlap";

    /// <summary>Required immutable input bytes are missing.</summary>
    public const string InputAddressSpaceMissing = "input.address-space.missing";

    /// <summary>Caller bytes targeted an engine-owned mutable address space.</summary>
    public const string InputMutableAddressSpaceNotAllowed = "execution.input.mutable-not-allowed";

    /// <summary>Caller bytes targeted an undeclared address space.</summary>
    public const string InputAddressSpaceUnknown = "execution.input.address-space-unknown";

    /// <summary>Input bytes do not satisfy the declared address-space length policy.</summary>
    public const string InputAddressSpaceLengthMismatch = "input.address-space.length-mismatch";

    /// <summary>A section source ends before the final byte required by its compiled reads.</summary>
    public const string InputSourceViewIncomplete = "input.source-view.incomplete";

    /// <summary>Input bytes were truncated by an explicitly declared oversize policy.</summary>
    public const string InputAddressSpaceTruncated = "input.address-space.truncated";

    /// <summary>Input bytes cover the declared range but do not match the profile's non-blocking expected artifact lengths.</summary>
    public const string InputAddressSpaceLengthUnexpected = "input.address-space.length-unexpected";

    /// <summary>The requested runtime capacity exceeds the in-memory executor limit.</summary>
    public const string ExecutionCapacityUnsupported = "execution.capacity.unsupported";

    /// <summary>An operation requires an external processor but none was supplied.</summary>
    public const string ExecutionExternalProcessorUnavailable = "execution.external-processor.unavailable";

    /// <summary>An external processor adapter failed while running an operation.</summary>
    public const string ExecutionExternalProcessorFailed = "execution.external-processor.failed";

    /// <summary>An external processor changed the staged byte length.</summary>
    public const string ExecutionExternalProcessorLengthMismatch = "execution.external-processor.length-mismatch";

    /// <summary>An external processor returned bytes that violate a profile-declared output postcondition.</summary>
    public const string ExecutionExternalProcessorPostconditionFailed = "execution.external-processor.postcondition-failed";

    /// <summary>A scalar transform source value did not match its declared expected value.</summary>
    public const string ExecutionScalarTransformExpectedValueMismatch = "execution.scalar-transform.expected-value-mismatch";

    /// <summary>A scalar transform result did not fit the declared unsigned width.</summary>
    public const string ExecutionScalarTransformOverflow = "execution.scalar-transform.overflow";

    internal const string BankReferenceInvalid = "input.bank-reference.invalid";
    /// <summary>The selected map requires a readable Common FW version.</summary>
    public const string CommonFwVersionRequired = "profile.v2.compile.common-fw-version-required";
    /// <summary>The Common FW version is below the selected map minimum.</summary>
    public const string CommonFwVersionBelowMinimum = "profile.v2.compile.common-fw-version-below-minimum";

    /// <summary>The requested map selection is invalid for the declared compilation.</summary>
    public const string MapSelectionInvalid = "profile.v2.compile.map-selection-invalid";

    /// <summary>The compiled context does not provide the required authority.</summary>
    public const string CompilationContextUnsupported = "compilation.context.unsupported";

    /// <summary>The declared vendor footer calculation failed.</summary>
    public const string InputVendorFooterCalculationFailed = "input.vendor-footer.calculation-failed";

    /// <summary>The DP input ends before the LDC source view required by the compiled plan.</summary>
    public const string StandardLdcDpTooShort = "STANDARD_LDC_DP_TOO_SHORT";
}
