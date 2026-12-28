// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Domain.Tests.Composition;

/// <summary>Checks IC physical provenance and fingerprint coverage independently of family identities.</summary>
public sealed class IcPhysicalMapContextTests
{
    /// <summary>Physical IC contexts preserve geometry and refuse to impersonate a family resolution.</summary>
    [Fact]
    public void PhysicalContextRetainsIcIdentityWithoutClaimingFamilyIdentity()
    {
        CompiledComposition composition = CreateComposition();
        IcPhysicalMapCompilationContext context = Assert.IsType<IcPhysicalMapCompilationContext>(composition.V2Details.Provenance.Context);

        Assert.Equal(Identity(), context.IcIdentity);
        Assert.Equal(new CompositionContextFacts(V2CompilationContextKind.ResolvedMap, ExperienceIds.StandardMerge), context.ContractFacts);
        Assert.Equal("flash", context.Geometry.AddressSpaceId);
        Assert.Equal(8, context.Geometry.CapacityBytes);
        Assert.Equal(new IcPhysicalBankContext("a", "lower", new ByteRange(0, 4)), context.Banks[0]);
        Assert.Equal(new IcPhysicalBankContext("b", "upper", new ByteRange(4, 4)), context.Banks[1]);
        Assert.Empty(context.BankInstances);
        _ = Assert.Throws<InvalidOperationException>(() => context.FamilyId);
        _ = Assert.Throws<InvalidOperationException>(() => composition.V2Details.Provenance.ResolvedMap);
        Assert.Equal(CompiledCompositionEligibility.V2PlanCompiled, composition.Eligibility);
    }

    /// <summary>Changed physical context facts participate even after capability binding.</summary>
    [Theory]
    [InlineData("map")]
    [InlineData("space")]
    [InlineData("geometry")]
    [InlineData("bank")]
    [InlineData("count")]
    [InlineData("label")]
    [InlineData("source")]
    [InlineData("source-id")]
    [InlineData("mode")]
    [InlineData("receipt")]
    public void PhysicalContextChangesBothCompilationFingerprints(string changedField)
    {
        CompiledComposition baseline = CreateComposition();
        CompiledComposition changed = CreateComposition(changedField);
        string capability = new('c', 64);

        Assert.NotEqual(baseline.CompilationFingerprint, changed.CompilationFingerprint);
        Assert.NotEqual(baseline.BindCapabilityFingerprint(capability).CompilationFingerprint,
            changed.BindCapabilityFingerprint(capability).CompilationFingerprint);
    }

    /// <summary>
    /// Records today's identity split: a new map name, topology label or grouping level moves the compilation
    /// fingerprint while the executable rule plan stays the same.
    /// </summary>
    [Theory]
    [InlineData("display-name")]
    [InlineData("label")]
    [InlineData("grouping")]
    public void PresentationChangeMovesCompilationFingerprintButNotRulePlan(string changedField)
    {
        CompiledComposition baseline = CreateComposition();
        CompiledComposition changed = CreateComposition(changedField);

        Assert.NotEqual(baseline.CompilationFingerprint, changed.CompilationFingerprint);
        Assert.Equal(CompiledComposition.FingerprintRulePlan(baseline.Plan),
            CompiledComposition.FingerprintRulePlan(changed.Plan));
    }

    /// <summary>Equivalent independent IC physical values have identical compilation identities.</summary>
    [Fact]
    public void EqualPhysicalContextsPreserveFingerprint()
    {
        Assert.Equal(CreateComposition().CompilationFingerprint, CreateComposition().CompilationFingerprint);
    }

    /// <summary>A bank cannot claim a different physical extent from its explicit region instance.</summary>
    [Fact]
    public void BankRangeDriftIsRejected()
    {
        _ = Assert.Throws<ArgumentException>(() => new IcPhysicalMapCompilationContext(Identity(),
            ExperienceIds.CtrlRamReplace, "map", Geometry(),
            [new IcPhysicalBankContext("a", "lower", new ByteRange(0, 3))]));
    }

    /// <summary>Overlapping bank declarations are rejected even if both named regions exist.</summary>
    [Fact]
    public void OverlappingBankInstancesAreRejected()
    {
        _ = Assert.Throws<ArgumentException>(() => new IcPhysicalMapCompilationContext(Identity(),
            ExperienceIds.CtrlRamReplace, "map", Geometry(),
            [new IcPhysicalBankContext("a", "root", new ByteRange(0, 8)),
                new IcPhysicalBankContext("b", "upper", new ByteRange(4, 4))]));
    }

    /// <summary>Logical output cannot acquire physical IC map provenance.</summary>
    [Fact]
    public void LogicalWorkflowIsRejected()
    {
        _ = Assert.Throws<ArgumentException>(() => new IcPhysicalMapCompilationContext(Identity(),
            ExperienceIds.GeneralMerge, "map", Geometry(), []));
    }

    /// <summary>A source envelope must be bound to the exact physical template.</summary>
    [Fact]
    public void EnvelopeTemplateDriftIsRejected()
    {
        SourceEnvelopeExtent envelope = new("source", "root", "other", 8, 16, [8], "length-warning");

        _ = Assert.Throws<ArgumentException>(() => new IcPhysicalMapCompilationContext(Identity(),
            ExperienceIds.StandardMerge, "map", Geometry(), [], sourceEnvelope: envelope));
    }

