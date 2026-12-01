// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.Capabilities;

/// <summary>IC contexts use the existing proof and canonical publication boundaries.</summary>
public sealed class IcCompilationPublicationTests
{
    /// <summary>Both reference workflows retain exact processor proof without family impersonation.</summary>
    [Theory]
    [InlineData(ExperienceIds.CtrlRamReplace)]
    [InlineData(ExperienceIds.GeneralReplace)]
    public void IcReferenceProofAndPublicationAcceptExactPhysicalFacts(string workflow)
    {
        CompiledComposition composition = IcCompilationContractTestFixture.Runtime(workflow);
        LegacyCombinerPostbuildCommandPlan plan = CompositionRunRequestV2TestSupport.CreateSyntheticPostbuildPlan();
        RuntimeReferenceCompilationProof proof = RuntimeReferenceCompilationProof.CreateLegacyPostbuild(composition, plan);
        ResolvedCapabilityRoute route = IcCompilationContractTestFixture.Route(composition, Bindings(plan));

        ResolvedCapability published = route.BindCompilation(composition, runtimeReferenceProof: proof);

        Assert.NotNull(published.RuntimeReferenceProof);
        Assert.Same(composition.Plan, published.CompiledComposition.Plan);
        Assert.True(CapabilityPublicationCoherence.IsExecutionAdmitted(published.CompiledComposition));
        _ = Assert.Throws<InvalidOperationException>(() => published.CompiledComposition.V2Details.Provenance.Context.FamilyId);
    }

    /// <summary>Postbuild plan, topology, section and write authority remain exact.</summary>
    [Theory]
    [InlineData("tool")]
    [InlineData("section")]
    [InlineData("write")]
    [InlineData("topology")]
    public void IcReferenceProofRefusesChangedOwnerFacts(string changedFact)
    {
        CompiledComposition composition = IcCompilationContractTestFixture.Runtime(changedFact: changedFact);
        LegacyCombinerPostbuildCommandPlan plan = CompositionRunRequestV2TestSupport.CreateSyntheticPostbuildPlan();

        CompiledComposition legacy = IcCompilationContractTestFixture.LegacyRuntime(ExperienceIds.CtrlRamReplace, changedFact);
        ArgumentException legacyRefusal = Assert.Throws<ArgumentException>(() =>
            RuntimeReferenceCompilationProof.CreateLegacyPostbuild(legacy, plan));
        ArgumentException icRefusal = Assert.Throws<ArgumentException>(() =>
            RuntimeReferenceCompilationProof.CreateLegacyPostbuild(composition, plan));

        Assert.Equal(legacyRefusal.ParamName, icRefusal.ParamName);
        Assert.Equal(legacyRefusal.Message, icRefusal.Message);
    }

    /// <summary>Logical IC output consumes only the named, reviewed publication family binding.</summary>
    [Fact]
    public void IcGeneralMergeRequiresDeclaredPublicationFamilyBinding()
    {
        CompiledComposition physical = IcCompilationContractTestFixture.Runtime();
        LogicalOutputV2CompilationContext context = new(IcCompilationContractTestFixture.Identity());
        V2CompiledCompositionDetails original = physical.V2Details;
        CompositionPlan plan = new(ImageInitialization.Blank("output-image", 4, 0),
            [new AddressSpace("input", 4, AddressSpaceMutability.Immutable),
                new AddressSpace("output-image", 4, AddressSpaceMutability.Mutable)],
            [CompositionOperation.CopyRange("copy", 10, "input", new ByteRange(0, 4), "output-image",
                new ByteRange(0, 4), OverlapPolicy.Reject, "Copy the synthetic General input.")]);
        V2CompilationProvenance provenance = new(context.IcIdentity!, context, original.Provenance.Promotion,
            ["synthetic-evidence"], [], []);
        CompiledComposition composition = CompiledComposition.CreateV2(plan,
            new V2CompiledCompositionDetails(original.ProfileId, original.ProfileVersion, ExperienceIds.GeneralMerge,
                CompositionKind.Merge, provenance, IcCompilationContractTestFixture.Inputs(4), new CompiledRegionAccessContract([], []),
                original.OutputNamingRequirement));
        ResolvedCapabilityRoute missing = IcCompilationContractTestFixture.Route(composition, ["family:declared-family"]);
        ResolvedCapabilityRoute exact = IcCompilationContractTestFixture.Route(composition, ["family:declared-family"], "declared-family");

        CompilationContextRefusalException refusal = Assert.Throws<CompilationContextRefusalException>(() => missing.BindCompilation(composition));
        ResolvedCapability accepted = exact.BindCompilation(composition);

        Assert.Equal("capability.logical-family-binding.missing", refusal.Code);
        Assert.Same(composition.Plan, accepted.CompiledComposition.Plan);
        Assert.True(CapabilityPublicationCoherence.IsExecutionAdmitted(accepted.CompiledComposition));
    }

    private static string[] Bindings(LegacyCombinerPostbuildCommandPlan plan)
    {
        return ["postbuild-processor:nfc.synthetic.postbuild", "postbuild-selector:single",
            $"postbuild-plan:{LegacyCombinerPostbuildPlanCompiler.CalculateIntegrityFingerprint(plan, 4)}"];
    }
}
