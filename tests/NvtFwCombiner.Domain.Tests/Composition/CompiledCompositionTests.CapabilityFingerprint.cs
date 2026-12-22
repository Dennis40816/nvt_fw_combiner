using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Domain.Tests.Composition;

public sealed partial class CompiledCompositionTests
{
    /// <summary>Inspection restriction preserves the checked shape and binding without mutating its source.</summary>
    [Theory]
    [InlineData(null, "c944019eeaa7592c0801b22951d1353400c8a51b4dc8685f10e5a4a721bb1644")]
    [InlineData("dddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddd", "29d191d3bef7e7502ab3776f84af49ef2707eaf5b2ea243cbf8a6ac96c17c163")]
    public void InputInspectionRestrictionPreservesShapeAndSource(
        string? capabilityFingerprint, string expectedSourceFingerprint)
    {
        CompiledComposition unbound = CreateV2();
        CompiledComposition source = capabilityFingerprint is null
            ? unbound
            : unbound.BindCapabilityFingerprint(capabilityFingerprint);
        CompositionPlan plan = source.Plan;
        V2CompiledCompositionDetails details = source.V2Details;

        CompiledComposition restricted = source.RestrictToInputInspection();

        Assert.NotSame(source, restricted);
        Assert.Same(plan, restricted.Plan);
        Assert.Same(details, restricted.V2Details);
        Assert.Equal(capabilityFingerprint, restricted.CapabilityFingerprint);
        Assert.Equal(CompiledCompositionEligibility.InputInspectionOnly, restricted.Eligibility);
        Assert.NotEqual(expectedSourceFingerprint, restricted.CompilationFingerprint);
        Assert.Same(plan, source.Plan);
        Assert.Same(details, source.V2Details);
        Assert.Equal(capabilityFingerprint, source.CapabilityFingerprint);
        Assert.Equal(CompiledCompositionEligibility.V2PlanCompiled, source.Eligibility);
        Assert.Equal(expectedSourceFingerprint, source.CompilationFingerprint);
        Assert.Null(unbound.CapabilityFingerprint);
        Assert.Equal(CompiledCompositionEligibility.V2PlanCompiled, unbound.Eligibility);
        Assert.Equal("c944019eeaa7592c0801b22951d1353400c8a51b4dc8685f10e5a4a721bb1644",
            unbound.CompilationFingerprint);
    }

    /// <summary>A capability-bound fingerprint references definition identity instead of serializing it again.</summary>
    [Fact]
    public void CapabilityBoundV2FingerprintAddsOnlyExactCompilationState()
    {
        const string capabilityFingerprint =
            "dddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddd";
        CompiledComposition baseline = CreateV2()
            .BindCapabilityFingerprint(capabilityFingerprint);
        CompiledComposition changedDefinitionProvenance = CreateV2(
                bundleId: "other-bundle",
                bundleVersion: "9.0.0",
                bundleContentHash: new string('e', 64),
                trustAnchorBindingId: "other-binding",
                profileEntryId: "other-entry",
                profileEntryHash: new string('f', 64),
                profileEvidenceRefs: ["other-evidence"])
            .BindCapabilityFingerprint(capabilityFingerprint);

        Assert.Equal(
            "29d191d3bef7e7502ab3776f84af49ef2707eaf5b2ea243cbf8a6ac96c17c163",
            baseline.CompilationFingerprint);
        Assert.Equal(
            baseline.CompilationFingerprint,
            changedDefinitionProvenance.CompilationFingerprint);
    }
}
