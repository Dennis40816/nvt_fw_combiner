using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests;

/// <summary>Tests YAML normalization for v2 input slots and acceptance policies.</summary>
public sealed class CompositionProfileV2InputNormalizerTests
{
    private const string ExactMapCapacity = "kind: \"exact-resolved-map-capacity\"";
    private const string SourceView = "kind: \"source-view-coverage\"";
    private const string SourceViewWarning =
        "kind: \"source-view-coverage\"\nunexpected-outer-length-issue-code: \"DP_SIZE_WARNING\"";
    private const string None = "kind: \"none\"";
    private const string TruncateCtrlRam =
        "kind: \"truncate-ctrlram\"\nwarning-issue-code: \"CTRLRAM_TRUNCATED\"\nevidence-ref: \"ctrlram-truncation-evidence\"";
    private const string TpPolicy =
        "inputSlots[0]: TP firmware requires one approved unnormalized section or exact length rule.";

    /// <summary>Verifies every closed artifact class maps without fallback.</summary>
    [Fact]
    public void InputSlotMapsEveryArtifactClass()
    {
        CompositionInputSlotDefinition[] slots =
        [
            Normalize("tp-firmware", SourceView, None),
            Normalize("dp-firmware", ExactMapCapacity, None),
            Normalize("reference-image", ExactMapCapacity, None),
            Normalize("ctrlram-replacement", ExactBytes("0x10"), None),
            Normalize("auxiliary", ExactBytes("0x10"), None),
        ];

        Assert.Equal(Enum.GetValues<CompiledInputArtifactClass>(), slots.Select(static slot => slot.ArtifactClass));
        Assert.All(slots, static slot => Assert.Equal([".bin", ".hex"], slot.AcceptedExtensions));
    }

    /// <summary>Verifies every closed cardinality maps to its normalized value.</summary>
    [Fact]
    public void InputSlotMapsEveryCardinality()
    {
        (string Token, CompiledInputSlotCardinality Expected)[] cases =
        [
            ("exactly-one", CompiledInputSlotCardinality.ExactlyOne),
            ("zero-or-one", CompiledInputSlotCardinality.ZeroOrOne),
            ("one-or-more", CompiledInputSlotCardinality.OneOrMore),
        ];

        foreach ((string token, CompiledInputSlotCardinality expected) in cases)
        {
            CompositionInputSlotDefinition slot = Normalize("auxiliary", ExactBytes("0x1"), None, cardinality: token);
            Assert.Equal(expected, slot.Cardinality);
        }
    }

    /// <summary>Verifies all closed length rules preserve exact numeric values and diagnostics.</summary>
    [Fact]
    public void InputSlotMapsEveryLengthRule()
    {
        CompiledExactBytesInputLengthRequirement exact = Assert.IsType<CompiledExactBytesInputLengthRequirement>(
            Normalize("auxiliary", ExactBytes("0x10"), None).LengthRequirement);
        _ = Assert.IsType<ResolvedMapCapacityInputLengthDefinition>(
            Normalize("dp-firmware", ExactMapCapacity, None).LengthRequirement);
        CompiledBoundedInputLengthRequirement bounded = Assert.IsType<CompiledBoundedInputLengthRequirement>(
            Normalize("auxiliary", Bounded("0xA", "0x20"), None).LengthRequirement);
        SourceViewCoverageInputLengthDefinition dpWarning = Assert.IsType<SourceViewCoverageInputLengthDefinition>(
            Normalize("dp-firmware", SourceViewWarning, None).LengthRequirement);
        SourceViewCoverageInputLengthDefinition tpView = Assert.IsType<SourceViewCoverageInputLengthDefinition>(
            Normalize("tp-firmware", SourceView, None).LengthRequirement);

        Assert.Equal(16, exact.Bytes);
        Assert.Equal(10, bounded.MinimumBytes);
        Assert.Equal(32, bounded.MaximumBytes);
        Assert.Equal("DP_SIZE_WARNING", dpWarning.UnexpectedOuterLengthIssueCode);
        Assert.Empty(dpWarning.ExpectedOuterLengths);
        Assert.Null(tpView.UnexpectedOuterLengthIssueCode);
        Assert.Empty(tpView.ExpectedOuterLengths);
    }

