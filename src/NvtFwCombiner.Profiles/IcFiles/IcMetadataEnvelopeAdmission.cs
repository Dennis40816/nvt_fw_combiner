// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using NvtFwCombiner.Contracts.Firmware;
using NvtFwCombiner.Profiles.V2;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static class IcMetadataEnvelopeAdmission
{
    private static readonly JsonTypeInfo<FirmwareFamilyDocument> FamilyJson = CreateFamilyJson();

    private static JsonTypeInfo<FirmwareFamilyDocument> CreateFamilyJson()
    {
        JsonSerializerOptions options = new(ProfileBundleSemanticJsonContext.Default.Options)
        {
            RespectRequiredConstructorParameters = true,
            RespectNullableAnnotations = true,
            TypeInfoResolver = ProfileBundleSemanticJsonContext.Default.WithAddedModifier(AdmitDefinitionReference),
        };
        return (JsonTypeInfo<FirmwareFamilyDocument>)options.GetTypeInfo(typeof(FirmwareFamilyDocument));
    }

    // A structure that refers to a canonical definition omits the members of that
    // definition. RejectIncompleteStructures keeps them required everywhere else.
    private static void AdmitDefinitionReference(JsonTypeInfo type)
    {
        if (type.Type != typeof(FirmwareMetadataStructureDocument))
        {
            return;
        }
        foreach (JsonPropertyInfo property in type.Properties.Where(static property =>
            property.Name is "length" or "fields" or "assertions"))
        {
            property.IsRequired = false;
        }
    }

    private static void RejectIncompleteStructures(FirmwareFamilyDocument family, YamlNode node)
    {
        if (family.MetadataSets.SelectMany(static set => set.Structures).Any(static structure =>
            structure.DefinitionReference is null && (structure.Length.ValueKind == JsonValueKind.Undefined ||
            structure.Fields is null || structure.Assertions is null)))
        {
            throw Error(node, IcFileErrorCode.MissingField, "metadata-families.structure-definition");
        }
    }

    internal static ImmutableArray<IcMetadataFamilyEnvelope> Read(YamlNode document)
    {
        return [.. Items(document, "metadata-families").Select(ReadMetadataEnvelope)];
    }

    private static IcMetadataFamilyEnvelope ReadMetadataEnvelope(YamlNode node)
    {
        string sourceHash = Text(node, "source-content-hash");
        if (sourceHash.Length != 64 || sourceHash.Any(static character =>
            character is not (>= '0' and <= '9') and not (>= 'a' and <= 'f')))
        {
            throw Error(node, IcFileErrorCode.InvalidField, "metadata-families.source-content-hash");
        }
        string text = Text(node, "document-json");
        _ = ReadFamily(text, node.Mark);
        return new IcMetadataFamilyEnvelope(text, sourceHash,
            Boolean(Required(node, "metadata-provider")), Boolean(Required(node, "disclosure-provider")),
            Boolean(Required(node, "configuration-provider")), node.Mark);
    }

    // DTO collections belong only to one private normalization session. The
    // published source snapshot retains the admitted immutable serialization.
    internal static FirmwareFamilyDocument ReadFamily(string text, SourceMark mark)
    {
        ArgumentNullException.ThrowIfNull(text);
        YamlScalar node = new(YamlScalarKind.String, text, mark);
        try
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            if (bytes.Length > 1024 * 1024)
            {
                throw Error(node, IcFileErrorCode.InvalidDocument, "metadata-families.document-size");
            }
            using JsonDocument json = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 128 });
            RejectDuplicateEnvelopeKeys(json.RootElement, node);
            FirmwareFamilyDocument family = json.RootElement.Deserialize(FamilyJson)
                ?? throw Error(node, IcFileErrorCode.MissingField, "metadata-families.document-json");
            RejectIncompleteStructures(family, node);
            return family.SchemaVersion is "1.0" or "1.1" or "1.2" or "1.3"
                ? family : throw Error(node, IcFileErrorCode.InvalidField, "metadata-families.schema-version");
        }
        catch (JsonException)
        {
            throw Error(node, IcFileErrorCode.InvalidDocument, "metadata-families.document-json");
        }
    }

    private static void RejectDuplicateEnvelopeKeys(JsonElement element, YamlNode node)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            HashSet<string> keys = new(StringComparer.Ordinal);
            foreach (JsonProperty property in element.EnumerateObject())
            {
                if (!keys.Add(property.Name))
                {
                    throw Error(node, IcFileErrorCode.DuplicateKey, property.Name);
                }
                RejectDuplicateEnvelopeKeys(property.Value, node);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in element.EnumerateArray())
            {
                RejectDuplicateEnvelopeKeys(item, node);
            }
        }
    }
}
