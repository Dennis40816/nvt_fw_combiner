// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    internal (IReadOnlyList<VendorChoice> Vendors, IReadOnlyDictionary<string, IReadOnlyList<VendorCapability>> Capabilities)
        ReadVendorOptions(string routeId)
    {
        IcRuleCatalog catalog = Catalog.Require();
        // A route without a declared footer, such as a TP-only work output, offers nothing.
        IcCatalogRouteAxes? axes = catalog.PublishedRoutes.FirstOrDefault(route => route.RouteId == routeId)?.Publication.Axes;
        bool enabled = axes is not null && Publication.Features.For(axes.IcId, FeatureScope.FlashOutput)
            .Any(static state => state.Definition.Id == "NfcInxFooter" && state.Enabled);
        IcVendorCapability[] declarations = enabled
            ? [.. catalog.VendorCapabilities.Where(capability => capability.RouteIds.Contains(routeId))]
            : [];
        VendorChoice[] vendors = [.. declarations.DistinctBy(static capability => capability.VendorId).Select(static capability =>
            new VendorChoice(capability.VendorId, capability.VendorKind switch
            {
                "panel-maker" => VendorKind.PanelMaker,
                "tier1" => VendorKind.Tier1,
                "oem" => VendorKind.Oem,
                _ => throw new InvalidOperationException("Unknown declared vendor kind."),
            }, capability.VendorDisplayName))];
        Dictionary<string, IReadOnlyList<VendorCapability>> capabilities = new(StringComparer.Ordinal);
        foreach (VendorChoice vendor in vendors)
        {
            List<VendorCapability> declared = [];
            foreach (IcVendorCapability capability in declarations.Where(capability => capability.VendorId == vendor.Id))
            {
                VendorOptionChoice[] choices = [.. capability.Methods.Select(method => new VendorOptionChoice(
                    method.Algorithm, method.Algorithm, capability.VerifiedCombinations.Any(combination =>
                        combination.IcId == axes?.IcId && combination.WorkflowId == axes.WorkflowId &&
                        combination.Methods.Contains(method.Algorithm))))];
                declared.Add(new VendorCapability(capability.Id, VendorFooterOptionIds.TypeId, VendorFooterOptionIds.TitleKey, true, null,
                    Array.AsReadOnly<VendorSetting>([
                        new VendorToggleSetting(VendorFooterOptionIds.Enabled, false, true, null),
                        new VendorChoiceSetting(VendorFooterOptionIds.Method, null, Array.AsReadOnly(choices), true, null),
                    ])));
            }
            capabilities.Add(vendor.Id, declared.AsReadOnly());
        }
        return (Array.AsReadOnly(vendors), new System.Collections.ObjectModel.ReadOnlyDictionary<string, IReadOnlyList<VendorCapability>>(capabilities));
    }
}
