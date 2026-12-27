using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Domain.Tests.Composition;

public sealed partial class CompiledCompositionTests
{
    /// <summary>Verifies V2 details retain the complete input slot policy instead of only plan-space geometry.</summary>
    [Fact]
    public void V2PlanArtifactRetainsCompleteInputSlotContract()
    {
        V2CompiledCompositionDetails details = Assert.IsType<V2CompiledCompositionDetails>(CreateV2().V2Details);

        CompiledInputSlotRequirement slot = Assert.Single(details.InputContract.Slots);
        Assert.Equal("input-slot", slot.SlotId);
        Assert.Equal("input", slot.Role);
        Assert.Equal(CompiledInputArtifactClass.ReferenceImage, slot.ArtifactClass);
        Assert.True(slot.Required);
        Assert.Equal(CompiledInputSlotCardinality.ExactlyOne, slot.Cardinality);
        Assert.Equal([".bin"], slot.AcceptedExtensions);
        Assert.Equal(4, Assert.IsType<CompiledExactResolvedMapCapacityInputLengthRequirement>(slot.LengthRequirement).Bytes);
        _ = Assert.IsType<CompiledNoInputNormalization>(slot.Normalization);
        CompiledInputSpaceBinding binding = Assert.Single(details.InputContract.SpaceBindings);
        Assert.Equal("input", binding.AddressSpaceId);
        Assert.Equal("input-slot", binding.SlotId);
        Assert.Equal(CompiledInputInstancePolicy.Singleton, binding.InstancePolicy);
    }

    /// <summary>Verifies input contract snapshots canonical declaration order and rejects ambiguous slot-to-space ownership.</summary>
    [Fact]
    public void V2InputContractCanonicalizesAndRejectsAmbiguousBindings()
    {
        CompiledInputSlotRequirement[] slots =
        [
            Slot("z-slot", "z"),
            Slot("a-slot", "a"),
        ];
        CompiledInputSpaceBinding[] bindings =
        [
            new CompiledInputSpaceBinding("z-space", "z-slot", CompiledInputInstancePolicy.Singleton),
            new CompiledInputSpaceBinding("a-space", "a-slot", CompiledInputInstancePolicy.Singleton),
        ];
        var contract = new CompiledInputContract(slots, bindings);
        slots[0] = Slot("changed", "changed");
        bindings[0] = new CompiledInputSpaceBinding("changed-space", "a-slot", CompiledInputInstancePolicy.Singleton);

        Assert.Equal(["a-slot", "z-slot"], contract.Slots.Select(static slot => slot.SlotId));
        Assert.Equal(["a-space", "z-space"], contract.SpaceBindings.Select(static binding => binding.AddressSpaceId));
        _ = Assert.Throws<ArgumentException>(() => new CompiledInputContract(
            [Slot("input-slot", "input"), Slot("input-slot", "duplicate")],
            [new CompiledInputSpaceBinding("input", "input-slot", CompiledInputInstancePolicy.Singleton)]));
        _ = Assert.Throws<ArgumentException>(() => new CompiledInputContract(
            [Slot("input-slot", "input")],
            [new CompiledInputSpaceBinding("input", "unknown", CompiledInputInstancePolicy.Singleton)]));
        _ = Assert.Throws<ArgumentException>(() => CompiledInputSlotTestFactory.Create(
            "input-slot",
            "input",
            CompiledInputArtifactClass.ReferenceImage,
            required: true,
            CompiledInputSlotCardinality.ExactlyOne,
            ["bin"],
            new CompiledExactResolvedMapCapacityInputLengthRequirement(4),
            new CompiledNoInputNormalization()));
    }

