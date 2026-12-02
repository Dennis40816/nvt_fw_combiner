// Copyright (c) 2026. All rights reserved.

using System.Text.Json.Nodes;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Composition;

namespace NvtFwCombiner.CatalogProbe;

internal static class IcSourceInspectionEvidence
{
    internal static JsonObject Capture()
    {
        bool v2Refused = false;
        try
        {
            _ = BuiltInV2BundleRegistry.All;
        }
        catch (TypeInitializationException)
        {
            v2Refused = true;
        }
        IBuiltInFirmwareSource source = CompositionHostServices.CreateBuiltInFirmwareSource();
        JsonObject resolutions = new();
        string[] members =
        [
            "NT51917", "NT51919", "NT51923", "NT51925", "NT51926", "NT51927",
            "NT51928", "NT51929", "NT51932", "NT51950", "NT51951", "NT00000",
        ];
        foreach (string ic in members)
        {
            FirmwareNvtEndFlagResolution resolution = BuiltInFirmwareInspection.ResolveCtrlRamBaseNvtEndFlag(source, ic);
            resolutions[ic] = new JsonObject
            {
                ["succeeded"] = resolution.Succeeded,
                ["legacy"] = resolution.UsesLegacyCompatibilityRead,
                ["space"] = resolution.EndFlag?.Position.AddressSpaceId,
                ["start"] = resolution.EndFlag?.Position.Range.Start,
                ["length"] = resolution.EndFlag?.Position.Range.Length,
            };
        }
        return new JsonObject { ["v2Refused"] = v2Refused, ["resolutions"] = resolutions };
    }
}
