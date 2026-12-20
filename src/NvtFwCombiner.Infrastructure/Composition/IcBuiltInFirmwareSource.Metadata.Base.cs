// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    public BuiltInFirmwareSourceResult<FirmwareNvtEndFlagResolution> ReadCtrlRamBaseNvtEndFlag(string icId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(icId);
        if (_catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<FirmwareNvtEndFlagResolution>.Refused(refused.Refusal);
        }
        string ic = IcIdentifier.Normalize(icId);
        Dictionary<string, BuiltInFirmwareSourceResult<FirmwareNvtEndFlagResolution>> index = Publication.CtrlRamBaseNvtEndFlags;
        lock (index)
        {
            if (!index.TryGetValue(ic, out BuiltInFirmwareSourceResult<FirmwareNvtEndFlagResolution>? result))
            {
                result = ComputeCtrlRamBaseNvtEndFlag(ic);
                index.Add(ic, result);
            }
            return result;
        }
    }

    private BuiltInFirmwareSourceResult<FirmwareNvtEndFlagResolution> ComputeCtrlRamBaseNvtEndFlag(string ic)
    {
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
                resolutions.Add(physical.Require().NvtEndFlagResolution);
            }
        }
        return new BuiltInFirmwareSourceResult<FirmwareNvtEndFlagResolution>.Available(
            FirmwareNvtEndFlagResolution.Common(resolutions));
    }
}