    /// <summary>Verifies all transient normalization policies preserve their evidence and values.</summary>
    [Fact]
    public void InputSlotMapsEveryNormalization()
    {
        _ = Assert.IsType<CompiledNoInputNormalization>(
            Normalize("auxiliary", ExactBytes("0x10"), None).Normalization);
        CompiledTruncateCtrlRamInputNormalization truncation = Assert.IsType<CompiledTruncateCtrlRamInputNormalization>(
            Normalize("ctrlram-replacement", Bounded("0x1", "0x10"), TruncateCtrlRam).Normalization);

        Assert.Equal("CTRLRAM_TRUNCATED", truncation.WarningIssueCode);
        Assert.Equal("ctrlram-truncation-evidence", truncation.EvidenceRef);
    }

    /// <summary>Verifies profile wire identifiers remain canonical before entering compiled policy values.</summary>
    [Fact]
    public void InputSlotRejectsNonCanonicalNormalizationIdentifiers()
    {
        AssertRejected(
            "inputSlots[0].acceptance.normalization: Identifier is not in canonical lowercase form. (Parameter 'EvidenceRef')",
            () => Normalize("ctrlram-replacement", Bounded("0x1", "0x10"),
                "kind: \"truncate-ctrlram\"\nwarning-issue-code: \"CTRLRAM_TRUNCATED\"\nevidence-ref: \"Evidence\""));
        AssertRejected(
            "inputSlots[0].acceptance.normalization: Value is not a canonical issue code. (Parameter 'WarningIssueCode')",
            () => Normalize("ctrlram-replacement", Bounded("0x1", "0x10"),
                "kind: \"truncate-ctrlram\"\nwarning-issue-code: \"ctrlram-truncated\"\nevidence-ref: \"evidence\""));
    }

    /// <summary>Verifies canonical slot identity is enforced before the definition enters the Domain model.</summary>
    [Fact]
    public void InputSlotRejectsNonCanonicalSlotIdentifiers()
    {
        AssertRejected("inputSlots[0]: Identifier is not in canonical lowercase form. (Parameter 'slotId')",
            () => Normalize("auxiliary", ExactBytes("0x1"), None, slotId: "Input"));
        AssertRejected("inputSlots[0]: Identifier is not in canonical lowercase form. (Parameter 'role')",
            () => Normalize("auxiliary", ExactBytes("0x1"), None, role: "Source"));
    }

    /// <summary>Verifies unknown closed-union tokens fail at their exact discriminator paths.</summary>
    [Fact]
    public void InputSlotRejectsUnknownTokensWithPaths()
    {
        AssertRejected("inputSlots[0].artifactClass: Unknown input artifact class.",
            () => Normalize("future", ExactBytes("0x1"), None));
        AssertRejected("inputSlots[0].cardinality: Unknown input slot cardinality.",
            () => Normalize("auxiliary", ExactBytes("0x1"), None, cardinality: "future"));
        AssertRejected("inputSlots[0].acceptance.lengthRule.kind: Unknown input length rule.",
            () => Normalize("auxiliary", "kind: \"future\"", None));
        AssertRejected("inputSlots[0].acceptance.normalization.kind: Unknown input normalization.",
            () => Normalize("auxiliary", ExactBytes("0x1"), "kind: \"future\""));
    }

    /// <summary>Verifies exact integer parsing rejects fractions, overflow, and zero.</summary>
    [Fact]
    public void InputSlotRejectsInvalidNumericValuesWithPaths()
    {
        Assert.Equal(IcFileErrorCode.InvalidScalar,
            Assert.IsType<IcFileResult<YamlNode>.Failure>(RestrictedYamlReader.Read("bytes: 1.5")).Error.Code);
        Assert.Equal(IcFileErrorCode.InvalidHex, Assert.Throws<IcBindingException>(
            () => Normalize("auxiliary", ExactBytes("1.5"), None)).Error.Code);
        Assert.Equal(IcFileErrorCode.UnsignedOverflow, Assert.Throws<IcBindingException>(
            () => Normalize("auxiliary", ExactBytes("0x8000000000000000"), None)).Error.Code);
        AssertRejected("inputSlots[0].acceptance.lengthRule.bytes: Integer must be between 1 and 9223372036854775807.",
            () => Normalize("auxiliary", ExactBytes("0x0"), None));
    }

