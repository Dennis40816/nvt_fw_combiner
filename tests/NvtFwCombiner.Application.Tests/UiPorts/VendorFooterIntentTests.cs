// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Application.VendorOptions;
using NvtFwCombiner.Domain.Firmware.Integrity;
using static NvtFwCombiner.Application.Tests.UiPorts.VendorOptionsSamples;

namespace NvtFwCombiner.Application.Tests.UiPorts;

/// <summary>Checks run requests capture values rather than a mutable authoring session.</summary>
public sealed class VendorFooterIntentTests
{
    /// <summary>None and disabled selections carry no footer intent.</summary>
    [Fact]
    public void NoneAndDisabledCaptureNoIntent()
    {
        VendorOptionsSession session = CreateSession();
        Assert.Null(session.CaptureFooterIntent());
        session.SelectedVendor = Vendors[0];
        Assert.Null(session.CaptureFooterIntent());
    }

    /// <summary>A captured method is immutable across later changes and context reset.</summary>
    [Fact]
    public void CapturedIntentOwnsTheSelectedValues()
    {
        VendorOptionsSession session = CreateSession();
        session.SelectedVendor = Vendors[0];
        session.SetToggle(FooterId, VendorFooterOptionIds.Enabled, true);

        VendorFooterIntent intent = Assert.IsType<VendorFooterIntent>(session.CaptureFooterIntent());
        session.SetChoice(FooterId, VendorFooterOptionIds.Method, "crc32");
        VendorFooterIntent changed = Assert.IsType<VendorFooterIntent>(session.CaptureFooterIntent());
        session.SetChoice(FooterId, VendorFooterOptionIds.Method, null);

        Assert.Equal(new VendorFooterIntent("inx", FooterId, "checksum32"), intent);
        Assert.Equal(new VendorFooterIntent("inx", FooterId, "crc32"), changed);
        Assert.Null(session.CaptureFooterIntent());
        session.SetContext("other-ic", "standard-merge", Vendors, Declarations());
        Assert.Null(session.CaptureFooterIntent());
        Assert.Equal("checksum32", intent.Algorithm);
    }

    private static VendorOptionsSession CreateSession()
    {
        return new VendorOptionsSession("synthetic-ic", "standard-merge", Vendors, Declarations());
    }

    private static Dictionary<string, IReadOnlyList<VendorCapability>> Declarations()
    {
        return Vendors.ToDictionary(static vendor => vendor.Id,
            static _ => (IReadOnlyList<VendorCapability>)[Footer()], StringComparer.Ordinal);
    }
}
