// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

// Rehydrate the existing request types. This reader makes no route, mapping,
// processor or integrity decision; omitted facts fail during normal admission.
internal static class IcFrozenV2RequestReader
{
    internal static ImmutableDictionary<string, IcFactValue> Facts(JsonElement value)
    {
        return value.EnumerateObject().Where(static property => property.Name != "$type").ToImmutableDictionary(
            static property => property.Name, static property => new IcFactValue(
                EnumValue<YamlScalarKind>(property.Value, "Kind"), Text(property.Value, "Text")), StringComparer.Ordinal);
    }

    internal static IcRuleCompileRequest Request(JsonElement value)
    {
        return new IcRuleCompileRequest([.. value.GetProperty("Inputs").EnumerateArray().Select(Input)],
            [.. value.GetProperty("Mappings").EnumerateArray().Select(Mapping)],
            value.GetProperty("Processors").EnumerateObject().Where(static property => property.Name != "$type")
                .ToImmutableDictionary(static property => property.Name, static property => Processor(property.Value), StringComparer.Ordinal));
    }

    internal static IcBankReplaceCompileRequest BankRequest(JsonElement value, byte[]? referenceBytes = null)
    {
        IcResolvedInput reference = Input(value.GetProperty("ReferenceBinding"));
        byte[] bytes = referenceBytes ?? SyntheticReference(value.GetProperty("Reference"));
        Assert.Equal(reference.Length, bytes.LongLength);
        if (value.TryGetProperty("ReferenceSha256", out JsonElement hash))
        {
            Assert.Equal(hash.GetString(), IcFrozenV2Oracle.HashBytes(bytes));
        }
        return new IcBankReplaceCompileRequest(Request(value.GetProperty("BaseRequest")),
            new FirmwareArtifactPayload(reference.BindingId, bytes), reference, Topology(value.GetProperty("Topology")),
            [.. value.GetProperty("Banks").EnumerateArray().Select(static bank => new IcBankReplaceRequest(
                Text(bank, "BankInstanceId"), [.. bank.GetProperty("Mappings").EnumerateArray().Select(Mapping)],
                [.. bank.GetProperty("TpSources").EnumerateArray().Select(Input)], Processor(bank.GetProperty("Processor"))))]);
    }

    internal static IcFileResult<IcCompiledRulePlan> Compile(IcRuleCatalog catalog, IcRuleSelection rule,
        JsonElement request, byte[]? referenceBytes = null)
    {
        return request.TryGetProperty("BaseRequest", out _)
            ? IcRuleCompiler.Compile(catalog, rule, BankRequest(request, referenceBytes))
            : IcRuleCompiler.Compile(catalog, rule, Request(request));
    }

    internal static TopologySelection Topology(JsonElement value)
    {
        return new TopologySelection(value.GetProperty("ChipCount").GetInt32(), Text(value, "Label"),
            EnumValue<TopologySelectionSource>(value, "Source"), Text(value, "SourceId"));
    }

    private static byte[] SyntheticReference(JsonElement value)
    {
        Assert.True(value.GetProperty("Synthetic").GetBoolean());
        byte[] bytes = new byte[value.GetProperty("Length").GetInt32()];
        foreach (JsonElement entry in value.GetProperty("NonzeroBytes").EnumerateArray())
        {
            bytes[entry.GetProperty("Offset").GetInt32()] = entry.GetProperty("Value").GetByte();
        }
        return bytes;
    }

    private static IcResolvedInput Input(JsonElement value)
    {
        return new IcResolvedInput(Text(value, "BindingId"), Text(value, "SlotId"), value.GetProperty("Length").GetInt64());
    }

    private static ExplicitMapping Mapping(JsonElement value)
    {
        JsonElement provenance = value.GetProperty("Provenance");
        OperationProvenance origin = Text(provenance, "Kind") switch
        {
            "built-in-profile" => OperationProvenance.BuiltInProfile,
            "runtime-general-mapping" => OperationProvenance.RuntimeGeneralMapping(Text(provenance, "SourceId")),
            "saved-rule" => OperationProvenance.SavedRule(Text(provenance, "SourceId"), Text(provenance, "SourceVersion")),
            _ => throw new InvalidDataException("Unknown frozen mapping provenance."),
        };
        return new ExplicitMapping(Text(value, "MappingId"), value.GetProperty("Sequence").GetInt32(),
            EnumValue<ExplicitMappingOperationKind>(value, "OperationKind"), Text(value, "SourceBindingId"),
            Range(value.GetProperty("SourceRange")), Text(value, "TargetSpaceId"), Range(value.GetProperty("TargetRange")),
            EnumValue<OverlapPolicy>(value, "OverlapPolicy"), value.GetProperty("Alignment").GetInt32(),
            Text(value, "Reason"), NullableText(value, "TargetRegionId"), origin);
    }

