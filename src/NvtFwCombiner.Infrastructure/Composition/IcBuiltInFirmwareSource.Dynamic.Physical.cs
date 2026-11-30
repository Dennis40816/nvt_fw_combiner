// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    private BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap> ReadDynamicPhysicalFacts(
        CapabilityRouteIdentity identity, IcRuleSelection selection, IReadOnlyList<FirmwareArtifactPayload> artifacts,
        TopologySelection? topology)
    {
        BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>> projected = ReadMetadataFamilies();
        if (projected is BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>.Refused(refused.Refusal);
        }
        FirmwareFamilyResolutionDefinition[] owners = [.. projected.Require().Select(static item => item.Family)
            .Where(family => family.ImageMaps.Any(map => map.MapId == identity.MapVariant))
            .DistinctBy(static family => (family.FamilyId, family.FamilyVersion, family.FamilyContentHash))];
        if (owners is not [FirmwareFamilyResolutionDefinition owner] || selection.Layout.Size.Length is not { } capacity || artifacts.Count == 0)
        {
            return Missing<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>("Dynamic.Physical.DeclaredMapOwnerAndCapture");
        }
        FirmwareImageMap map = owner.ImageMaps.First(map => map.MapId == identity.MapVariant);
        HashSet<string> required = map.MetadataSetBindings.SelectMany(static binding => binding.Value.Structures)
            .Select(static structure => structure.StructureId).ToHashSet(StringComparer.Ordinal);
        ImmutableHashSet<string> candidates = ImmutableHashSet.Create(StringComparer.Ordinal, identity.MapVariant);
        FirmwareMapResolutionInputs inputs = new(identity.IcId, identity.WorkflowId, capacity, topology, artifacts);
        FirmwareMapResolutionResult result = selection.Layout.SourceEnvelope is { Reference: true } && artifacts[0].LengthBytes > capacity
            ? owner.ResolveLayoutTemplateWithinForProfile(inputs, identity.MapVariant, candidates, required)
            : owner.ResolveMapWithinForProfile(inputs, candidates, required);
        return result.ResolvedMap is { } facts
            ? new BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>.Available(facts)
            : Missing<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>(
                "Dynamic.Physical.CapturedMetadata." + result.Status + "." + result.RejectionKind);
    }
}
