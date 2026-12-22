// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests.Capabilities;

/// <summary>The existing bank proof admits exact IC parent obligations and rejects assembly drift.</summary>
public sealed class IcBankReferencePublicationTests
{
    /// <summary>IC bank assembly uses one proof and one canonical publication path.</summary>
    [Fact]
    public void IcBankReferenceProofAndPublicationRetainExactParents()
    {
        CompiledComposition composition = IcCompilationContractTestFixture.Bank();
        LegacyCombinerPostbuildCommandPlan plan = CompositionRunRequestV2TestSupport.CreateSyntheticPostbuildPlan();
        RuntimeReferenceCompilationProof proof = RuntimeReferenceCompilationProof.CreateBankReplace(composition,
            new Dictionary<string, LegacyCombinerPostbuildCommandPlan>(StringComparer.Ordinal) { ["a-bank"] = plan });
        ResolvedCapabilityRoute route = IcCompilationContractTestFixture.Route(composition,
            proof.ValidateAndGetSemanticBindings(composition));

        ResolvedCapability published = route.BindCompilation(composition, runtimeReferenceProof: proof);

        Assert.NotNull(published.RuntimeReferenceProof);
        Assert.Same(composition.Plan, published.CompiledComposition.Plan);
        Assert.True(published.ExecutionAdmitted);
        Assert.True(published.CompiledComposition.IsV2BankReplaceCandidate);
    }

    /// <summary>The same checked assembly proof refuses an altered bank publish placement.</summary>
    [Fact]
    public void IcBankReferenceProofRefusesChangedPlacement()
    {
        CompiledComposition composition = IcCompilationContractTestFixture.Bank("placement");
        LegacyCombinerPostbuildCommandPlan plan = CompositionRunRequestV2TestSupport.CreateSyntheticPostbuildPlan();

        _ = Assert.Throws<ArgumentException>(() => RuntimeReferenceCompilationProof.CreateBankReplace(composition,
            new Dictionary<string, LegacyCombinerPostbuildCommandPlan>(StringComparer.Ordinal) { ["a-bank"] = plan }));
    }

    /// <summary>New immutable bank facts cannot reuse a proof from an earlier compilation.</summary>
    [Theory]
    [InlineData("reference")]
    [InlineData("workspace")]
    [InlineData("local-conditional")]
    public void IcBankReferenceProofRefusesChangedCompilationFacts(string changedFact)
    {
        CompiledComposition baseline = IcCompilationContractTestFixture.Bank();
        CompiledComposition changed = IcCompilationContractTestFixture.Bank(changedFact);
        LegacyCombinerPostbuildCommandPlan plan = CompositionRunRequestV2TestSupport.CreateSyntheticPostbuildPlan();
        RuntimeReferenceCompilationProof proof = RuntimeReferenceCompilationProof.CreateBankReplace(baseline,
            new Dictionary<string, LegacyCombinerPostbuildCommandPlan>(StringComparer.Ordinal) { ["a-bank"] = plan });

        _ = Assert.Throws<ArgumentException>(() => proof.ValidateAndGetSemanticBindings(changed));
        Assert.NotEqual(baseline.CompilationFingerprint, changed.CompilationFingerprint);
    }

    /// <summary>A bank context cannot use the single-reference candidate gate to bypass bank review obligations.</summary>
    [Fact]
    public void IcBankCandidateRequiresItsOwnGoldenAndReviewBlockers()
    {
        CompiledComposition bank = IcCompilationContractTestFixture.Bank();
        CompiledComposition unreviewed = IcCompilationContractTestFixture.Recontextualize(bank,
            bank.V2Details.Provenance.Context,
            promotion: new CompiledProfilePromotion(CompiledProfilePromotionStage.ExecutableCandidate, []));

        Assert.False(unreviewed.IsV2BankReplaceCandidate);
        Assert.False(CapabilityPublicationCoherence.IsExecutionAdmitted(unreviewed));
    }
}
