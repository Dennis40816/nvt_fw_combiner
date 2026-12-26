using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Domain.Tests.Composition;

public sealed partial class CompiledCompositionTests
{
    /// <summary>Inspection restriction preserves the checked shape and binding without mutating its source.</summary>
    [Theory]
    [InlineData(null, "285fe4d8f8e149f09444a8d0156d562bf46c6a7c7eb356856299df612f18f5fc")]
    [InlineData("dddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddd", "a6dcc364dc0a94cca1094d89115d55cd779afc0c0a161995d843ae368fece380")]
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
        Assert.Equal("285fe4d8f8e149f09444a8d0156d562bf46c6a7c7eb356856299df612f18f5fc",
            unbound.CompilationFingerprint);
    }

    /// <summary>A capability-bound IC fingerprint still binds the IC identity it was compiled from.</summary>
    [Fact]
    public void CapabilityBoundIcFingerprintKeepsTheSourceIdentity()
    {
        const string capabilityFingerprint =
            "dddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddd";
        CompiledComposition baseline = CreateV2()
            .BindCapabilityFingerprint(capabilityFingerprint);
        CompiledComposition otherReceipt = CreateV2(identity: ChangedIdentity(receipt: new string('e', 64)))
            .BindCapabilityFingerprint(capabilityFingerprint);
        CompiledComposition otherEvidence = CreateV2(profileEvidenceRefs: ["other-evidence"])
            .BindCapabilityFingerprint(capabilityFingerprint);

        Assert.Equal(
            "a6dcc364dc0a94cca1094d89115d55cd779afc0c0a161995d843ae368fece380",
            baseline.CompilationFingerprint);
        Assert.NotEqual(
            baseline.CompilationFingerprint,
            otherReceipt.CompilationFingerprint);
        Assert.NotEqual(
            baseline.CompilationFingerprint,
            otherEvidence.CompilationFingerprint);
    }
}
