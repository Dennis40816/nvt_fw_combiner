// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Contracts.Reports;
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
        ResolvedCapability published = PublishBank(composition, "a-bank");

        Assert.NotNull(published.RuntimeReferenceProof);
        Assert.Same(composition.Plan, published.CompiledComposition.Plan);
        Assert.True(published.ExecutionAdmitted);
        Assert.True(published.CompiledComposition.IsV2BankReplaceCandidate);
    }

    /// <summary>Adjacent replacement and processor bytes retain their own evidence at the B bank offset.</summary>
    [Fact]
    public void AbCtrlRamReportSeparatesBankReplacementFromPostbuildCrc()
    {
        CompiledComposition local = IcCompilationContractTestFixture.Runtime();
        // Only the first byte of the two-byte processor window is replacement data.
        CompositionPlan plan = new(local.Plan.OutputInitialization, local.Plan.AddressSpaces,
        [
            CompositionOperation.ReplaceRange("replace-source", 10, "source-a", new ByteRange(0, 1),
                "output-image", new ByteRange(1, 1), OverlapPolicy.Reject, "Replace CtrlRAM."),
            local.Plan.OrderedOperations[1],
        ]);
        CompiledComposition composition = IcCompilationContractTestFixture.Bank("b-bank",
            CompiledComposition.CreateV2(plan, local.V2Details));
        ResolvedCapability published = PublishBank(composition, "b-bank");
        CompositionRunRequest request = new("bank-differences", published.CompiledComposition,
        [
            new InputArtifactBinding("reference-base", "reference-base", "reference", "base.bin",
                CompiledInputArtifactClass.ReferenceImage),
            new InputArtifactBinding("source-a", "source-a", "replacement", "ctrlram.bin",
                CompiledInputArtifactClass.CtrlRamReplacement),
        ], "synthetic.bin", new IcNumberSelection(IcNumberInputMode.SingleSelector, ["single"]),
            resolvedCapability: published);
        byte[] reference = new byte[8];

        List<OutputDifferenceSummary> rows = CompositionRunService.CreateOutputDifferences(request,
            new Dictionary<string, byte[]> { ["reference-base"] = reference, ["source-a"] = [0xAA, 0] },
            reference, new byte[] { 0, 0, 0, 0, 0, 0xAA, 0x7E, 0 });

        Assert.Collection(rows,
            replacement =>
            {
                Assert.Equal(new ByteRange(5, 1), replacement.Range);
                Assert.Equal(OutputDifferenceClassifications.DeclaredReplacement, replacement.Classification);
                Assert.Equal("b-bank/replace-source", replacement.Evidence);
            },
            crc =>
            {
                Assert.Equal(new ByteRange(6, 1), crc.Range);
                Assert.Equal(OutputDifferenceClassifications.PostbuildCrcHeader, crc.Classification);
                Assert.Equal("b-bank/run-postbuild: nfc.synthetic.postbuild", crc.Evidence);
            });
    }

    private static ResolvedCapability PublishBank(CompiledComposition composition, string bankId)
    {
        LegacyCombinerPostbuildCommandPlan plan = CompositionRunRequestV2TestSupport.CreateSyntheticPostbuildPlan();
        RuntimeReferenceCompilationProof proof = RuntimeReferenceCompilationProof.CreateBankReplace(composition,
            new Dictionary<string, LegacyCombinerPostbuildCommandPlan>(StringComparer.Ordinal) { [bankId] = plan });
        ResolvedCapabilityRoute route = IcCompilationContractTestFixture.Route(composition,
            proof.ValidateAndGetSemanticBindings(composition));
        return route.BindCompilation(composition, runtimeReferenceProof: proof);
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