    private static IcResolvedProcessor Processor(JsonElement value)
    {
        JsonElement protocol = value.GetProperty("Protocol");
        JsonElement placement = value.GetProperty("Placement");
        IcResolvedProcessor processor = new(Text(value, "ProcessorId"), Text(value, "ToolBindingId"),
            protocol.ValueKind == JsonValueKind.Null ? null : Protocol(protocol),
            EnumValue<OverlapPolicy>(value, "OverlapPolicy"),
            placement.ValueKind == JsonValueKind.Null ? null : Placement(placement))
        {
            WriteSections = [.. value.GetProperty("WriteSections").EnumerateArray().Select(static section =>
                new ExternalProcessorWriteRangeSection(Text(section, "SectionId"), Range(section.GetProperty("Range")),
                    NullableRange(section.GetProperty("SourceRange"))))],
            Assertions = [.. value.GetProperty("Assertions").EnumerateArray().Select(static assertion =>
                new ExternalProcessorOutputAssertion(Range(assertion.GetProperty("Range")),
                    Convert.FromHexString(Text(assertion, "ExpectedBytes"))))],
        };
        JsonElement manifest = value.GetProperty("ManifestInvocation");
        return manifest.ValueKind == JsonValueKind.Null ? processor : processor with
        {
            ManifestInvocation = new IcResolvedManifestInvocation(Text(manifest, "ProcessorId"), Text(manifest, "ToolBindingId"),
                Text(manifest, "ToolId"), new IcToolMetadata(NullableText(manifest.GetProperty("Tool"), "Version"),
                    NullableText(manifest.GetProperty("Tool"), "Architecture"), NullableText(manifest.GetProperty("Tool"), "Platform")),
                Text(manifest, "InputMode"), [.. manifest.GetProperty("Arguments").EnumerateArray().Select(static item => item.GetString() ??
                    throw new InvalidDataException("Null frozen argument."))]),
        };
    }

    private static ExternalProcessorProtocolPlan Protocol(JsonElement value)
    {
        return new ExternalProcessorProtocolPlan(Text(value, "ProtocolId"), Text(value, "TargetFileName"),
            value.GetProperty("Commands").EnumerateArray().Select(static command => new ExternalProcessorProtocolCommand(
                Text(command, "CommandId"), command.GetProperty("Arguments").EnumerateArray().Select(static argument => argument.GetString() ??
                    throw new InvalidDataException("Null frozen argument.")),
                command.GetProperty("Blocks").EnumerateArray().Select(static block => new ExternalProcessorProtocolBlock(
                    Text(block, "BlockId"), EnumValue<ExternalProcessorProtocolBlockSourceKind>(block, "SourceKind"),
                    Text(block, "SourceFileName"), block.GetProperty("SourceOffset").GetInt64(), Range(block.GetProperty("FirmwareRange")),
                    NullableText(block, "StagedArtifactId"))), command.GetProperty("RetainShortOutputTail").GetBoolean())));
    }

    private static V2RuntimeReferenceReplacePostbuildPolicy Placement(JsonElement value)
    {
        string? source = NullableText(value, "SourceAddressSpaceId");
        return new V2RuntimeReferenceReplacePostbuildPolicy(Text(value, "PolicyId"), source,
            source is null ? null : value.GetProperty("RequiredNonuniformSourceRanges").EnumerateArray().Select(Range),
            NullableText(value, "UniformSourceIssueCode"), Range(value.GetProperty("DeclaredProcessorAuthority")),
            Range(value.GetProperty("ResolvedProcessorAuthority")), value.GetProperty("ExpectedFirmwareConfigBackupStart").GetInt64(),
            value.GetProperty("FirmwareConfigBackupLength").GetInt64(), Text(value, "InvalidPlacementIssueCode"),
            Text(value, "InactiveMutationIssueCode"), Text(value, "UnexpectedPlacementIssueCode"));
    }

    private static ByteRange Range(JsonElement value)
    {
        ByteRange range = ByteRange.FromStartEndExclusive(value.GetProperty("Start").GetInt64(), value.GetProperty("EndExclusive").GetInt64());
        Assert.Equal(value.GetProperty("Length").GetInt64(), range.Length);
        return range;
    }

    private static ByteRange? NullableRange(JsonElement value)
    {
        return value.ValueKind == JsonValueKind.Null ? null : Range(value);
    }

    private static T EnumValue<T>(JsonElement value, string property) where T : struct, Enum
    {
        T result = Enum.Parse<T>(Text(value, property), ignoreCase: false);
        return Enum.IsDefined(result) ? result : throw new InvalidDataException("Unknown frozen enum: " + property);
    }

    private static string Text(JsonElement value, string property)
    {
        return value.GetProperty(property).GetString() ?? throw new InvalidDataException("Missing frozen text: " + property);
    }

    private static string? NullableText(JsonElement value, string property)
    {
        return value.GetProperty(property).GetString();
    }
}
