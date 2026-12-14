// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwarePublication
{
    /// <summary>Reads only the exact families declared by the current member's Standard publications.</summary>
    internal BuiltInFirmwareSourceResult<IReadOnlyList<FirmwareFamilyResolutionDefinition>> ReadStandardDisclosureFamilies(
        string icId, IEnumerable<CapabilityRouteIdentity> identities)
    {
        List<FirmwareFamilyResolutionDefinition> families = [];
        foreach (CapabilityRouteIdentity identity in identities.Where(identity =>
            identity.IcId == icId && identity.WorkflowId == ExperienceIds.StandardMerge).Distinct())
        {
            IcPublishedRoute? row = FindDynamicPublication(identity)?.Route;
            if (row is null)
            {
                return Missing<IReadOnlyList<FirmwareFamilyResolutionDefinition>>("Disclosure.StandardRouteDeclaration");
            }
            BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition> family = ReadMapBoundFamily(row);
            if (family is BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition>.Refused refused)
            {
                return new BuiltInFirmwareSourceResult<IReadOnlyList<FirmwareFamilyResolutionDefinition>>.Refused(refused.Refusal);
            }
            families.Add(family.Require());
        }
        return new BuiltInFirmwareSourceResult<IReadOnlyList<FirmwareFamilyResolutionDefinition>>.Available(families.AsReadOnly());
    }
}
