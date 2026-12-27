// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Tests.Capabilities;

/// <summary>IC bank definition and outer physical facts retain one exact authority.</summary>
public sealed class IcBankContextRefusalTests
{
    /// <summary>The same proof owner supports a selected IC B bank.</summary>
    [Fact]
    public void IcBBankRetainsExactProofAndPublication()
    {
        CompiledComposition composition = IcCompilationContractTestFixture.Bank("b-bank");
        LegacyCombinerPostbuildCommandPlan plan = CompositionRunRequestV2TestSupport.CreateSyntheticPostbuildPlan();

        RuntimeReferenceCompilationProof proof = RuntimeReferenceCompilationProof.CreateBankReplace(composition,
            new Dictionary<string, LegacyCombinerPostbuildCommandPlan>(StringComparer.Ordinal) { ["b-bank"] = plan });
        ResolvedCapabilityRoute route = IcCompilationContractTestFixture.Route(composition,
            proof.ValidateAndGetSemanticBindings(composition));

        Assert.True(route.BindCompilation(composition, runtimeReferenceProof: proof).ExecutionAdmitted);
    }

    /// <summary>Outer bank selection must retain all layout facts, including unresolved versus declared facts.</summary>
    [Theory]
    [InlineData("identity")]
    [InlineData("mode")]
    [InlineData("map")]
    [InlineData("geometry")]
    [InlineData("banks")]
    [InlineData("topology")]
    [InlineData("requirement")]
    [InlineData("end-flag")]
    [InlineData("envelope")]
    public void IcBankOuterContextRefusesChangedLayoutFacts(string changedFact)
    {
        IcPhysicalMapCompilationContext original = Context();
        IcReferenceBankCompilationContext bank = (IcReferenceBankCompilationContext)original.BankReference!;
        IPhysicalCompilationContext layout = bank.LayoutComposition.V2Details.Provenance.PhysicalContext;
        SourceEnvelopeExtent? envelope = changedFact == "envelope"
            ? new SourceEnvelopeExtent("reference", "root", "map", 8, 16, [8], "warning") : null;

        _ = Assert.Throws<ArgumentException>(() => new IcPhysicalMapCompilationContext(
            changedFact == "identity" ? IcCompilationContractTestFixture.Identity("ab-layout", 'b') : original.IcIdentity!,
            changedFact == "mode" ? ExperienceIds.StandardMerge : original.ModeId,
            changedFact == "map" ? "other" : original.MapId,
            changedFact == "geometry" ? new FirmwareMapGeometry("flash", 8, layout.Geometry.Regions) : layout.Geometry,
            changedFact == "banks" ? [] : layout.BankInstances,
            changedFact == "topology" ? new TopologySelection(1, "one", TopologySelectionSource.Requested, "count") : null,
            envelope, bankReference: bank,
            topologyRequirement: changedFact == "requirement" ? null : layout.TopologyRequirement,
            nvtEndFlagResolution: changedFact == "end-flag" ? FirmwareNvtEndFlagResolution.LegacyCompatibility : null));
    }

    /// <summary>Each bank is rechecked against the canonical local definition hash.</summary>
    [Theory]
    [InlineData("rule")]
    [InlineData("range")]
    [InlineData("finalization")]
    [InlineData("profile")]
    [InlineData("map")]
    public void IcBankDefinitionHashIncludesLocalDefinition(string changedFact)
    {
        IcPhysicalMapCompilationContext physical = Context();
        IcReferenceBankCompilationContext bank = (IcReferenceBankCompilationContext)physical.BankReference!;
        CompiledComposition local = bank.Banks[0].LocalComposition;
        IcPhysicalMapCompilationContext localContext = (IcPhysicalMapCompilationContext)local.V2Details.Provenance.Context;
        IcCompilationIdentity identity = localContext.IcIdentity!;
        IcCompilationIdentity changedIdentity = new(identity.ReceiptSha256, identity.Tree, identity.SourcePath, identity.SourceH1,
            identity.BindingId, changedFact == "rule" ? "other-rule" : identity.RuleId, identity.PlanId, identity.NamingId,
            identity.UnitH3, identity.LayoutId, identity.MemberId);
        CompiledComposition changed = IcCompilationContractTestFixture.Recontextualize(local,
            new IcPhysicalMapCompilationContext(changedIdentity, localContext.ModeId,
                changedFact == "map" ? "other-map" : localContext.MapId, localContext.Geometry, []));
        V2CompiledCompositionDetails details = changed.V2Details;
        CompiledComposition changedProfile = CompiledComposition.CreateV2(changed.Plan,
            new V2CompiledCompositionDetails(changedFact == "profile" ? "other-profile" : details.ProfileId,
                details.ProfileVersion, details.ExperienceId, details.CompositionKind, details.Provenance,
                details.InputContract, details.RegionAccessContract, details.OutputNamingRequirement));

        string hash = CompiledComposition.CalculateIcBankDefinitionFingerprint(bank.Identity, bank.LayoutComposition,
            changedProfile, changedFact == "range" ? new ByteRange(1, 3) : bank.LocalBankRange,
            changedFact == "finalization" ? BankReferenceFinalizationKind.RunAbHeaderProcessor : bank.FinalizationKind);

        Assert.NotEqual(bank.Identity.UnitH3, bank.DefinitionContentHash);
        Assert.NotEqual(bank.DefinitionContentHash, hash);
    }

