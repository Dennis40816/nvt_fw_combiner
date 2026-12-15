// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Application.VendorOptions;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests;

public sealed partial class VendorFooterSharedHostTests
{
    /// <summary>Verification is declared per IC/flow/method; synthetic byte tests never promote another combination.</summary>
    [Fact]
    public void ProductionProjectionMarksOnlyDirectlyEvidencedCombinationVerified()
    {
        foreach (var route in Source.Catalog.Require().PublishedRoutes)
        {
            var axes = route.Publication.Axes;
            var declarations = Source.ReadVendorOptions(axes.IcId, axes.WorkflowId);
            Assert.Equal("inx", Assert.Single(declarations.Vendors).Id);
            VendorCapability capability = Assert.Single(declarations.Capabilities["inx"]);
            Assert.True(capability.IsAvailable);
            Assert.False(Assert.IsType<VendorToggleSetting>(capability.Settings[0]).Value);
            VendorChoiceSetting methods = Assert.IsType<VendorChoiceSetting>(capability.Settings[1]);
            Assert.Null(methods.Value);
            VendorOptionsSession session = new(axes.IcId, axes.WorkflowId, declarations.Vendors, declarations.Capabilities)
            { SelectedVendor = declarations.Vendors[0] };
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
