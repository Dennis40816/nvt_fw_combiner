using System.Text.Json.Serialization;
using NvtFwCombiner.Contracts.Firmware;
using NvtFwCombiner.Contracts.Profiles;

namespace NvtFwCombiner.Profiles.Composition;

/// <summary>Strict source-generated metadata for IC family and input-contract envelopes.</summary>
[JsonSourceGenerationOptions(
    AllowOutOfOrderMetadataProperties = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = false,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(FirmwareFamilyDocument))]
[JsonSerializable(typeof(CompositionProfileInputSlotDocument))]
internal sealed partial class ProfileBundleSemanticJsonContext : JsonSerializerContext
{
}
