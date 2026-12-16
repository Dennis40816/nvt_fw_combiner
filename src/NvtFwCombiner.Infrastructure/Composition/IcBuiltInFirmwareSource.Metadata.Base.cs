// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    public BuiltInFirmwareSourceResult<FirmwareNvtEndFlagResolution> ReadCtrlRamBaseNvtEndFlag(string icId, ReadOnlySpan<byte> baseBytes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(icId);
        if (_catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<FirmwareNvtEndFlagResolution>.Refused(refused.Refusal);
        }
        string ic = IcIdentifier.Normalize(icId);
        List<FirmwareNvtEndFlagResolution> resolutions = [];
        foreach (IcPublishedRoute row in _catalog.Value.Require().PublishedRoutes.Where(route =>
            route.Publication.Axes.IcId == ic && route.Publication.Axes.WorkflowId == ExperienceIds.CtrlRamReplace &&
            route.DynamicPublication?.CompositeProfileId is null))
        {
            foreach (IcCatalogSelectionDeclaration declaration in row.Publication.Selections)
            {
                CapabilityRouteIdentity identity = new(ic, ExperienceIds.CtrlRamReplace,
                    row.Publication.Axes.IcCountVariant, row.Publication.Axes.MapVariant);
                BuiltInFirmwareSourceResult<IcRuleSelection> selection = Compilation.SelectDynamicDeclaration(
                    identity, declaration, declaration.Facts, out _);
                if (selection is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused selectionRefused)
                {
                    return new BuiltInFirmwareSourceResult<FirmwareNvtEndFlagResolution>.Refused(selectionRefused.Refusal);
                }
                BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap> physical =
                    Compilation.ReadDynamicPhysicalFacts(identity, selection.Require(), [], null, declarationOnly: true);
                if (physical is BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>.Refused physicalRefused)
                {
                    return new BuiltInFirmwareSourceResult<FirmwareNvtEndFlagResolution>.Refused(physicalRefused.Refusal);
                }
                FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap facts = physical.Require();
                FirmwareNvtEndFlagResolution resolution = facts.NvtEndFlagResolution;
                if (facts.ImageMap.NvtEndFlagRule is { } rule && !baseBytes.IsEmpty)
                {
                    FirmwareFamilyResolutionDefinition family = ReadMetadataFamilies().Require().First(item =>
                        item.Family.FamilyId == facts.FamilyId && item.Family.FamilyVersion == facts.FamilyVersion &&
                        item.Family.FamilyContentHash == facts.FamilyContentHash).Family;
                    FirmwareMetadataStructure header = family.GetStructuresForMap(facts.ImageMap.MapId)
                        .First(structure => structure.StructureId == rule.HeaderStructureId);
                    FirmwareArtifactPayload artifact = new(header.ArtifactBindingId, baseBytes);
                    FirmwareMapResolutionInputs inputs = new(ic, ExperienceIds.CtrlRamReplace,
                        facts.CapacityBytes, facts.TopologySelection, [artifact]);
                    resolution = FirmwareNvtEndFlag.FromRule(facts.ImageMap, artifact,
                        structure => family.ResolveMetadataStructure(facts.ImageMap.MapId, structure.StructureId, inputs));
                }
                resolutions.Add(resolution);
            }
        }
        return new BuiltInFirmwareSourceResult<FirmwareNvtEndFlagResolution>.Available(
            FirmwareNvtEndFlagResolution.Common(resolutions));
    }
}
