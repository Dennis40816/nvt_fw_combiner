using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Capabilities;

/// <summary>Focused workflow disclosure derived from one canonical capability publication.</summary>
public sealed record CapabilityWorkflowReadiness(
    bool IsAvailable,
    bool HasExactRoute,
    CapabilityEvidenceStatus EvidenceStatus,
    string Reason,
    string OpenCondition)
{
    /// <summary>True when the exact route has reviewed golden, alias, or synthetic evidence.</summary>
    public bool HasReviewedEvidence => !IsUnverified;

    /// <summary>Derived verification fact; it never changes authoring or execution admission.</summary>
    public bool IsUnverified => CapabilityWorkflowReadinessProjector.IsUnverified(EvidenceStatus);

    /// <summary>True when authoring is available while its reviewed evidence remains open.</summary>
    public bool IsEvidencePending => IsAvailable && !HasReviewedEvidence;
}

/// <summary>Projects one workflow disclosure from the canonical Support Matrix contract.</summary>
public static class CapabilityWorkflowReadinessProjector
{
    /// <summary>Classifies the resolved policy evidence without storing a second state.</summary>
    public static bool IsUnverified(CapabilityEvidenceStatus evidenceStatus)
    {
        return evidenceStatus switch
        {
            CapabilityEvidenceStatus.ContractOnly or CapabilityEvidenceStatus.Missing => true,
            CapabilityEvidenceStatus.DirectGolden or CapabilityEvidenceStatus.ApprovedAlias or
                CapabilityEvidenceStatus.SyntheticOracle => false,
            _ => throw new ArgumentOutOfRangeException(nameof(evidenceStatus), evidenceStatus, null),
        };
    }

    // The existing route Golden does not contain a standalone NT51951 LDC, and
    // ADR 0090 adopts the selected-LDC preservation proof as provenance only,
    // which certifies no output. Only this
    // execution scope is disclosed as contract-only; the published route
    // evidence of every route, NT51951 included, stays unchanged.
    internal static CapabilityEvidenceStatus ExecutionEvidence(ResolvedCapability capability)
    {
        if (capability.Identity is { IcId: "NT51951", WorkflowId: ExperienceIds.StandardMerge } &&
            capability.CompiledComposition.V2Details.InputContract.Slots.Any(static slot => slot.Role == "ldc"))
        {
            return CapabilityEvidenceStatus.ContractOnly;
        }

        // Owner-certified Golden lengths remain evidence facts, independent of template geometry.
        long? goldenLength = capability.Identity switch
        {
            { IcId: "NT51950", WorkflowId: ExperienceIds.StandardMerge } => 0x40000,
            { IcId: "NT51951", WorkflowId: ExperienceIds.StandardMerge } => 0x80000,
            _ => null,
        };
        return goldenLength is { } length &&
            capability.Evidence.Value is CapabilityEvidenceStatus.DirectGolden or CapabilityEvidenceStatus.ApprovedAlias &&
            capability.CompiledComposition.V2Details.Provenance.Context is
                IPhysicalCompilationContext context &&
            ((context.SourceEnvelope?.ActualSourceLength ?? context.Geometry.CapacityBytes) != length ||
                capability.CompiledComposition.Plan.OutputInitialization.Capacity != length)
            ? CapabilityEvidenceStatus.SyntheticOracle : capability.Evidence.Value;
    }

    /// <summary>Stable report token; verified retains its exact evidence class separately.</summary>
    public static string GetVerificationStatus(CapabilityEvidenceStatus evidenceStatus)
    {
        return IsUnverified(evidenceStatus) ? "unverified" : "verified";
    }

    /// <summary>Discloses only one exact route, without inheriting evidence from sibling routes.</summary>
    public static CapabilityWorkflowReadiness Project(CapabilityRouteResolutionResult resolution)
    {
        ArgumentNullException.ThrowIfNull(resolution);
        return resolution.Succeeded && resolution.Route is { } route
            ? new CapabilityWorkflowReadiness(
                route.Authoring.Value == CapabilityAuthoringAvailability.Available,
                true, route.Evidence.Value,
                $"{route.Publication.Value} / {route.Evidence.Value}",
                "Firmware-owner review and independent output evidence remain separate from local authoring.")
            : Unavailable(resolution.Issue?.Message ?? "The exact route is unavailable.",
                "Select an available exact reference route.");
    }

