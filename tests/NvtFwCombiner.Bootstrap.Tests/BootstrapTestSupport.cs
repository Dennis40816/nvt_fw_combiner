using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Creates shared diagnostic policies and accepted build requests.</summary>
internal static class BootstrapTestSupport
{
    /// <summary>Retains route facts while marking every publication as test-only.</summary>
    internal static CanonicalCapabilityPolicySnapshot DiagnosticPolicy(CanonicalCapabilityPolicySnapshot policy)
    {
        return policy with
        {
            Routes = [.. policy.Routes.Select(static row => row with
            {
                Publication = new PinnedCapabilityDecision<CapabilityPublicationStatus>(row.Publication.DecisionId,
                    row.Identity.RouteId, row.CapabilityFingerprint, CapabilityPublicationStatus.TestOnly,
                    row.Publication.SourceReference),
            })],
        };
    }

    /// <summary>Builds the accepted session with its exact action readiness.</summary>
    internal static AcceptedCompositionExecutionRequest CreateBuildRequest(
        ActiveSessionSnapshot session,
        CapabilityActionReadinessSnapshot readiness,
        string outputPath)
    {
        return new AcceptedCompositionExecutionRequest(
            session,
            new RunDestination.Loose(OutputTarget.FromPath(outputPath)),
            actionReadiness: readiness);
    }
}