    /// <summary>Verifies graph-independent firmware policy errors remain attributable to the slot.</summary>
    [Fact]
    public void InputSlotRejectsInvalidFirmwarePolicyAtSlotPath()
    {
        AssertRejected(TpPolicy, () => Normalize("tp-firmware", ExactMapCapacity, None));
    }

    /// <summary>Verifies a source-view warning rule retains its declared outer-container expectations.</summary>
    [Fact]
    public void SourceViewWarningRetainsDeclaredOuterContainerLengths()
    {
        CompositionInputSlotDefinition slot = Normalize(
            "dp-firmware", SourceViewWarning + "\nexpected-outer-lengths: [\"0x80000\", \"0x200000\"]", None);

        SourceViewCoverageInputLengthDefinition rule = Assert.IsType<SourceViewCoverageInputLengthDefinition>(
            slot.LengthRequirement);
        Assert.Equal([0x80000L, 0x200000L], rule.ExpectedOuterLengths);
        Assert.Equal("DP_SIZE_WARNING", rule.UnexpectedOuterLengthIssueCode);
    }

    /// <summary>Verifies an exact TP source is admitted only within the fixed 256 KiB owner limit.</summary>
    [Fact]
    public void ExactTpInputRetainsExactGeometryWithinTheOwnerLimit()
    {
        CompositionInputSlotDefinition exact = Normalize("tp-firmware", ExactBytes("0x40000"), None);

        Assert.Equal(262144, Assert.IsType<CompiledExactBytesInputLengthRequirement>(exact.LengthRequirement).Bytes);
        AssertRejected(TpPolicy, () => Normalize("tp-firmware", ExactBytes("0x40001"), None));
    }

    /// <summary>Verifies source-view outer-container lengths fail closed when their declaration is not canonical.</summary>
    [Fact]
    public void SourceViewWarningRejectsUnsortedOuterContainerLengths()
    {
        AssertRejected(
            "inputSlots[0].acceptance.lengthRule: Expected outer lengths must be positive and strictly ascending. (Parameter 'expectedOuterLengths')",
            () => Normalize("dp-firmware",
                SourceViewWarning + "\nexpected-outer-lengths: [\"0x200000\", \"0x80000\"]", None));
    }

    private static void AssertRejected(string reason, Func<CompositionInputSlotDefinition> normalize)
    {
        IcFileError error = Assert.Throws<IcBindingException>(() => _ = normalize()).Error;

        Assert.Equal(IcFileErrorCode.InvalidField, error.Code);
        Assert.Equal("inputs", error.Subject);
        Assert.Equal(reason, error.RelatedSubject);
    }

    // The slot is read through the rule binder, the one entry that reaches input normalization.
    private static CompositionInputSlotDefinition Normalize(
        string artifactClass,
        string lengthRule,
        string normalization,
        string cardinality = "exactly-one",
        string slotId = "input",
        string role = "source")
    {
        string nested = "\n" + new string(' ', 12);
        string text = $"""
            rule: "rule"
            contracts:
              -
                id: "contract"
                inputs:
                  -
                    slot-id: "{slotId}"
                    role: "{role}"
                    artifact-class: "{artifactClass}"
                    required: true
                    cardinality: "{cardinality}"
                    accepted-extensions: [".hex", ".bin"]
                    acceptance:
                      length-rule:
                        {lengthRule.Replace("\n", nested, StringComparison.Ordinal)}
                      normalization:
                        {normalization.Replace("\n", nested, StringComparison.Ordinal)}
                bindings: []
                groups: []
                access: []
                views: []
            """;
        IcRule rule = IcRuleBinder.Rule(IcFiles.IcFileAssertions.Success(RestrictedYamlReader.Read(text)));
        return Assert.Single(rule.Contracts["contract"].Inputs);
    }

    private static string ExactBytes(string bytes)
    {
        return $"kind: \"exact-bytes\"\nbytes: \"{bytes}\"";
    }

    private static string Bounded(string minimumBytes, string maximumBytes)
    {
        return $"kind: \"bounded\"\nminimum-bytes: \"{minimumBytes}\"\nmaximum-bytes: \"{maximumBytes}\"";
    }
}