    /// <summary>Canonical bank ordering removes enumeration order from compilation identity.</summary>
    [Fact]
    public void IcBankDefinitionsNormalizeSelectedBankOrder()
    {
        IcPhysicalMapCompilationContext physical = Context();
        IcReferenceBankCompilationContext original = (IcReferenceBankCompilationContext)physical.BankReference!;
        CompiledReferenceBank first = original.Banks[0];
        CompiledReferenceBank second = new("b-bank", "b-work", new ByteRange(4, 4),
            new FirmwareArtifactPayload("ab-replace/b-bank/reference", new byte[4]).Identity, first.LocalComposition);
        IcReferenceBankCompilationContext forward = Rebuild(original, [first, second]);
        IcReferenceBankCompilationContext reverse = Rebuild(original, [second, first]);
        IcPhysicalMapCompilationContext forwardContext = Wrap(physical, forward);
        IcPhysicalMapCompilationContext reverseContext = Wrap(physical, reverse);
        CompiledComposition source = IcCompilationContractTestFixture.Bank();

        Assert.Equal(forward.DefinitionContentHash, reverse.DefinitionContentHash);
        Assert.Equal(["a-bank", "b-bank"], reverse.Banks.Select(static bank => bank.BankId));
        Assert.Equal(IcCompilationContractTestFixture.Recontextualize(source, forwardContext, original.CheckedPlan).CompilationFingerprint,
            IcCompilationContractTestFixture.Recontextualize(source, reverseContext, original.CheckedPlan).CompilationFingerprint);
    }

    /// <summary>Bank constructors refuse invalid local identities, bounds and duplicate private resources.</summary>
    [Theory]
    [InlineData("empty")]
    [InlineData("duplicate-bank")]
    [InlineData("bank-id")]
    [InlineData("reference-prefix")]
    [InlineData("reference-length")]
    [InlineData("output-length")]
    [InlineData("output-bound")]
    [InlineData("workspace")]
    [InlineData("reference-id")]
    [InlineData("local-range")]
    [InlineData("full-reference")]
    public void IcBankConstructorRefusesInvalidObligations(string changedFact)
    {
        IcReferenceBankCompilationContext original = (IcReferenceBankCompilationContext)Context().BankReference!;
        CompiledReferenceBank first = original.Banks[0];
        CompiledReferenceBank changed = new(changedFact == "bank-id" ? "unknown" : "b-bank",
            changedFact == "workspace" ? first.WorkspaceId : "b-work",
            new ByteRange(changedFact == "output-bound" ? 8 : 4, changedFact == "output-length" ? 3 : 4),
            new FirmwareArtifactPayload(changedFact == "reference-prefix" ? "foreign-reference" :
                changedFact == "reference-id" ? first.Reference.ArtifactId : "ab-replace/b-bank/reference",
                new byte[changedFact == "reference-length" ? 3 : 4]).Identity, first.LocalComposition);
        CompiledReferenceBank[] banks = changedFact switch
        {
            "empty" => [],
            "duplicate-bank" => [first, first],
            "workspace" or "reference-id" => [first, changed],
            _ => [changed],
        };

        _ = Assert.Throws<ArgumentException>(() => new IcReferenceBankCompilationContext(original.Identity,
            original.LayoutComposition, changedFact == "full-reference"
                ? new FirmwareArtifactPayload("reference-base", new byte[9]).Identity : original.Reference,
            original.CheckedPlan, banks, changedFact == "local-range" ? new ByteRange(1, 4) : original.LocalBankRange,
            original.FinalizationKind));
    }

    /// <summary>Parent source, purpose and local map facts cannot bypass the bank constructor.</summary>
    [Theory]
    [InlineData("layout-source")]
    [InlineData("layout-mode")]
    [InlineData("source")]
    [InlineData("local-source")]
    [InlineData("local-mode")]
    [InlineData("local-capacity")]
    [InlineData("local-range-length")]
    [InlineData("bank-count")]
    public void IcBankConstructorRefusesInvalidParents(string changedFact)
    {
        IcReferenceBankCompilationContext original = (IcReferenceBankCompilationContext)Context().BankReference!;
        CompiledComposition layout = ChangedLayout(original, changedFact);
        CompiledComposition local = ChangedLocal(original.Banks[0].LocalComposition, changedFact);
        CompiledReferenceBank first = new("a-bank", "a-work", new ByteRange(0, 4),
            original.Banks[0].Reference, local);
        CompiledReferenceBank[] banks = changedFact == "bank-count"
            ? [first, new CompiledReferenceBank("b-bank", "b-work", new ByteRange(4, 4),
                new FirmwareArtifactPayload("ab-replace/b-bank/reference", new byte[4]).Identity, local),
                new CompiledReferenceBank("c-bank", "c-work", new ByteRange(0, 4),
                new FirmwareArtifactPayload("ab-replace/c-bank/reference", new byte[4]).Identity, local)]
            : [first];

        _ = Assert.Throws<ArgumentException>(() => new IcReferenceBankCompilationContext(
            changedFact == "source" ? IcCompilationContractTestFixture.Identity("ab-layout", 'b') : original.Identity,
            layout, original.Reference, original.CheckedPlan, banks,
            changedFact == "local-range-length" ? new ByteRange(0, 3) : original.LocalBankRange, original.FinalizationKind));
    }

