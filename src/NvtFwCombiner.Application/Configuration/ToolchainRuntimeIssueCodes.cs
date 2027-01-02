namespace NvtFwCombiner.Application.Configuration;

/// <summary>Stable issue codes for toolchain runtime inspection and trust verification.</summary>
public static class ToolchainRuntimeIssueCodes
{
    /// <summary>The bundled runtime is unavailable.</summary>
    public const string RuntimeBundledMissing = "runtime.bundled.missing";

    /// <summary>The runtime candidate could not be inspected.</summary>
    public const string RuntimeCandidateInspectFailed = "runtime.candidate.inspect-failed";

    /// <summary>The runtime or tool is not a valid PE image.</summary>
    public const string RuntimeImageMalformed = "runtime.image.malformed";

    /// <summary>The approved tool required to inspect runtime compatibility is unavailable.</summary>
    public const string RuntimeToolMissing = "runtime.tool.missing";

    /// <summary>The runtime trust probe could not complete.</summary>
    public const string RuntimeTrustProbeFailed = "runtime.trust.probe-failed";

    /// <summary>Runtime signature revocation information is unavailable.</summary>
    public const string RuntimeTrustRevocationUnavailable = "runtime.trust.revocation-unavailable";

    /// <summary>A private runtime trust-probe directory could not be acquired.</summary>
    public const string RuntimeTrustStagingFailed = "runtime.trust.staging-failed";

    /// <summary>The runtime trust probe exceeded its timeout.</summary>
    public const string RuntimeTrustTimeout = "runtime.trust.timeout";
}
