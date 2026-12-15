// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    // Preparation entry point only. The production dialog/session lifetime is wired separately.
    internal (IReadOnlyList<VendorChoice> Vendors, IReadOnlyDictionary<string, IReadOnlyList<VendorCapability>> Capabilities)
        ReadVendorOptions(string icId, string workflowId)
    {
        IcRuleCatalog catalog = Catalog.Require();
        HashSet<string> routes = [.. catalog.PublishedRoutes.Where(route =>
            route.Publication.Axes.IcId == icId && route.Publication.Axes.WorkflowId == workflowId).Select(static route => route.RouteId)];
        IcVendorCapability[] declarations = [.. catalog.VendorCapabilities.Where(capability => capability.RouteIds.Any(routes.Contains))];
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
                        combination.IcId == icId && combination.WorkflowId == workflowId && combination.Methods.Contains(method.Algorithm))))];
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