    private static CompiledComposition ChangedLayout(IcReferenceBankCompilationContext source, string changedFact)
    {
        IPhysicalCompilationContext physical = source.LayoutComposition.V2Details.Provenance.PhysicalContext;
        return changedFact switch
        {
            "layout-source" => IcCompilationContractTestFixture.Recontextualize(source.LayoutComposition,
                new IcPhysicalMapCompilationContext(IcCompilationContractTestFixture.OtherTree(source.Identity),
                    ExperienceIds.AbMerge, physical.MapId, physical.Geometry,
                    ((IcPhysicalMapCompilationContext)source.LayoutComposition.V2Details.Provenance.Context).Banks,
                    topologyRequirement: physical.TopologyRequirement)),
            "layout-mode" => IcCompilationContractTestFixture.Recontextualize(source.LayoutComposition,
                new IcPhysicalMapCompilationContext(source.Identity, ExperienceIds.StandardMerge, physical.MapId,
                    physical.Geometry, physical.BankInstances)),
            _ => source.LayoutComposition,
        };
    }

    private static CompiledComposition ChangedLocal(CompiledComposition local, string changedFact)
    {
        IcPhysicalMapCompilationContext physical = (IcPhysicalMapCompilationContext)local.V2Details.Provenance.Context;
        if (changedFact == "local-mode")
        {
            return IcCompilationContractTestFixture.Recontextualize(local, new IcPhysicalMapCompilationContext(
                physical.IcIdentity!, ExperienceIds.StandardMerge, physical.MapId, physical.Geometry, physical.BankInstances));
        }
        IcCompilationIdentity identity = changedFact == "local-source"
            ? IcCompilationContractTestFixture.Identity(receipt: 'b') : physical.IcIdentity!;
        FirmwareMapGeometry geometry = changedFact == "local-capacity"
            ? new FirmwareMapGeometry(physical.Geometry.AddressSpaceId, physical.Geometry.CapacityBytes + 1,
                [new FirmwareRegion(physical.Geometry.Regions[0].RegionId, null, FirmwareRegionOwner.System,
                    FirmwareRegionKind.Image, new ByteRange(0, physical.Geometry.CapacityBytes + 1),
                    FirmwareWriteConstraint.ExplicitRange)]) : physical.Geometry;
        CompiledRegionAccessContract originalAccess = local.V2Details.RegionAccessContract;
        CompiledRegionAccessContract? access = changedFact == "local-capacity"
            ? new CompiledRegionAccessContract(originalAccess.Requirements.Select(requirement => new CompiledRegionAccessRequirement(
                requirement.RegionId, requirement.Access, requirement.Reason, requirement.AllowedSubregionIds, [geometry.Regions[0]])),
                originalAccess.ResolvedViews.Select(view => new CompiledResolvedPhysicalView(
                    view.ViewId, view.AddressSpaceId, view.Range, [geometry.Regions[0]])))
            : null;
        return IcCompilationContractTestFixture.Recontextualize(local,
            new IcPhysicalMapCompilationContext(identity, physical.ModeId, physical.MapId, geometry, []), regionAccessContract: access);
    }

    private static IcPhysicalMapCompilationContext Context()
    {
        return (IcPhysicalMapCompilationContext)IcCompilationContractTestFixture.Bank().V2Details.Provenance.Context;
    }

    private static IcReferenceBankCompilationContext Rebuild(IcReferenceBankCompilationContext source,
        IEnumerable<CompiledReferenceBank> banks)
    {
        return new(source.Identity, source.LayoutComposition, source.Reference, source.CheckedPlan, banks,
            source.LocalBankRange, source.FinalizationKind);
    }

    private static IcPhysicalMapCompilationContext Wrap(IcPhysicalMapCompilationContext source, IcReferenceBankCompilationContext bank)
    {
        return new(source.IcIdentity!, source.ModeId, source.MapId, source.Geometry, source.Banks,
            source.TopologySelection, source.SourceEnvelope, bankReference: bank,
            topologyRequirement: source.TopologyRequirement,
            nvtEndFlagResolution: source.NvtEndFlagResolution.Succeeded ? source.NvtEndFlagResolution : null);
    }
}