    /// <summary>
    /// Combines canonical onboarding exposure with exact-route evidence. The row of the selected
    /// exact capability uses its execution evidence, shared with admission and the run summary.
    /// </summary>
    public static CapabilityWorkflowReadiness Project(
        CanonicalSupportMatrixSnapshot? matrix,
        string icId,
        string? workflowId,
        bool authoringExposed,
        string unsupportedReason,
        string openCondition,
        string? routeId = null,
        ResolvedCapability? exactCapability = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(icId);
        ArgumentException.ThrowIfNullOrWhiteSpace(unsupportedReason);
        ArgumentException.ThrowIfNullOrWhiteSpace(openCondition);
        if (workflowId is null || matrix is null)
        {
            return Unavailable(unsupportedReason, openCondition);
        }

        CanonicalSupportMatrixRow[] exactRows =
        [
            .. matrix.Rows.Where(row =>
                StringComparer.Ordinal.Equals(row.Identity.IcId, icId) &&
                StringComparer.Ordinal.Equals(row.Identity.WorkflowId, workflowId) &&
                (routeId is null || StringComparer.Ordinal.Equals(row.Identity.RouteId, routeId))),
        ];
        if (!authoringExposed)
        {
            return new CapabilityWorkflowReadiness(
                false,
                exactRows.Length != 0,
                exactRows.Length == 0
                    ? CapabilityEvidenceStatus.Missing
                    : SummarizeEvidence(
                        [.. exactRows.Select(row => RowEvidence(row, exactCapability))]),
                unsupportedReason,
                openCondition);
        }

        CapabilityEvidenceStatus[] availableEvidence =
        [
            .. exactRows
                .Where(static row => row.Authoring.Value ==
                    CapabilityAuthoringAvailability.Available)
                .Select(row => RowEvidence(row, exactCapability)),
        ];
        if (availableEvidence.Length == 0)
        {
            return new CapabilityWorkflowReadiness(
                true,
                false,
                CapabilityEvidenceStatus.Missing,
                "Authoring is available, but no exact canonical executable route is published for the current IC and workflow.",
                "Publish one owner-reviewed exact route before Preview or Build can be admitted.");
        }

        CapabilityEvidenceStatus evidenceStatus = SummarizeEvidence(availableEvidence);
        bool reviewed = !IsUnverified(evidenceStatus);
        return new CapabilityWorkflowReadiness(
            true,
            true,
            evidenceStatus,
            reviewed
                ? "Direct or owner-approved fact-scoped golden parity is recorded for this workflow."
                : "The workflow is available, but its direct/fact-scoped golden or owner review is not closed.",
            reviewed
                ? "Golden verification does not grant product support; firmware-owner release review remains separate."
                : "Close the current evidence gaps and firmware-owner review; pending evidence alone does not ban authoring.");
    }

    // The page, admission and the run summary read one evidence owner for the selected execution scope.
    private static CapabilityEvidenceStatus RowEvidence(
        CanonicalSupportMatrixRow row,
        ResolvedCapability? exactCapability)
    {
        return exactCapability is not null && row.Identity == exactCapability.Identity
            ? ExecutionEvidence(exactCapability)
            : row.Evidence.Value;
    }

    private static CapabilityEvidenceStatus SummarizeEvidence(
        IReadOnlyList<CapabilityEvidenceStatus> evidence)
    {
        foreach (CapabilityEvidenceStatus status in new[]
                 {
                     CapabilityEvidenceStatus.DirectGolden,
                     CapabilityEvidenceStatus.ApprovedAlias,
                     CapabilityEvidenceStatus.SyntheticOracle,
                     CapabilityEvidenceStatus.ContractOnly,
                     CapabilityEvidenceStatus.Missing,
                 })
        {
            if (evidence.Contains(status))
            {
                return status;
            }
        }

        throw new InvalidOperationException("Canonical evidence uses an unknown status.");
    }

    private static CapabilityWorkflowReadiness Unavailable(
        string reason,
        string openCondition)
    {
        return new CapabilityWorkflowReadiness(
            false,
            false,
            CapabilityEvidenceStatus.Missing,
            reason,
            openCondition);
    }
}

/// <summary>Owner-defined relationship of one IC to a firmware family.</summary>
public enum CapabilityFamilyRelationship
{
    /// <summary>No cross-IC family fact is declared.</summary>
    Standalone,

    /// <summary>All facts in the declared family scope are reusable.</summary>
    PerfectAlias,

    /// <summary>Only the explicitly declared family scope is reusable.</summary>
    PartialAlias,
}

/// <summary>Focused Application contract for owner-defined IC-family disclosure.</summary>
public sealed record CapabilityFamilySummary(
    string? FamilyId,
    CapabilityFamilyRelationship Relationship,
    string? Scope);
