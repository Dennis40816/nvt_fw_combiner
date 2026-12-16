// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Application.VendorOptions;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class VendorFooterSharedHostTests
{
    /// <summary>Verification is declared per IC/flow/method; synthetic byte tests never promote another combination.</summary>
    [Fact]
    public void ProductionProjectionMarksOnlyDirectlyEvidencedCombinationVerified()
    {
        foreach (IcPublishedRoute route in Source.Catalog.Require().PublishedRoutes)
        {
            IcCatalogRouteAxes axes = route.Publication.Axes;
            (IReadOnlyList<VendorChoice> vendors, IReadOnlyDictionary<string, IReadOnlyList<VendorCapability>> capabilities) =
                Source.ReadVendorOptions(route.RouteId);
            if (route.RouteId.Contains("-tp-work", StringComparison.Ordinal))
            {
                Assert.Empty(vendors);
                continue;
            }
            Assert.Equal("inx", Assert.Single(vendors).Id);
            VendorCapability capability = Assert.Single(capabilities["inx"]);
            Assert.True(capability.IsAvailable);
            Assert.False(Assert.IsType<VendorToggleSetting>(capability.Settings[0]).Value);
            VendorChoiceSetting methods = Assert.IsType<VendorChoiceSetting>(capability.Settings[1]);
            Assert.Null(methods.Value);
            VendorOptionsSession session = new(axes.IcId, axes.WorkflowId, vendors, capabilities)
            { SelectedVendor = vendors[0] };
            Assert.Equal("checksum32", Assert.IsType<VendorChoiceSetting>(session.Capabilities[0].Settings[1]).Value);
            Assert.Equal(5, methods.Choices.Count);
            foreach (VendorOptionChoice method in methods.Choices)
            {
                Assert.Equal(axes.IcId == "NT51929" && axes.WorkflowId == ExperienceIds.StandardMerge && method.Value == "checksum32",
                    method.IsVerified);
            }
        }
    }
}
