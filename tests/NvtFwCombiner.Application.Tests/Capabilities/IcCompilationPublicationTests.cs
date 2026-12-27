// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.Capabilities;

/// <summary>IC contexts use the existing proof and canonical publication boundaries.</summary>
public sealed class IcCompilationPublicationTests
{
    /// <summary>CtrlRAM retains exact processor proof without family impersonation.</summary>
    [Theory]
    [InlineData(ExperienceIds.CtrlRamReplace)]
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
    [InlineData("tool", "plan", "The selected postbuild plan does not match the compiled processor and tool binding.")]
    [InlineData("topology", "plan", "The selected postbuild plan topology does not match the compiled resolved map.")]
    [InlineData("section", "composition",
        "The compiled processor write ranges and sections do not match the exact planner-owned postbuild authority. " +
        "Expected ranges [[1, 3)/2], actual [[1, 3)/2]; " +
        "expected sections [WriteRangeSectionIdentity { SectionId = tp-ctrlram-replacement, Range = [1, 3)/2, SourceRange =  }], " +
        "actual [WriteRangeSectionIdentity { SectionId = foreign-section, Range = [1, 3)/2, SourceRange =  }].")]
    [InlineData("write", "composition",
        "The compiled processor write ranges and sections do not match the exact planner-owned postbuild authority. " +
        "Expected ranges [[1, 3)/2], actual [[0, 4)/4, [1, 3)/2]; " +
        "expected sections [WriteRangeSectionIdentity { SectionId = tp-ctrlram-replacement, Range = [1, 3)/2, SourceRange =  }], " +
        "actual [WriteRangeSectionIdentity { SectionId = tp-ctrlram-replacement, Range = [1, 3)/2, SourceRange =  }].")]
    public void IcReferenceProofRefusesChangedOwnerFacts(string changedFact, string parameter, string message)
    {
        CompiledComposition composition = IcCompilationContractTestFixture.Runtime(changedFact: changedFact);
        LegacyCombinerPostbuildCommandPlan plan = CompositionRunRequestV2TestSupport.CreateSyntheticPostbuildPlan();

        ArgumentException refusal = Assert.Throws<ArgumentException>(() =>
            RuntimeReferenceCompilationProof.CreateLegacyPostbuild(composition, plan));

        Assert.Equal(parameter, refusal.ParamName);
        Assert.Equal($"{message} (Parameter '{parameter}')", refusal.Message);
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