    /// <summary>A source envelope must name a physical top-level root starting at zero.</summary>
    [Fact]
    public void EnvelopeRootDriftIsRejected()
    {
        SourceEnvelopeExtent envelope = new("source", "missing-root", "map", 8, 16, [8], "length-warning");

        _ = Assert.Throws<ArgumentException>(() => new IcPhysicalMapCompilationContext(Identity(),
            ExperienceIds.StandardMerge, "map", Geometry(), [], sourceEnvelope: envelope));
    }
    private static CompiledComposition CreateComposition(string? changedField = null)
    {
        FirmwareMapGeometry geometry = Geometry(changedField);
        string mode = changedField == "mode" ? ExperienceIds.CtrlRamReplace : ExperienceIds.StandardMerge;
        IcCompilationIdentity identity = Identity(changedField);
        TopologySelection topology = new(changedField == "count" ? 2 : 1,
            changedField == "label" ? "changed" : "single",
            changedField == "source" ? TopologySelectionSource.Derived : TopologySelectionSource.Requested,
            changedField == "source-id" ? "changed" : "selection");
        IcPhysicalMapCompilationContext context = new(identity, mode, changedField == "map" ? "changed" : "map", geometry,
            [new IcPhysicalBankContext(changedField == "bank" ? "changed" : "a", "lower", new ByteRange(0, 4)),
                new IcPhysicalBankContext("b", "upper", new ByteRange(4, 4))], topology,
            displayName: changedField == "display-name" ? "renamed map" : null);
        V2CompilationProvenance provenance = new(identity, context,
            new CompiledProfilePromotion(CompiledProfilePromotionStage.Compilable, []), ["synthetic-physical-map-evidence"], [], []);
        V2CompiledCompositionDetails details = new("profile", "1.0.0", mode,
            changedField == "mode" ? CompositionKind.Replace : CompositionKind.Merge,
            provenance, InputContract(), new CompiledRegionAccessContract([], []),
            new CompiledOutputNamingRequirement("synthetic.bin", false, CompiledOutputInvalidCharacterPolicy.Reject, []));
        CompositionPlan plan = new(ImageInitialization.Blank(CompositionAddressSpaceIds.OutputImage, 8, 0),
            [new AddressSpace("input", 8, AddressSpaceMutability.Immutable, allowedInputLengths: [8]),
                new AddressSpace(CompositionAddressSpaceIds.OutputImage, 8, AddressSpaceMutability.Mutable)],
            [CompositionOperation.CopyRange("copy-input", 10, "input", new ByteRange(0, 8),
                CompositionAddressSpaceIds.OutputImage, new ByteRange(0, 8), OverlapPolicy.Reject, "copy synthetic immutable input")]);
        return CompiledComposition.CreateV2(plan, details);
    }

    private static CompiledInputContract InputContract()
    {
        return new CompiledInputContract(
            [CompiledInputSlotTestFactory.Create("input-slot", "input", CompiledInputArtifactClass.ReferenceImage, required: true,
                CompiledInputSlotCardinality.ExactlyOne, [".bin"], new CompiledExactResolvedMapCapacityInputLengthRequirement(8),
                new CompiledNoInputNormalization())],
            [new CompiledInputSpaceBinding("input", "input-slot", CompiledInputInstancePolicy.Singleton)]);
    }

    private static FirmwareMapGeometry Geometry(string? changedField = null)
    {
        List<FirmwareRegion> regions =
        [
            new FirmwareRegion("root", null, FirmwareRegionOwner.System, FirmwareRegionKind.Image,
                new ByteRange(0, 8), FirmwareWriteConstraint.ExplicitRange),
            new FirmwareRegion("lower", "root", FirmwareRegionOwner.System, FirmwareRegionKind.Code,
                new ByteRange(0, 4), changedField == "geometry" ? FirmwareWriteConstraint.WholeRegion : FirmwareWriteConstraint.ExplicitRange),
            new FirmwareRegion("upper", "root", FirmwareRegionOwner.System, FirmwareRegionKind.Code,
                new ByteRange(4, 4), FirmwareWriteConstraint.ExplicitRange),
        ];
        if (changedField == "grouping")
        {
            // A parent must be split completely by its children, so grouping changes by adding a level.
            regions.Add(new FirmwareRegion("upper-first", "upper", FirmwareRegionOwner.System, FirmwareRegionKind.Code,
                new ByteRange(4, 2), FirmwareWriteConstraint.ExplicitRange));
            regions.Add(new FirmwareRegion("upper-second", "upper", FirmwareRegionOwner.System, FirmwareRegionKind.Code,
                new ByteRange(6, 2), FirmwareWriteConstraint.ExplicitRange));
        }

        return new FirmwareMapGeometry(changedField == "space" ? "other-flash" : "flash", 8, regions);
    }

    private static IcCompilationIdentity Identity(string? changedField = null)
    {
        string digest = new('a', 64);
        return new IcCompilationIdentity(changedField == "receipt" ? new string('b', 64) : digest,
            new IcTreeSourceIdentity(digest, 1, 1), "ic/synthetic.yaml", digest,
            "binding", "rule", "plan", "naming", digest, "layout", "member");
    }
}
