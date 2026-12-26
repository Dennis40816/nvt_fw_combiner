// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Application.VendorOptions;
using NvtFwCombiner.Domain.Firmware.Integrity;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests.UiPorts;

/// <summary>UI test driver delegating all authoring semantics to the production session.</summary>
public sealed class FakeVendorOptionsSession : IVendorOptionsSession
{
    private readonly VendorOptionsSession _session;

    /// <summary>Starts an isolated synthetic context without loading profile data.</summary>
    public FakeVendorOptionsSession(IReadOnlyList<VendorChoice> vendors,
        IReadOnlyDictionary<string, IReadOnlyList<VendorCapability>> capabilities)
    {
        _session = new VendorOptionsSession("synthetic", "synthetic", vendors, capabilities);
        _session.Changed += (_, _) => TestEventPublisher.Publish(Changed, this, EventArgs.Empty);
    }

    /// <inheritdoc />
    public IReadOnlyList<VendorChoice> Vendors => _session.Vendors;

    /// <inheritdoc />
    public VendorChoice? SelectedVendor
    {
        get => _session.SelectedVendor;
        set => _session.SelectedVendor = value;
    }

    /// <inheritdoc />
    public IReadOnlyList<VendorCapability> Capabilities => _session.Capabilities;

    /// <inheritdoc />
    public VendorFooterIntent? BaseFooter => _session.BaseFooter;

    /// <inheritdoc />
    public VendorFooterDefinition? ResolvedFooter => _session.ResolvedFooter;

    /// <inheritdoc />
    public void SetBaseFooter(VendorFooterIntent? footer)
    {
        _session.SetBaseFooter(footer);
    }

    /// <inheritdoc />
    public bool DisableFooter
    {
        get => _session.DisableFooter;
        set => _session.DisableFooter = value;
    }

    /// <inheritdoc />
    public long? OutputLength => _session.OutputLength;

    /// <inheritdoc />
    public UiPortMessage? Problem => _session.Problem;

    /// <inheritdoc />
    public event EventHandler? Changed;

    /// <summary>Whether the dialog has a live subscription.</summary>
    public bool HasSubscribers => Changed is not null;

    /// <inheritdoc />
    public void SetToggle(string capabilityId, string settingId, bool value)
    {
        _session.SetToggle(capabilityId, settingId, value);
    }

    /// <inheritdoc />
    public void SetChoice(string capabilityId, string settingId, string? value)
    {
        _session.SetChoice(capabilityId, settingId, value);
    }

    /// <summary>Publishes synthetic context facts through the production boundary.</summary>
    public void SetContext(IReadOnlyList<VendorChoice> vendors,
        IReadOnlyDictionary<string, IReadOnlyList<VendorCapability>> capabilities)
    {
        _session.SetContext("synthetic", "synthetic", vendors, capabilities);
    }

    /// <summary>Supplies a synthetic planner projection.</summary>
    public void SetOutputState(long? length, UiPortMessage? problem = null)
    {
        _session.SetOutputState(length, problem);
    }

    /// <summary>Supplies synthetic availability and edit permissions.</summary>
    public void SetCapabilities(string vendorId, IReadOnlyList<VendorCapability> capabilities)
    {
        _session.SetCapabilities(vendorId, capabilities);
    }
}
