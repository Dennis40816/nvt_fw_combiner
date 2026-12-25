// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Pins the bound input slots of every declared contract and the rejection of bad input facts.</summary>
public sealed class IcInputSlotBindingTests
{
    /// <summary>Every field of every declared input slot survives binding, checked by an independent reading.</summary>
    [Fact]
    public void EveryContractInputBindsEveryDeclaredField()
    {
        IcFileSource[] sources = IcFileTreeLoaderTests.Snapshot();
        IcRuleCatalog catalog = IcFileAssertions.Success(IcFileTreeLoader.Load(sources));
        List<string> declared = [];
        List<string> bound = [];
        foreach (IcFileSource source in sources.Where(static item => item.Path.StartsWith("rules/", StringComparison.Ordinal)))
        {
            YamlNode document = IcFileAssertions.Success(RestrictedYamlReader.Read(source.Text));
            string rule = Text(document, "rule");
            YamlNode[] contracts = [.. Items(document, "contracts")];
            Assert.Equal(contracts.Length, catalog.Rules[rule].Contracts.Count);
            foreach (YamlNode contract in contracts)
            {
                string id = Text(contract, "id");
                YamlNode inputs = Optional(contract, "inputs")
                    ?? Required(contracts.Single(item => Text(item, "id") == Text(contract, "extends")), "inputs");
                declared.AddRange(Items(inputs).Select(input => $"{rule}/{id} {Declared(input)}"));
                bound.AddRange(catalog.Rules[rule].Contracts[id].Inputs.Select(slot => $"{rule}/{id} {Bound(slot)}"));
            }
        }

        Assert.Equal(declared, bound);
        Assert.Equal(113, bound.Count);
    }

