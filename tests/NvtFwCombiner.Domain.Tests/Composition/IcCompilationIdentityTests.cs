// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Domain.Tests.Composition;

/// <summary>Checks real IC custody without changing the retained V2 artifact contract.</summary>
public sealed class IcCompilationIdentityTests
{
    // These are the exact source identity fields exempt from future cross-source
    // product comparisons. No operation, contract, promotion or naming field is exempt.
    /// <summary>Every IC identity component changes both unbound and capability-bound compilation identity.</summary>
    [Theory]
    [InlineData("ReceiptSha256")]
    [InlineData("Tree.TreeDigest")]
    [InlineData("Tree.FileCount")]
    [InlineData("Tree.SchemaVersion")]
    [InlineData("SourcePath")]
    [InlineData("SourceH1")]
    [InlineData("BindingId")]
    [InlineData("RuleId")]
    [InlineData("PlanId")]
    [InlineData("NamingId")]
    [InlineData("UnitH3")]
    [InlineData("LayoutId")]
    [InlineData("MemberId")]
    public void EveryIcSourceIdentityFieldChangesCompilationFingerprint(string changedField)
    {
        CompiledComposition baseline = CreateIcIdentityComposition(IcIdentity());
        CompiledComposition changed = CreateIcIdentityComposition(IcIdentity(changedField));
        string capability = new('c', 64);

        Assert.NotEqual(baseline.CompilationFingerprint, changed.CompilationFingerprint);
        Assert.NotEqual(baseline.BindCapabilityFingerprint(capability).CompilationFingerprint,
            changed.BindCapabilityFingerprint(capability).CompilationFingerprint);
    }

    /// <summary>IC provenance cannot expose fabricated bundle or family identities or grant execution.</summary>
    [Fact]
    public void IcIdentityDoesNotImpersonateBundleFamilyOrPromotion()
    {
        CompiledComposition original = CreateIdentityBaseline();
        CompiledComposition composition = CreateIcIdentityComposition(IcIdentity(), original);
        V2CompilationProvenance provenance = composition.V2Details.Provenance;

        Assert.Same(original.V2Details.Provenance.Promotion, provenance.Promotion);
        Assert.Equal(CompiledCompositionEligibility.V2PlanCompiled, composition.Eligibility);
        Assert.Equal(IcIdentity(), provenance.IcIdentity);
        Assert.Equal(IcIdentity().Receipt.UnitH3, provenance.DefinitionContentHash);
        _ = Assert.Throws<InvalidOperationException>(() => provenance.Bundle);
        _ = Assert.Throws<InvalidOperationException>(() => provenance.ProfileEntry);
        _ = Assert.Throws<InvalidOperationException>(() => provenance.Context.FamilyContentHash);
        Assert.False(provenance.Context.MatchesFamilyContentHash(provenance.DefinitionContentHash));
    }

    /// <summary>Context identity drift is rejected before an artifact can acquire a fingerprint.</summary>
    [Fact]
    public void IcProvenanceRejectsAContextFromAnotherReceipt()
    {
        IcCompilationIdentity identity = IcIdentity();
        LogicalOutputV2CompilationContext context = new(IcIdentity("ReceiptSha256"));
        CompiledProfilePromotion promotion = CreateIdentityBaseline().V2Details.Provenance.Promotion;

        _ = Assert.Throws<ArgumentException>(() => new V2CompilationProvenance(identity, context,
            promotion, ["synthetic-identity-evidence"], [], []));
    }

    /// <summary>A bundle provenance cannot hide an IC-backed context.</summary>
    [Fact]
    public void BundleProvenanceRejectsAnIcContext()
    {
        V2CompilationProvenance original = CreateIdentityBaseline().V2Details.Provenance;
        LogicalOutputV2CompilationContext context = new(IcIdentity());

        _ = Assert.Throws<ArgumentException>(() => new V2CompilationProvenance(original.Bundle,
            original.ProfileEntry, context, original.Promotion, ["synthetic-identity-evidence"], [], []));
    }

    /// <summary>Equivalent independently created IC identities preserve deterministic fingerprints.</summary>
    [Fact]
    public void EqualIcIdentitiesRetainTheWholeFingerprint()
    {
        CompiledComposition first = CreateIcIdentityComposition(IcIdentity());
        CompiledComposition second = CreateIcIdentityComposition(IcIdentity());

        Assert.Equal(first.V2Details.Provenance.IcIdentity, second.V2Details.Provenance.IcIdentity);
        Assert.Equal(first.CompilationFingerprint, second.CompilationFingerprint);
    }

