using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Projected reference disposition without executing any bytes.</summary>
public enum PlanOnlyCoverageDisposition
{
    /// <summary>Reference bytes remain untouched by an accepted mapping.</summary>
    Kept,

    /// <summary>An accepted mapping plans to replace this reference range.</summary>
    Changed,
}

/// <summary>One coherent range in a plan-only Replace coverage projection.</summary>
public sealed record PlanOnlyCoverageSegment(
    ByteRange Range,
    PlanOnlyCoverageDisposition Disposition,
    string? MappingId);

/// <summary>Explicit non-executing report marker for POSTBUILD-unavailable Preview.</summary>
/// <param name="RequiredStageId">Exact compiled stage id, or null when Parent stage authority is absent.</param>
/// <param name="Blocker">The same highest-priority typed blocker used by Build readiness.</param>
/// <param name="Coverage">Complete projected Kept/Changed reference coverage.</param>
public sealed record GeneralReplaceDiagnosticPreviewSummary(
    string? RequiredStageId,
    CapabilityActionBlocker Blocker,
    IReadOnlyList<PlanOnlyCoverageSegment> Coverage)
{
    /// <summary>Stable report mode that cannot be confused with executable Preview.</summary>
    public string Mode { get; } = "diagnostic-plan-only";

    /// <summary>Required operator-facing statement from the accepted contract.</summary>
    public string Message { get; } =
        "POSTBUILD required but unavailable — plan only; no output was produced.";

    /// <summary>True because this diagnostic exists only for POSTBUILD-dependent targets.</summary>
    public bool PostbuildRequired { get; } = true;

    /// <summary>No output artifact exists for this result.</summary>
    public bool OutputProduced { get; }

    /// <summary>No Header, CRC, hash, or final-output validity is claimed.</summary>
    public bool ClaimsFinalIntegrity { get; }
}
