// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Application.VendorOptions;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.UiPorts;

/// <summary>Exercises declared vendor projections with the production run-local session.</summary>
public sealed class IcVendorOptionsReaderTests
{
    /// <summary>Every route consumes only its declared offers and starts at None with its footer off.</summary>
    [Fact]
    public void EveryRouteStartsWithOnlyItsDeclaredOptionsDisabled()
    {
        IcRuleCatalog catalog = Load();

        Assert.All(catalog.PublishedRoutes, route =>
        {
            IcVendorOptions options = Read(catalog, route.RouteId);
            VendorOptionsSession session = new(route.Publication.Axes.IcId, route.Publication.Axes.WorkflowId,
                options.Vendors, options.Capabilities);
            Assert.Null(session.SelectedVendor);
            Assert.Empty(session.Capabilities);
            Assert.Null(session.OutputLength);
            Assert.Equal(route.Publication.Axes.WorkflowId == "standard-merge" ? 1 : 0, session.Vendors.Count);
            Assert.All(session.Vendors, vendor =>
            {
                session.SelectedVendor = vendor;
                VendorCapability footer = Assert.Single(session.Capabilities);
                Assert.True(footer.IsAvailable);
                Assert.Equal(VendorFooterOptionIds.TypeId, footer.TypeId);
                Assert.False(Assert.IsType<VendorToggleSetting>(footer.Settings[0]).Value);
                VendorChoiceSetting method = Assert.IsType<VendorChoiceSetting>(footer.Settings[1]);
                Assert.Equal("checksum32", method.Value);
                Assert.Equal(catalog.VendorCapabilities[0].Methods.Select(static item => item.Algorithm),
                    method.Choices.Select(static item => item.Value));
                Assert.All(method.Choices, static item => Assert.False(item.IsVerified));
            });
        });
    }

    /// <summary>An undeclared existing route has no selectable vendor, including after a context switch.</summary>
    [Fact]
    public void SwitchingToUndeclaredRouteClearsAcceptedOptions()
    {
        IcRuleCatalog catalog = Load();
        string routeId = catalog.VendorCapabilities[0].RouteIds[0];
        IcVendorOptions options = Read(catalog, routeId);
        VendorOptionsSession session = new("first", routeId, options.Vendors, options.Capabilities)
        {
            SelectedVendor = options.Vendors[0],
        };
        session.SetToggle("inx-footer", VendorFooterOptionIds.Enabled, true);
        Assert.Null(session.Problem);
        IcPublishedRoute next = catalog.PublishedRoutes.First(static route => route.Publication.Axes.WorkflowId == "ab-merge");
        IcVendorOptions empty = Read(catalog, next.RouteId);

        session.SetContext(next.Publication.Axes.IcId, next.RouteId, empty.Vendors, empty.Capabilities);

        Assert.Empty(session.Vendors);
        Assert.Empty(session.Capabilities);
        Assert.Null(session.SelectedVendor);
        session.SelectedVendor = options.Vendors[0];
        Assert.Equal("vendor-options.unknown-vendor", session.Problem?.Code);
    }

    /// <summary>Unknown route identities fail with a typed reason rather than looking undeclared.</summary>
    [Fact]
    public void UnknownRouteIsRejected()
    {
        IcFileResult<IcVendorOptions> result = IcVendorOptionsReader.Read(Load(), "unknown-route");

        IcFileError error = Assert.IsType<IcFileResult<IcVendorOptions>.Failure>(result).Error;
        Assert.Equal(IcFileErrorCode.DanglingReference, error.Code);
        Assert.Equal("unknown-route", error.Subject);
    }

    /// <summary>The reader preserves admitted method order while the session owns checksum32 defaulting.</summary>
    [Fact]
    public void ReorderedMethodsRetainDefaultAndUnverifiedStatus()
    {
        IcRuleCatalog catalog = Load();
        IcVendorCapability capability = catalog.VendorCapabilities[0];
        IcRuleCatalog reordered = catalog with { VendorCapabilities = [capability with { Methods = [.. capability.Methods.Reverse()] }] };
        IcVendorOptions options = Read(reordered, capability.RouteIds[0]);
        VendorOptionsSession session = new("ic", "mode", options.Vendors, options.Capabilities)
        {
            SelectedVendor = options.Vendors[0],
        };

        VendorChoiceSetting method = Assert.IsType<VendorChoiceSetting>(session.Capabilities[0].Settings[1]);
        Assert.Equal(reordered.VendorCapabilities[0].Methods.Select(static item => item.Algorithm), method.Choices.Select(static item => item.Value));
        Assert.Equal("checksum32", method.Value);
        Assert.All(method.Choices, static item => Assert.False(item.IsVerified));
    }

    private static IcRuleCatalog Load()
    {
        BuiltInIcTreeCapture capture = Assert.IsType<BuiltInIcTreeCapture>(BuiltInIcTreeSource.Instance.Capture().Capture);
        return Assert.IsType<IcFileResult<IcRuleCatalog>.Success>(IcFileTreeLoader.Load(capture.Sources)).Value;
    }

    private static IcVendorOptions Read(IcRuleCatalog catalog, string routeId)
    {
        return Assert.IsType<IcFileResult<IcVendorOptions>.Success>(IcVendorOptionsReader.Read(catalog, routeId)).Value;
    }
}
