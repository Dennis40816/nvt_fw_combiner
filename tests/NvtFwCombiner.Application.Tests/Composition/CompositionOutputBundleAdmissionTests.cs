using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.Composition;

/// <summary>Tests fail-closed bundle request option admission.</summary>
public sealed class CompositionOutputBundleAdmissionTests
{
    /// <summary>Any accepted-session publication drift invalidates a prepared bundle admission.</summary>
    [Theory]
    [InlineData("other-workflow", "route", "resolution", 7, "capability", "compilation", true, true)]
    [InlineData("workflow", "other-route", "resolution", 7, "capability", "compilation", true, true)]
    [InlineData("workflow", "route", "other-resolution", 7, "capability", "compilation", true, true)]
    [InlineData("workflow", "route", "resolution", 8, "capability", "compilation", true, true)]
    [InlineData("workflow", "route", "resolution", 7, "other-capability", "compilation", true, true)]
    [InlineData("workflow", "route", "resolution", 7, "capability", "other-compilation", true, true)]
    [InlineData("workflow", "route", "resolution", 7, "capability", "compilation", false, true)]
    [InlineData("workflow", "route", "resolution", 7, "capability", "compilation", true, false)]
    public void AdmissionIdentityRejectsEveryStalePublicationCoordinate(
        string workflowId,
        string routeId,
        string resolutionToken,
        long revision,
        string capabilityFingerprint,
        string compilationFingerprint,
        bool exactCapabilityMatches,
        bool executionAdmitted)
    {
        ResolvedCapability exact = CreateCapability(ExperienceIds.StandardMerge);
        string compilation = exact.CompiledComposition.CompilationFingerprint;
        CapabilityPublicationIdentity identity = new(
            "route", "capability", compilation, new ResolutionToken("resolution"), new AuthoringRevision(7));
        ActiveSessionSnapshot accepted = new("workflow", identity, true,
            "NT-HEADLESS", "none", "map", [], [], [], null, null, [], exact);
        CompositionOutputBundleAdmission admission = new(
            accepted, new CompositionOutputPreparation(new("output.bin", null, []), []), []);
        admission.ValidateSession(accepted);

        CapabilityPublicationIdentity candidate = new(
            routeId, capabilityFingerprint, compilationFingerprint == "compilation" ? compilation : compilationFingerprint,
            new ResolutionToken(resolutionToken), new AuthoringRevision(revision));
        ActiveSessionSnapshot stale = new(workflowId, candidate, executionAdmitted,
            "NT-HEADLESS", "none", "map", [], [], [], null, null, [], exactCapabilityMatches ? exact : exact with { });

        _ = Assert.Throws<InvalidOperationException>(() => admission.ValidateSession(stale));
    }
}
