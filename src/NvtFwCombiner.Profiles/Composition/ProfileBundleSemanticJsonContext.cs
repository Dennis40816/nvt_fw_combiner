using System.Text.Json.Serialization;
using NvtFwCombiner.Contracts.Firmware;

namespace NvtFwCombiner.Profiles.Composition;

/// <summary>Strict source-generated metadata for IC family envelopes.</summary>
[JsonSourceGenerationOptions(
    AllowOutOfOrderMetadataProperties = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = false,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(FirmwareFamilyDocument))]
internal sealed partial class ProfileBundleSemanticJsonContext : JsonSerializerContext
{
}
