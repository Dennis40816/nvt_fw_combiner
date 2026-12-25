using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.ProfileContract.Tests;

/// <summary>Tests immutable map-independent v2 input slot policy.</summary>
public sealed class CompositionProfileV2InputTests
{
    /// <summary>Verifies closed length rules retain checked typed values.</summary>
    [Fact]
    public void LengthRulesKeepClosedTypedValues()
    {
        var exact = new CompiledExactBytesInputLengthRequirement(16);
        var map = new ResolvedMapCapacityInputLengthDefinition();
        var bounded = new CompiledBoundedInputLengthRequirement(4, 32);
        var sourceViewWithResolvedContainer = new SourceViewCoverageInputLengthDefinition(
            unexpectedOuterLengthIssueCode: "DP_SIZE_WARNING");
        var sourceViewWithContainers = new SourceViewCoverageInputLengthDefinition(
            [0x80000, 0x200000],
            "DP_SIZE_WARNING");

        Assert.Equal(16, exact.Bytes);
        _ = Assert.IsType<ResolvedMapCapacityInputLengthDefinition>(map);
        Assert.Equal(4, bounded.MinimumBytes);
        Assert.Equal(32, bounded.MaximumBytes);
        Assert.Equal("DP_SIZE_WARNING", sourceViewWithResolvedContainer.UnexpectedOuterLengthIssueCode);
        Assert.Empty(sourceViewWithResolvedContainer.ExpectedOuterLengths);
        Assert.Equal([0x80000L, 0x200000L], sourceViewWithContainers.ExpectedOuterLengths);
    }

