using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Metadata;

namespace NvtFwCombiner.Application.Tests.Capabilities;

public sealed partial class CapabilityActionReadinessTests
{
    /// <summary>The whole compiled blocker sequence is fixed: dimension first, then subject.</summary>
    [Fact]
    public void CompiledBlockersKeepOneOrderForBuildAndPreview()
    {
        CapabilityActionReadinessSnapshot result = CapabilityActionReadinessResolver.Resolve(
            Admission(
                authoring: CapabilityAuthoringAvailability.Unavailable,
                executionAdmitted: false),
            [
                Child("zeta", ResolvedChildReadiness.Blocked, "input.invalid"),
                Child("delta", ResolvedChildReadiness.PendingInput),
                Child("alpha", ResolvedChildReadiness.Blocked, "input.invalid"),
                Child("beta", ResolvedChildReadiness.PendingInput),
            ],
            Runtime(
                RuntimeDependencyEntry.Blocked("second", "tool", "runtime.missing", "Second is unavailable."),
                RuntimeDependencyEntry.Blocked("first", "tool", "runtime.missing", "First is unavailable.")),
            currentRuntimeDependencyGeneration: 1);

        Assert.Equal(
            [
                (CapabilityActionReadinessIssueCodes.AuthoringUnavailable, "route-ctrlram"),
                (CapabilityActionReadinessIssueCodes.ExecutionNotAdmitted, "route-ctrlram"),
                (CapabilityActionReadinessIssueCodes.InputBlocked, "alpha"),
                (CapabilityActionReadinessIssueCodes.InputBlocked, "zeta"),
                (CapabilityActionReadinessIssueCodes.InputPending, "beta"),
                (CapabilityActionReadinessIssueCodes.InputPending, "delta"),
                (CapabilityActionReadinessIssueCodes.RuntimeDependencyBlocked, "first:tool"),
                (CapabilityActionReadinessIssueCodes.RuntimeDependencyBlocked, "second:tool"),
            ],
            result.Build.Blockers.Select(static blocker => (blocker.Code, blocker.SubjectId)));
        Assert.Equal(
            [
                (CapabilityActionReadinessIssueCodes.AuthoringUnavailable, "route-ctrlram"),
                (CapabilityActionReadinessIssueCodes.InputPending, "beta"),
                (CapabilityActionReadinessIssueCodes.InputPending, "delta"),
            ],
            result.Preview.Blockers.Select(static blocker => (blocker.Code, blocker.SubjectId)));
        Assert.Equal(
            [
                (CapabilityActionReadinessIssueCodes.AuthoringUnavailable, "route-ctrlram"),
                (CapabilityActionReadinessIssueCodes.InputPending, "beta"),
                (CapabilityActionReadinessIssueCodes.InputPending, "delta"),
                (CapabilityActionReadinessIssueCodes.RuntimeDependencyBlocked, "first:tool"),
                (CapabilityActionReadinessIssueCodes.RuntimeDependencyBlocked, "second:tool"),
            ],
            CapabilityActionReadinessResolver.RequireRuntimeDependenciesForPreview(result)
                .Preview.Blockers.Select(static blocker => (blocker.Code, blocker.SubjectId)));
    }
}