    /// <summary>Verifies every closed input length and normalization shape retains its typed payload.</summary>
    [Fact]
    public void V2InputSlotRequirementsRetainClosedLengthAndNormalizationPayloads()
    {
        CompiledInputSlotRequirement exact = CompiledInputSlotTestFactory.Create(
            "aux-exact", "aux", CompiledInputArtifactClass.Auxiliary, true, CompiledInputSlotCardinality.ExactlyOne,
            [".bin"], new CompiledExactBytesInputLengthRequirement(12), new CompiledNoInputNormalization());
        CompiledInputSlotRequirement bounded = CompiledInputSlotTestFactory.Create(
            "aux-bounded", "aux", CompiledInputArtifactClass.Auxiliary, true, CompiledInputSlotCardinality.ExactlyOne,
            [".bin"], new CompiledBoundedInputLengthRequirement(1, 12), new CompiledNoInputNormalization());
        CompiledInputSlotRequirement sourceView = CompiledInputSlotTestFactory.Create(
            "dp", "dp", CompiledInputArtifactClass.DpFirmware, true, CompiledInputSlotCardinality.ExactlyOne,
            [".bin"], new CompiledSourceViewCoverageInputLengthRequirement([12, 16], "DP_SIZE"), new CompiledNoInputNormalization());
        CompiledInputSlotRequirement tp = CompiledInputSlotTestFactory.Create(
            "tp", "tp", CompiledInputArtifactClass.TpFirmware, true, CompiledInputSlotCardinality.ExactlyOne,
            [".bin"], new CompiledSourceViewCoverageInputLengthRequirement(), new CompiledNoInputNormalization());
        CompiledInputSlotRequirement exactTp = CompiledInputSlotTestFactory.Create(
            "tp-exact", "tp", CompiledInputArtifactClass.TpFirmware, true, CompiledInputSlotCardinality.ExactlyOne,
            [".bin"], new CompiledExactBytesInputLengthRequirement(InputLengthPolicyLimits.MaximumTpFirmwareBytes),
            new CompiledNoInputNormalization());
        CompiledInputSlotRequirement truncated = CompiledInputSlotTestFactory.Create(
            "ctrlram", "ctrlram", CompiledInputArtifactClass.CtrlRamReplacement, true,
            CompiledInputSlotCardinality.ExactlyOne, [".bin"], new CompiledExactBytesInputLengthRequirement(16),
            new CompiledTruncateCtrlRamInputNormalization("CTRLRAM_TRUNCATED", "ctrlram-evidence"));

        Assert.Equal(12, Assert.IsType<CompiledExactBytesInputLengthRequirement>(exact.LengthRequirement).Bytes);
        Assert.Equal((1L, 12L), (
            Assert.IsType<CompiledBoundedInputLengthRequirement>(bounded.LengthRequirement).MinimumBytes,
            Assert.IsType<CompiledBoundedInputLengthRequirement>(bounded.LengthRequirement).MaximumBytes));
        CompiledSourceViewCoverageInputLengthRequirement sourceViewLength =
            Assert.IsType<CompiledSourceViewCoverageInputLengthRequirement>(sourceView.LengthRequirement);
        Assert.Equal("DP_SIZE", sourceViewLength.UnexpectedOuterLengthIssueCode);
        Assert.Equal([12L, 16L], sourceViewLength.ExpectedOuterLengths);
        _ = Assert.IsType<CompiledSourceViewCoverageInputLengthRequirement>(tp.LengthRequirement);
        Assert.Equal(
            InputLengthPolicyLimits.MaximumTpFirmwareBytes,
            Assert.IsType<CompiledExactBytesInputLengthRequirement>(exactTp.LengthRequirement).Bytes);
        Assert.Equal(262144, InputLengthPolicyLimits.MaximumTpFirmwareBytes);
        Assert.Equal(
            "CTRLRAM_TRUNCATED",
            Assert.IsType<CompiledTruncateCtrlRamInputNormalization>(truncated.Normalization).WarningIssueCode);
        _ = Assert.Throws<ArgumentException>(() => CompiledInputSlotTestFactory.Create(
            "bad-tp", "tp", CompiledInputArtifactClass.TpFirmware, true, CompiledInputSlotCardinality.ExactlyOne,
            [".bin"], new CompiledExactBytesInputLengthRequirement(
                InputLengthPolicyLimits.MaximumTpFirmwareBytes + 1), new CompiledNoInputNormalization()));
        _ = Assert.Throws<ArgumentException>(() => CompiledInputSlotTestFactory.Create(
            "bad-ctrlram-view", "ctrlram", CompiledInputArtifactClass.CtrlRamReplacement, true,
            CompiledInputSlotCardinality.ExactlyOne, [".bin"],
            new CompiledSourceViewCoverageInputLengthRequirement(), new CompiledNoInputNormalization()));
    }