    /// <summary>Verifies invalid lengths and issue codes never enter normalized rules.</summary>
    [Fact]
    public void LengthRulesRejectInvalidValues()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new CompiledExactBytesInputLengthRequirement(0));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new CompiledBoundedInputLengthRequirement(0, 4));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new CompiledBoundedInputLengthRequirement(8, 4));
        _ = Assert.Throws<ArgumentException>(() => new SourceViewCoverageInputLengthDefinition([], "DP_SIZE_WARNING"));
        _ = Assert.Throws<ArgumentException>(() => new SourceViewCoverageInputLengthDefinition([0], "DP_SIZE_WARNING"));
        _ = Assert.Throws<ArgumentException>(() => new SourceViewCoverageInputLengthDefinition([8, 8], "DP_SIZE_WARNING"));
        _ = Assert.Throws<ArgumentException>(() => new SourceViewCoverageInputLengthDefinition([9, 8], "DP_SIZE_WARNING"));
        _ = Assert.Throws<ArgumentException>(() => new SourceViewCoverageInputLengthDefinition(
            [.. Enumerable.Range(1, InputLengthPolicyLimits.MaximumExpectedInputLengths + 1).Select(static value => (long)value)],
            "DP_SIZE_WARNING"));
    }

    /// <summary>Verifies canonical compiled normalization values retain exact byte and issue policy.</summary>
    [Fact]
    public void NormalizationValuesRetainExactPolicy()
    {
        _ = new CompiledNoInputNormalization();
        var truncation = new CompiledTruncateCtrlRamInputNormalization(
            "CTRLRAM_TRUNCATED",
            "truncation-evidence");

        Assert.Equal("CTRLRAM_TRUNCATED", truncation.WarningIssueCode);
        Assert.Equal("truncation-evidence", truncation.EvidenceRef);
        _ = Assert.Throws<ArgumentException>(() => Slot(
            CompiledInputArtifactClass.CtrlRamReplacement,
            new CompiledBoundedInputLengthRequirement(1, 16),
            new CompiledTruncateCtrlRamInputNormalization("CTRLRAM_TRUNCATED", "Evidence")));
        _ = Assert.Throws<ArgumentException>(() => Slot(
            CompiledInputArtifactClass.CtrlRamReplacement,
            new CompiledBoundedInputLengthRequirement(1, 16),
            new CompiledTruncateCtrlRamInputNormalization("ctrlram-truncated", "evidence")));
    }

    /// <summary>Verifies every artifact class accepts its approved map-independent policy shape.</summary>
    [Fact]
    public void ArtifactClassesAcceptApprovedPolicies()
    {
        CompositionInputSlotDefinition tp = Slot(
            CompiledInputArtifactClass.TpFirmware,
            new SourceViewCoverageInputLengthDefinition(),
            new CompiledNoInputNormalization());
        CompositionInputSlotDefinition exactTp = Slot(
            CompiledInputArtifactClass.TpFirmware,
            new CompiledExactBytesInputLengthRequirement(InputLengthPolicyLimits.MaximumTpFirmwareBytes),
            new CompiledNoInputNormalization());
        CompositionInputSlotDefinition sourceView = Slot(
            CompiledInputArtifactClass.DpFirmware,
            new SourceViewCoverageInputLengthDefinition(unexpectedOuterLengthIssueCode: "DP_SIZE_WARNING"),
            new CompiledNoInputNormalization());
        CompositionInputSlotDefinition mappedDp = Slot(
            CompiledInputArtifactClass.DpFirmware,
            new ResolvedMapCapacityInputLengthDefinition(),
            new CompiledNoInputNormalization());
        CompositionInputSlotDefinition reference = Slot(
            CompiledInputArtifactClass.ReferenceImage,
            new ResolvedMapCapacityInputLengthDefinition(),
            new CompiledNoInputNormalization());
        CompositionInputSlotDefinition ctrlRam = Slot(
            CompiledInputArtifactClass.CtrlRamReplacement,
            new CompiledBoundedInputLengthRequirement(1, 4096),
            new CompiledTruncateCtrlRamInputNormalization("CTRLRAM_TRUNCATED", "truncation-evidence"));
        CompositionInputSlotDefinition auxiliary = Slot(
            CompiledInputArtifactClass.Auxiliary,
            new CompiledExactBytesInputLengthRequirement(32),
            new CompiledNoInputNormalization(),
            required: false,
            cardinality: CompiledInputSlotCardinality.OneOrMore);
        CompositionInputSlotDefinition auxiliaryView = Slot(
            CompiledInputArtifactClass.Auxiliary,
            new SourceViewCoverageInputLengthDefinition([16], "INPUT_OUTER_LENGTH"),
            new CompiledNoInputNormalization());

        Assert.Equal(CompiledInputArtifactClass.TpFirmware, tp.ArtifactClass);
        Assert.Equal(
            InputLengthPolicyLimits.MaximumTpFirmwareBytes,
            Assert.IsType<CompiledExactBytesInputLengthRequirement>(exactTp.LengthRequirement).Bytes);
        _ = Assert.IsType<SourceViewCoverageInputLengthDefinition>(sourceView.LengthRequirement);
        _ = Assert.IsType<ResolvedMapCapacityInputLengthDefinition>(mappedDp.LengthRequirement);
        Assert.Equal(CompiledInputArtifactClass.ReferenceImage, reference.ArtifactClass);
        _ = Assert.IsType<CompiledTruncateCtrlRamInputNormalization>(ctrlRam.Normalization);
        Assert.False(auxiliary.Required);
        Assert.Equal(CompiledInputSlotCardinality.OneOrMore, auxiliary.Cardinality);
        _ = Assert.IsType<SourceViewCoverageInputLengthDefinition>(
            auxiliaryView.LengthRequirement);
    }

    /// <summary>Verifies firmware-specific size and normalization policy fails closed.</summary>
    [Fact]
    public void ArtifactClassesRejectUnapprovedPolicies()
    {
        _ = Assert.Throws<ArgumentException>(() => Slot(
            CompiledInputArtifactClass.TpFirmware,
            new ResolvedMapCapacityInputLengthDefinition(),
            new CompiledNoInputNormalization()));
        _ = Assert.Throws<ArgumentException>(() => Slot(
            CompiledInputArtifactClass.TpFirmware,
            new CompiledExactBytesInputLengthRequirement(InputLengthPolicyLimits.MaximumTpFirmwareBytes + 1),
            new CompiledNoInputNormalization()));
        _ = Assert.Throws<ArgumentException>(() => Slot(
            CompiledInputArtifactClass.DpFirmware,
            new CompiledExactBytesInputLengthRequirement(16),
            new CompiledNoInputNormalization()));
        _ = Assert.Throws<ArgumentException>(() => Slot(
            CompiledInputArtifactClass.ReferenceImage,
            new CompiledBoundedInputLengthRequirement(1, 16),
            new CompiledNoInputNormalization()));
        _ = Assert.Throws<ArgumentException>(() => Slot(
            CompiledInputArtifactClass.DpFirmware,
            new ResolvedMapCapacityInputLengthDefinition(),
            new CompiledTruncateCtrlRamInputNormalization("CTRLRAM_TRUNCATED", "truncation-evidence")));
        _ = Assert.Throws<ArgumentException>(() => Slot(
            CompiledInputArtifactClass.ReferenceImage,
            new SourceViewCoverageInputLengthDefinition([16], "INPUT_OUTER_LENGTH"),
            new CompiledNoInputNormalization()));
        _ = Assert.Throws<ArgumentException>(() => Slot(
            CompiledInputArtifactClass.CtrlRamReplacement,
            new SourceViewCoverageInputLengthDefinition(),
            new CompiledNoInputNormalization()));
    }

    /// <summary>Verifies slot cardinality, extensions, and caller collections stay canonical and immutable.</summary>
    [Fact]
    public void SlotIdentityAndExtensionsAreClosedAndImmutable()
    {
        var extensions = new List<string> { ".BIN", ".bin" };
        CompositionInputSlotDefinition slot = Slot(
            CompiledInputArtifactClass.Auxiliary,
            new CompiledExactBytesInputLengthRequirement(8),
            new CompiledNoInputNormalization(),
            extensions: extensions);
        extensions.Clear();

        Assert.Equal([".BIN", ".bin"], slot.AcceptedExtensions);
        _ = Assert.Throws<ArgumentException>(() => Slot(
            CompiledInputArtifactClass.Auxiliary,
            new CompiledExactBytesInputLengthRequirement(8),
            new CompiledNoInputNormalization(),
            extensions: []));
        _ = Assert.Throws<ArgumentException>(() => Slot(
            CompiledInputArtifactClass.Auxiliary,
            new CompiledExactBytesInputLengthRequirement(8),
            new CompiledNoInputNormalization(),
            extensions: ["bin"]));
        _ = Assert.Throws<ArgumentException>(() => Slot(
            CompiledInputArtifactClass.Auxiliary,
            new CompiledExactBytesInputLengthRequirement(8),
            new CompiledNoInputNormalization(),
            extensions: [".bin", ".bin"]));
    }

    /// <summary>Verifies independent required/cardinality state and enum carriers remain closed.</summary>
    [Fact]
    public void SlotKeepsRequiredAndCardinalityIndependentAndRejectsUnknownEnums()
    {
        CompositionInputSlotDefinition requiredOptionalCardinality = Slot(
            CompiledInputArtifactClass.Auxiliary,
            new CompiledExactBytesInputLengthRequirement(8),
            new CompiledNoInputNormalization(),
            required: true,
            cardinality: CompiledInputSlotCardinality.ZeroOrOne);

        Assert.True(requiredOptionalCardinality.Required);
        Assert.Equal(CompiledInputSlotCardinality.ZeroOrOne, requiredOptionalCardinality.Cardinality);
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => Slot(
            (CompiledInputArtifactClass)99,
            new CompiledExactBytesInputLengthRequirement(8),
            new CompiledNoInputNormalization()));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => Slot(
            CompiledInputArtifactClass.Auxiliary,
            new CompiledExactBytesInputLengthRequirement(8),
            new CompiledNoInputNormalization(),
            required: true,
            cardinality: (CompiledInputSlotCardinality)99));
    }

    private static CompositionInputSlotDefinition Slot(
        CompiledInputArtifactClass artifactClass,
        InputLengthRequirementDefinition lengthRequirement,
        CompiledInputNormalization normalization,
        bool required = true,
        CompiledInputSlotCardinality cardinality = CompiledInputSlotCardinality.ExactlyOne,
        IEnumerable<string>? extensions = null)
    {
        return new CompositionInputSlotDefinition(
            "source-input",
            "source",
            artifactClass,
            required,
            cardinality,
            extensions ?? [".bin"],
            lengthRequirement,
            normalization);
    }
}
