// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcContractProjector
{
    internal static (VendorFooterReadResult Payload, VendorFooterIntent? Intent) ReadCtrlRamBaseFooter(
        IcRuleCatalog catalog, string icId, ReadOnlySpan<byte> bytes)
    {
        int payloadLength = bytes.Length - VendorFooterBuilder.Length;
        foreach (IcVendorCapability capability in catalog.VendorCapabilities)
        {
            IcCatalogSelectedFacts[] selections = [.. catalog.PublishedRoutes
                .Where(route => route.Publication.Axes.IcId == icId &&
                    route.Publication.Axes.WorkflowId == ExperienceIds.CtrlRamReplace && capability.RouteIds.Contains(route.RouteId))
                .SelectMany(route => catalog.FindPublishedRoute(route.RouteId)!.Value.Facts.Selections)];
            long[] lengths = [.. selections
                .SelectMany(static selection => selection.Layout.SourceEnvelope is { } envelope
                    ? envelope.Binding.ExpectedOuterLengths
                    : selection.Layout.Size.Length is { } length ? [length] : [])];
            Dictionary<byte, string> methods = capability.Methods.ToDictionary(
                static method => checked((byte)IcDocument.Value(HexRangeParser.ParseUnsigned(method.Code, new SourceMark(1, 1)))),
                static method => method.Algorithm);
            VendorFooterReadResult payload = VendorFooterReader.Read(bytes,
                selections.Any(selection => selection.Layout.SourceEnvelope is { Reference: true } &&
                    payloadLength >= selection.Layout.Size.Length)
                    ? [.. lengths, payloadLength] : lengths, methods);
            if (payload.Succeeded && payload.Method is null && lengths.Contains(payloadLength))
            {
                return (new VendorFooterReadResult(null, null, new CompositionIssue("input.vendor-footer.unrecognized",
                    "The declared FlashCode extent has an invalid or undeclared footer.")), null);
            }
            if (payload.Issue is not null || payload.Method is not null)
            {
                return (payload, payload.Method is { } method
                    ? new VendorFooterIntent(capability.VendorId, capability.Id, method.Algorithm) : null);
            }
        }
        return (VendorFooterReader.Read(bytes, [], new Dictionary<byte, string>()), null);
    }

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