    /// <summary>Verifies the typed input admission policy participates in V2 compilation identity.</summary>
    [Fact]
    public void V2FingerprintBindsInputAdmissionPolicy()
    {
        CompiledComposition baseline = CreateV2(inputContract: InputContract("source-role"));
        CompiledComposition roleVariant = CreateV2(inputContract: InputContract("different-role"));

        Assert.NotEqual(baseline.CompilationFingerprint, roleVariant.CompilationFingerprint);
    }

    /// <summary>No compilation context admits a required capability, whatever evidence it carries.</summary>
    [Fact]
    public void V2CompilationRefusesRequiredCapabilityAdmissions()
    {
        _ = Assert.Throws<ArgumentException>(() => CreateV2(
            requiredCapabilities: [DirectCapabilityAdmission("direct reason")]));
        FirmwareMapFactBinding<FirmwareCapabilityFact> wrongTarget = Binding(
            "different-member",
            "map",
            "capability-fact",
            new FirmwareCapabilityFact(
                "capability-fact",
                "ab-code",
                FirmwareCapabilityState.ConfirmedPresent,
                "reason",
                ["evidence"]));
        _ = Assert.Throws<ArgumentException>(() => CreateV2(
            requiredCapabilities: [wrongTarget]));
        FirmwareMapFactBinding<FirmwareCapabilityFact> absent = Binding(
            "NT-SYNTHETIC",
            "map",
            "capability-fact",
            new FirmwareCapabilityFact(
                "capability-fact",
                "ab-code",
                FirmwareCapabilityState.ConfirmedAbsent,
                "reason",
                ["evidence"]));
        _ = Assert.Throws<ArgumentException>(() => CreateV2(requiredCapabilities: [absent]));
    }

    private static CompiledInputSlotRequirement Slot(string slotId, string role)
    {
        return CompiledInputSlotTestFactory.Create(
            slotId,
            role,
            CompiledInputArtifactClass.ReferenceImage,
            required: true,
            CompiledInputSlotCardinality.ExactlyOne,
            [".bin"],
            new CompiledExactResolvedMapCapacityInputLengthRequirement(4),
            new CompiledNoInputNormalization());
    }

    private static CompiledInputContract InputContract(string role)
    {
        return new CompiledInputContract(
            [Slot("input-slot", role)],
            [new CompiledInputSpaceBinding("input", "input-slot", CompiledInputInstancePolicy.Singleton)]);
    }

    private static FirmwareMapFactBinding<FirmwareCapabilityFact> DirectCapabilityAdmission(string reason)
    {
        var capability = new FirmwareCapabilityFact(
            "capability-fact",
            "ab-code",
            FirmwareCapabilityState.ConfirmedPresent,
            reason,
            ["capability-evidence"]);
        return Binding("NT-SYNTHETIC", "map", "capability-fact", capability);
    }

    private static FirmwareMapFactBinding<FirmwareCapabilityFact> Binding(
        string memberId,
        string mapId,
        string capabilityFactId,
        FirmwareCapabilityFact capability)
    {
        var key = new FirmwareMapFactKey(memberId, mapId, FirmwareFactKind.Capability, capabilityFactId);
        var applicability = new FirmwareFactApplicability(
            ["standard-merge"],
            TopologyRequirement.NoTopologyConstraint(),
            4);
        return new FirmwareMapFactBinding<FirmwareCapabilityFact>(
            applicability,
            new FirmwareFactProvenance(key, capability, []));
    }
}
