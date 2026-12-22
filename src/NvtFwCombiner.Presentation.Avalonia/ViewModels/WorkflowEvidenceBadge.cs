using NvtFwCombiner.Application.Capabilities;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Projects the existing typed readiness into the shared page-header badge.</summary>
internal sealed record WorkflowEvidenceBadge(string Label, string Tooltip, bool IsGoldenVerified, bool IsReview, bool IsUnavailable)
{
    internal static WorkflowEvidenceBadge From(CapabilityWorkflowReadiness? readiness, ShellTextResources text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return readiness is null
            ? new(string.Empty, string.Empty, false, false, false)
            : new(text.GetWorkflowEvidenceLabel(readiness), text.GetWorkflowEvidenceTooltip(readiness),
                readiness.HasReviewedEvidence, readiness.IsEvidencePending, !readiness.IsAvailable);
    }
}
