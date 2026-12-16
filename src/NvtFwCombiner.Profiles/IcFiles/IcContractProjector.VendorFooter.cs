// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcContractProjector
{
    internal static (VendorFooterDefinition? Footer, CompositionIssue? Issue) ResolveVendorFooter(
        IcRuleCatalog catalog, string routeId, VendorFooterIntent intent)
    {
        IcVendorCapability? capability = catalog.VendorCapabilities.FirstOrDefault(capability =>
            capability.Id == intent.CapabilityId && capability.VendorId == intent.VendorId && capability.RouteIds.Contains(routeId));
        if (capability is null)
        {
            return (null, new CompositionIssue("profile.ic.vendor-footer.route-not-declared", "The route does not declare a vendor footer."));
        }
        IcFooterMethod? method = capability.Methods.FirstOrDefault(method => method.Algorithm == intent.Algorithm);
        IcPublishedRoute route = catalog.PublishedRoutes.Single(route => route.RouteId == routeId);
        string mark = catalog.Ics.Values.First(ic => ic.IcIds.Contains(route.Publication.Axes.IcId))
            .FeaturesByIc[route.Publication.Axes.IcId].Single(feature => feature.Id == "NfcInxFooter").Footer!.FilenameMark;
        return method is null
            ? (null, new CompositionIssue("profile.ic.vendor-footer.method-not-declared", "The footer method is not declared."))
            : (new VendorFooterDefinition(checked((byte)IcDocument.Value(HexRangeParser.ParseUnsigned(method.Code, new SourceMark(1, 1)))),
                method.Algorithm, mark), null);
    }
}