    /// <summary>A misspelled or unknown field at any depth of an input is refused by schema admission.</summary>
    [Theory]
    [InlineData("slot-id: \"tp-input\"", "slot-id: \"tp-input\"\n        slot-name: \"tp\"", "slot-name")]
    [InlineData("acceptance:", "acceptance:\n          length-limit: \"0x1\"", "length-limit")]
    [InlineData("kind: \"source-view-coverage\"", "kind: \"source-view-coverage\"\n            maximum-bytes: \"0x1\"", "maximum-bytes")]
    [InlineData("normalization:\n            kind: \"none\"", "normalization:\n            kind: \"none\"\n            fill-byte: \"0xFF\"", "fill-byte")]
    [InlineData("not-applicable-reason:", "not-applicable-reson:", "not-applicable-reson")]
    public void UnknownInputFieldIsRejected(string before, string after, string field)
    {
        ArgumentNullException.ThrowIfNull(before);
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce("rules/standard-merge.yaml", before, after);

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), IcFileErrorCode.UnknownField);

        Assert.EndsWith("." + field, error.Subject, StringComparison.Ordinal);
        Assert.Equal("rules/standard-merge.yaml", error.SourcePath);
    }

    /// <summary>Values the schema admits but the input policy refuses keep their code and reason.</summary>
    [Theory]
    [InlineData("rules/customized-merge.yaml", "minimum-bytes: \"0x1\"", "minimum-bytes: \"0x0\"",
        "InvalidField", "inputSlots[0].acceptance.lengthRule.minimumBytes: Integer must be between 1 and 9223372036854775807.")]
    [InlineData("rules/customized-merge.yaml", "maximum-bytes: \"0x7FFFFFFF\"", "maximum-bytes: \"0x0\"",
        "InvalidField", "inputSlots[0].acceptance.lengthRule.maximumBytes: Integer must be between 1 and 9223372036854775807.")]
    [InlineData("rules/standard-merge.yaml", "kind: \"source-view-coverage\"",
        "kind: \"source-view-coverage\"\n            expected-outer-lengths: [\"0x0\"]\n            unexpected-outer-length-issue-code: \"OUTER\"",
        "InvalidField", "inputSlots[0].acceptance.lengthRule.expectedOuterLengths[0]: Integer must be between 1 and 9223372036854775807.")]
    [InlineData("rules/customized-merge.yaml", "minimum-bytes: \"0x1\"", "minimum-bytes: \"0x8000000000000000\"",
        "UnsignedOverflow", null)]
    [InlineData("rules/customized-merge.yaml", "minimum-bytes: \"0x1\"", "minimum-bytes: \"0x10000000000000000\"",
        "UnsignedOverflow", null)]
    public void SchemaAdmittedInvalidInputValueIsRejected(string path, string before, string after, string code, string? reason)
    {
        ArgumentNullException.ThrowIfNull(before);
        IcFileSource[] sources = IcFileTreeLoaderTests.ReplaceOnce(path, before, after);

        IcFileError error = IcFileAssertions.Failure(IcFileTreeLoader.Load(sources), Enum.Parse<IcFileErrorCode>(code));

        Assert.Equal(reason, error.RelatedSubject);
        Assert.Equal(reason is null ? null : "inputs", error.Subject);
        Assert.Equal(path, error.SourcePath);
        Assert.True(error.Mark.Line > 0);
    }

    private static string Declared(YamlNode input)
    {
        YamlNode acceptance = Required(input, "acceptance");
        return Line(
            Text(input, "slot-id"), Text(input, "role"), Text(input, "artifact-class"),
            Boolean(Required(input, "required")), Text(input, "cardinality"),
            string.Join(',', Strings(input, "accepted-extensions").Order(StringComparer.Ordinal)),
            DeclaredLength(Required(acceptance, "length-rule")),
            DeclaredNormalization(Required(acceptance, "normalization")),
            OptionalText(input, "not-applicable-reason"));
    }

    private static string DeclaredLength(YamlNode rule)
    {
        return Text(rule, "kind") switch
        {
            "exact-bytes" => Line("exact-bytes", Number(Text(rule, "bytes"))),
            "exact-resolved-map-capacity" => "exact-resolved-map-capacity",
            "bounded" => Line("bounded", Number(Text(rule, "minimum-bytes")), Number(Text(rule, "maximum-bytes"))),
            "source-view-coverage" => Line("source-view-coverage",
                string.Join(',', Strings(rule, "expected-outer-lengths").Select(Number)),
                OptionalText(rule, "unexpected-outer-length-issue-code"), null, null, null),
            _ => throw new InvalidOperationException($"Unpinned length rule '{Text(rule, "kind")}'."),
        };
    }

    private static string DeclaredNormalization(YamlNode normalization)
    {
        return Text(normalization, "kind") switch
        {
            "none" => "none",
            "truncate-ctrlram" => Line("truncate-ctrlram",
                Text(normalization, "warning-issue-code"), Text(normalization, "evidence-ref")),
            _ => throw new InvalidOperationException($"Unpinned normalization '{Text(normalization, "kind")}'."),
        };
    }

    private static string Bound(CompositionInputSlotDefinition slot)
    {
        string artifactClass = slot.ArtifactClass switch
        {
            CompiledInputArtifactClass.TpFirmware => "tp-firmware",
            CompiledInputArtifactClass.DpFirmware => "dp-firmware",
            CompiledInputArtifactClass.ReferenceImage => "reference-image",
            CompiledInputArtifactClass.CtrlRamReplacement => "ctrlram-replacement",
            CompiledInputArtifactClass.Auxiliary => "auxiliary",
            _ => throw new InvalidOperationException($"Unpinned artifact class '{slot.ArtifactClass}'."),
        };
        string cardinality = slot.Cardinality switch
        {
            CompiledInputSlotCardinality.ExactlyOne => "exactly-one",
            CompiledInputSlotCardinality.ZeroOrOne => "zero-or-one",
            CompiledInputSlotCardinality.OneOrMore => "one-or-more",
            _ => throw new InvalidOperationException($"Unpinned cardinality '{slot.Cardinality}'."),
        };
        string length = slot.LengthRequirement switch
        {
            CompiledExactBytesInputLengthRequirement exact => Line("exact-bytes", exact.Bytes),
            ResolvedMapCapacityInputLengthDefinition => "exact-resolved-map-capacity",
            CompiledBoundedInputLengthRequirement bounded => Line("bounded", bounded.MinimumBytes, bounded.MaximumBytes),
            SourceViewCoverageInputLengthDefinition view => Line("source-view-coverage",
                string.Join(',', view.ExpectedOuterLengths), view.UnexpectedOuterLengthIssueCode,
                view.RequiredEndExclusive, view.ShortInputIssueCode, view.MaximumBytes),
            _ => throw new InvalidOperationException($"Unpinned length requirement '{slot.LengthRequirement}'."),
        };
        string normalization = slot.Normalization switch
        {
            CompiledNoInputNormalization => "none",
            CompiledTruncateCtrlRamInputNormalization truncate => Line("truncate-ctrlram",
                truncate.WarningIssueCode, truncate.EvidenceRef),
            _ => throw new InvalidOperationException($"Unpinned normalization '{slot.Normalization}'."),
        };
        return Line(slot.SlotId, slot.Role, artifactClass, slot.Required, cardinality,
            string.Join(',', slot.AcceptedExtensions), length, normalization, slot.NotApplicableReason);
    }

    private static string Line(params object?[] fields)
    {
        return string.Join('|', fields.Select(static field => Convert.ToString(field ?? "-", CultureInfo.InvariantCulture)));
    }

    private static long Number(string hex)
    {
        return long.Parse(hex.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
    }
}
