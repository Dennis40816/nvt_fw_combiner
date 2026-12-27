using NvtFwCombiner.Contracts.Profiles;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.Composition;

internal static partial class CompositionProfileNormalizer
{
    // IC schema admission has already refused unknown fields.
    internal static CompositionInputSlotDefinition NormalizeInputSlot(YamlNode node)
    {
        const string path = "inputSlots[0]";
        YamlNode acceptance = Required(node, "acceptance");

        return Wrap(path, () => new CompositionInputSlotDefinition(
            Text(node, "slot-id"),
            Text(node, "role"),
            NormalizeArtifactClass(Text(node, "artifact-class"), $"{path}.artifactClass"),
            Boolean(Required(node, "required")),
            NormalizeCardinality(Text(node, "cardinality"), $"{path}.cardinality"),
            Strings(node, "accepted-extensions"),
            NormalizeLengthRule(Required(acceptance, "length-rule"), $"{path}.acceptance.lengthRule"),
            NormalizeInputNormalization(Required(acceptance, "normalization"), $"{path}.acceptance.normalization"),
            OptionalText(node, "not-applicable-reason")));
    }

    private static CompiledInputArtifactClass NormalizeArtifactClass(string value, string path)
    {
        return value switch
        {
            "tp-firmware" => CompiledInputArtifactClass.TpFirmware,
            "dp-firmware" => CompiledInputArtifactClass.DpFirmware,
            "reference-image" => CompiledInputArtifactClass.ReferenceImage,
            CompositionProfileWireTokens.CtrlRamReplacementArtifactClass =>
                CompiledInputArtifactClass.CtrlRamReplacement,
            "auxiliary" => CompiledInputArtifactClass.Auxiliary,
            _ => throw Error(path, "Unknown input artifact class."),
        };
    }

    private static CompiledInputSlotCardinality NormalizeCardinality(string value, string path)
    {
        return value switch
        {
            "exactly-one" => CompiledInputSlotCardinality.ExactlyOne,
            "zero-or-one" => CompiledInputSlotCardinality.ZeroOrOne,
            "one-or-more" => CompiledInputSlotCardinality.OneOrMore,
            _ => throw Error(path, "Unknown input slot cardinality."),
        };
    }

    // The IC schema does not admit every kind below.
    private static InputLengthRequirementDefinition NormalizeLengthRule(YamlNode rule, string path)
    {
        return Text(rule, "kind") switch
        {
            "exact-bytes" => Wrap(path, () => new CompiledExactBytesInputLengthRequirement(RequireRange(
                Hex(Required(rule, "bytes")),
                1,
                long.MaxValue,
                $"{path}.bytes"))),
            "exact-resolved-map-capacity" => new ResolvedMapCapacityInputLengthDefinition(),
            "bounded" => Wrap(path, () => new CompiledBoundedInputLengthRequirement(
                RequireRange(Hex(Required(rule, "minimum-bytes")), 1, long.MaxValue, $"{path}.minimumBytes"),
                RequireRange(Hex(Required(rule, "maximum-bytes")), 1, long.MaxValue, $"{path}.maximumBytes"))),
            "source-view-coverage" => Wrap(path, () =>
                new SourceViewCoverageInputLengthDefinition(
                    NormalizeExpectedLengths(rule, $"{path}.expectedOuterLengths"),
                    OptionalText(rule, "unexpected-outer-length-issue-code") is { } issueCode
                        ? CanonicalPolicyValueRules.RequireIssueCode(issueCode, "UnexpectedOuterLengthIssueCode")
                        : null)),
            _ => throw Error($"{path}.kind", "Unknown input length rule."),
        };
    }

    private static long[]? NormalizeExpectedLengths(YamlNode rule, string path)
    {
        return Optional(rule, "expected-outer-lengths") is { } lengths
            ? [.. Items(lengths).Select((value, index) => RequireRange(Hex(value), 1, long.MaxValue, $"{path}[{index}]"))]
            : null;
    }

    private static CompiledInputNormalization NormalizeInputNormalization(YamlNode normalization, string path)
    {
        return Text(normalization, "kind") switch
        {
            "none" => new CompiledNoInputNormalization(),
            "truncate-ctrlram" => Wrap(path, () => new CompiledTruncateCtrlRamInputNormalization(
                CanonicalPolicyValueRules.RequireIssueCode(
                    Text(normalization, "warning-issue-code"),
                    "WarningIssueCode"),
                CanonicalPolicyValueRules.RequireCanonicalId(Text(normalization, "evidence-ref"), "EvidenceRef"))),
            _ => throw Error($"{path}.kind", "Unknown input normalization."),
        };
    }
}