    /// <summary>A capability-bound bundle fingerprint does not serialize the definition provenance again.</summary>
    [Fact]
    public void CapabilityBoundBundleFingerprintIgnoresDefinitionProvenance()
    {
        string capabilityFingerprint = new('c', 64);
        CompiledComposition baseline = CreateIdentityBaseline();
        CompiledComposition otherBundle = CreateIdentityBaseline("other-bundle");

        Assert.NotEqual(baseline.CompilationFingerprint, otherBundle.CompilationFingerprint);
        Assert.Equal(baseline.BindCapabilityFingerprint(capabilityFingerprint).CompilationFingerprint,
            otherBundle.BindCapabilityFingerprint(capabilityFingerprint).CompilationFingerprint);
    }

    private static CompiledComposition CreateIcIdentityComposition(IcCompilationIdentity identity,
        CompiledComposition? source = null)
    {
        source ??= CreateIdentityBaseline();
        V2CompiledCompositionDetails original = source.V2Details;
        V2CompilationProvenance provenance = new(identity, new LogicalOutputV2CompilationContext(identity),
            original.Provenance.Promotion, original.Provenance.ProfileEvidenceRefs, [], []);
        V2CompiledCompositionDetails details = new(original.ProfileId, original.ProfileVersion,
            ExperienceIds.GeneralMerge, CompositionKind.Merge, provenance, original.InputContract,
            new CompiledRegionAccessContract([], []), original.OutputNamingRequirement);
        return CompiledComposition.CreateV2(source.Plan, details);
    }

    private static CompiledComposition CreateIdentityBaseline(string bundleId = "bundle")
    {
        string hash = new('d', 64);
        CompositionPlan plan = new(ImageInitialization.Blank("output-image", 4, 0),
            [new AddressSpace("input", 4, AddressSpaceMutability.Immutable),
                new AddressSpace("output-image", 4, AddressSpaceMutability.Mutable)],
            [CompositionOperation.CopyRange("copy", 1, "input", new ByteRange(0, 4),
                "output-image", new ByteRange(0, 4), OverlapPolicy.Reject, "Synthetic identity fixture")]);
        V2CompilationProvenance provenance = new(new ProfileBundleIdentity(bundleId, "1.0.0", hash, "release"),
            new ProfileBundleEntryIdentity("entry", hash),
            new LogicalOutputV2CompilationContext("family", "1.0.0", hash, "member"),
            new CompiledProfilePromotion(CompiledProfilePromotionStage.Compilable, []), ["synthetic-identity-evidence"], [], []);
        CompiledInputContract inputs = new([CompiledInputSlotTestFactory.Create("source", "source",
            CompiledInputArtifactClass.Auxiliary, true, CompiledInputSlotCardinality.ExactlyOne, [".bin"],
            new CompiledExactBytesInputLengthRequirement(4), new CompiledNoInputNormalization())],
            [new CompiledInputSpaceBinding("input", "source", CompiledInputInstancePolicy.Singleton)]);
        V2CompiledCompositionDetails details = new("profile", "1.0.0", ExperienceIds.GeneralMerge,
            CompositionKind.Merge, provenance, inputs, new CompiledRegionAccessContract([], []),
            new CompiledOutputNamingRequirement("synthetic.bin", false, CompiledOutputInvalidCharacterPolicy.Reject, []));
        return CompiledComposition.CreateV2(plan, details);
    }

    private static IcCompilationIdentity IcIdentity(string? changedField = null)
    {
        string unchangedHash = new('a', 64);
        string changedHash = new('b', 64);
        IcTreeSourceIdentity tree = new(changedField == "Tree.TreeDigest" ? changedHash : unchangedHash,
            changedField == "Tree.FileCount" ? 3 : 2, changedField == "Tree.SchemaVersion" ? 2 : 1);
        IcSourceReceipt receipt = new(
            changedField == "ReceiptSha256" ? changedHash : unchangedHash, tree,
            changedField == "SourcePath" ? "ic/changed.yaml" : "ic/synthetic.yaml",
            changedField == "SourceH1" ? changedHash : unchangedHash,
            changedField == "UnitH3" ? changedHash : unchangedHash);
        return new IcCompilationIdentity(receipt,
            changedField == "BindingId" ? "changed-binding" : "binding",
            changedField == "RuleId" ? "changed-rule" : "rule",
            changedField == "PlanId" ? "changed-plan" : "plan",
            changedField == "NamingId" ? "changed-naming" : "naming",
            changedField == "LayoutId" ? "changed-layout" : "layout",
            changedField == "MemberId" ? "changed-member" : "member");
    }
}
