// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.IcFiles;

internal sealed record IcVendorOptions(
    IReadOnlyList<VendorChoice> Vendors,
    IReadOnlyDictionary<string, IReadOnlyList<VendorCapability>> Capabilities);

// Projects admitted declarations only. The host binds these inputs to a run-local session later.
internal static class IcVendorOptionsReader
{
    internal static IcFileResult<IcVendorOptions> Read(IcRuleCatalog catalog, string routeId)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        if (!catalog.PublishedRoutes.Any(route => route.RouteId == routeId))
        {
            return new IcFileResult<IcVendorOptions>.Failure(
                new IcFileError(IcFileErrorCode.DanglingReference, new SourceMark(1, 1), routeId));
        }
        ImmutableArray<IcVendorCapability> declared = [.. catalog.VendorCapabilities.Where(capability => capability.RouteIds.Contains(routeId))];
        ImmutableArray<VendorChoice> vendors = [.. catalog.Vendors.Where(vendor => declared.Any(capability => capability.VendorId == vendor.Id))
            .Select(static vendor => new VendorChoice(vendor.Id, vendor.Kind switch
            {
                "panel-maker" => VendorKind.PanelMaker,
                "tier1" => VendorKind.Tier1,
                "oem" => VendorKind.Oem,
                _ => throw new InvalidOperationException("Vendor kinds must be admitted by the source schema."),
            }, vendor.DisplayName)).OrderBy(static vendor => vendor.Kind)];
        ImmutableDictionary<string, IReadOnlyList<VendorCapability>> capabilities = vendors.ToImmutableDictionary(
            static vendor => vendor.Id,
            vendor => (IReadOnlyList<VendorCapability>)[.. declared.Where(capability => capability.VendorId == vendor.Id)
                .Select(static capability => new VendorCapability(capability.Id, capability.Type, VendorFooterOptionIds.TitleKey, true, null,
                [
                    new VendorToggleSetting(VendorFooterOptionIds.Enabled, false, true, null),
                    new VendorChoiceSetting(VendorFooterOptionIds.Method, null,
                        [.. capability.Methods.Select(static method => new VendorOptionChoice(method.Algorithm, method.Algorithm, false))], true, null),
                ]))], StringComparer.Ordinal);
        return new IcFileResult<IcVendorOptions>.Success(new IcVendorOptions(vendors, capabilities));
    }
}
