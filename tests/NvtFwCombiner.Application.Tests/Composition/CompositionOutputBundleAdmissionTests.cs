using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;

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
        CompositionOutputBundleAdmissionIdentity identity = new(
            "workflow",
            "route",
            new ResolutionToken("resolution"),
            new AuthoringRevision(7),
            "capability",
            "compilation");

        Assert.False(identity.Matches(
            workflowId,
            routeId,
            new ResolutionToken(resolutionToken),
            new AuthoringRevision(revision),
            capabilityFingerprint,
            compilationFingerprint,
            exactCapabilityMatches,
            executionAdmitted));
    }
}
