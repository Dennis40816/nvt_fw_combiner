// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Application.VendorOptions;
using NvtFwCombiner.Domain.Firmware.Integrity;

namespace NvtFwCombiner.Application.Tests.UiPorts;

/// <summary>Base observations and the run-local footer switch have independent lifecycles.</summary>
public sealed class VendorOptionsBaseFooterTests
{
    /// <summary>Receiving, replacing and clearing a Base footer publishes only effective changes and preserves off.</summary>
    [Fact]
    public void BaseFooterChangesPreserveUserChoice()
    {
        VendorOptionsSession session = new("synthetic", "replace", [],
            new Dictionary<string, IReadOnlyList<VendorCapability>>());
        VendorFooterIntent first = new("inx", "inx-footer", "checksum32");
        VendorFooterIntent second = first with { Algorithm = "sha256" };
        int changes = 0;
        session.Changed += (_, _) => changes++;

        Assert.Null(session.BaseFooter);
        Assert.False(session.DisableFooter);
        session.DisableFooter = true;
        session.DisableFooter = true;
        Assert.Equal(1, changes);
        session.SetBaseFooter(first);
        Assert.Equal(first, session.BaseFooter);
        session.SetBaseFooter(first);
        Assert.Equal(2, changes);
        session.SetBaseFooter(second);
        Assert.Equal(second, session.BaseFooter);
        Assert.Equal(3, changes);
        session.SetBaseFooter(null);
        Assert.Null(session.BaseFooter);
        Assert.True(session.DisableFooter);
        Assert.Equal(4, changes);
    }
}
