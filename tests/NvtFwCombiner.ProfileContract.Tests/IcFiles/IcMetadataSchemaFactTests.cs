// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Globalization;
using System.Text.Json;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests.IcFiles;

/// <summary>Exercises every new metadata key at the actual strict schema boundary.</summary>
public sealed class IcMetadataSchemaFactTests
{
    /// <summary>Valid owner declarations admit; a wrong type at each new fact is rejected.</summary>
    [Theory]
    [InlineData("definitions/firmware-config-general-parameters.yaml", "fields/0/source-name")]
    [InlineData("parts/nt51923.facts.yaml", "fact-sets/0/fields/0/definition-id")]
    [InlineData("parts/nt51929.facts.yaml", "fact-sets/1/fields/1/at/within")]
    [InlineData("definitions/nt51927-type927-tp-fw-header.yaml", "semantics/23/logical-index")]
    [InlineData("definitions/field-common-fw-version-from-nt51923-fwconfig-backup-envelope.yaml", "target")]
    [InlineData("definitions/field-nt51950-partial-family-ab-event-buffer.yaml", "format-policy/0/variants")]
    [InlineData("definitions/field-nt51950-partial-family-ab-event-buffer.yaml", "format-policy/0/variants/0/member")]
    [InlineData("definitions/field-nt51950-partial-family-ab-event-buffer.yaml", "format-policy/0/variants/0/format")]
    [InlineData("definitions/field-nt51950-partial-family-ab-event-buffer.yaml", "format-policy/0/variants/0/map")]
    [InlineData("ic/nt51926.yaml", "layouts/0/metadata-membership")]
    [InlineData("ic/nt51917.yaml", "read-views")]
    [InlineData("ic/nt51917.yaml", "read-views/0/id")]
    [InlineData("ic/nt51917.yaml", "read-views/0/source")]
    [InlineData("ic/nt51917.yaml", "read-views/0/source/family")]
    [InlineData("ic/nt51917.yaml", "read-views/0/source/version")]
    [InlineData("ic/nt51917.yaml", "read-views/0/source/content-hash")]
    [InlineData("ic/nt51917.yaml", "read-views/0/map")]
    [InlineData("ic/nt51917.yaml", "read-views/0/members")]
    [InlineData("ic/nt51917.yaml", "read-views/0/capacity")]
    [InlineData("ic/nt51917.yaml", "read-views/0/metadata")]
    [InlineData("ic/nt51917.yaml", "read-views/0/metadata/0/binding-id")]
    [InlineData("ic/nt51917.yaml", "read-views/0/metadata/0/structure-id")]
    [InlineData("ic/nt51917.yaml", "read-views/0/metadata/0/target-references")]
    [InlineData("ic/nt51917.yaml", "read-views/0/metadata/0/evidence-refs")]
    [InlineData("ic/nt51917.yaml", "read-views/0/evidence-refs")]
    public void EveryNewFactRejectsWrongTypes(string path, string location)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(location);
        IcFileSource[] sources = IcFileTreeLoaderTests.Snapshot();
        IcFileSource source = Assert.Single(sources, source => source.Path == path);
        string schemaName = path.Split('/')[0] switch
        {
            "definitions" => "definition",
            "parts" => "part",
            "ic" => "ic",
            _ => throw new InvalidOperationException("Unexpected test source kind."),
        };
        IcFileSource schemaSource = Assert.Single(sources, source => source.Path == $"schema/{schemaName}.schema.json");
        using JsonDocument schema = IcFileTreeLoader.ReadSourceSchema(schemaSource.Text,
            sources.ToDictionary(static source => source.Path, static source => source.Text, StringComparer.Ordinal));
        YamlNode original = IcFileAssertions.Success(RestrictedYamlReader.Read(source.Text));
        IcSchemaValidator.Validate(original, schema.RootElement);
        YamlNode invalid = ReplaceAt(original, location.Split('/'), new YamlScalar(YamlScalarKind.Boolean, "false", original.Mark));

        IcBindingException failure = Assert.Throws<IcBindingException>(() => IcSchemaValidator.Validate(invalid, schema.RootElement));

        Assert.Equal(IcFileErrorCode.InvalidField, failure.Error.Code);
    }

    private static YamlNode ReplaceAt(YamlNode node, string[] path, YamlNode value)
    {
        if (path.Length == 0)
        {
            return value;
        }

        if (node is YamlSequence sequence)
        {
            int index = int.Parse(path[0], CultureInfo.InvariantCulture);
            Assert.InRange(index, 0, sequence.Items.Length - 1);
            return sequence with
            {
                Items = [.. sequence.Items.Select((item, position) => position == index ? ReplaceAt(item, path[1..], value) : item)],
            };
        }

        YamlMapping mapping = Assert.IsType<YamlMapping>(node);
        _ = IcDocument.Required(mapping, path[0]);
        return mapping with
        {
            Entries = [.. mapping.Entries.Select(entry => entry.Key.Text == path[0]
                ? entry with { Value = ReplaceAt(entry.Value, path[1..], value) } : entry)],
        };
    }
}
