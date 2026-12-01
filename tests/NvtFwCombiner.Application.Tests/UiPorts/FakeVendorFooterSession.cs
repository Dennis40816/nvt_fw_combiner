// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests.UiPorts;

/// <summary>Copyable footer selection fake fed by admitted profile projections, without a method table or calculators.</summary>
public sealed class FakeVendorFooterSession : IVendorFooterSession
{
    // UI thread only. Adopt one complete state before notifying; no background callbacks are started.
    private State _state;

    /// <summary>Starts a fresh, disabled session using the supplied declaration and profile table.</summary>
    public FakeVendorFooterSession(bool available, IReadOnlyList<VendorFooterMethodChoice> methods)
    {
        _state = InitialState(available, methods);
    }

    /// <inheritdoc />
    public bool IsVendorFooterAvailable => _state.Available;

    /// <inheritdoc />
    public bool IsVendorFooterEnabled
    {
        get => _state.Enabled;
        set => Adopt(_state with { Enabled = value && ReadinessProblem(_state) is null, Refusal = null });
    }

    /// <inheritdoc />
    public IReadOnlyList<VendorFooterMethodChoice> VendorFooterMethods => _state.Methods;

    /// <inheritdoc />
    public VendorFooterMethodChoice? SelectedVendorFooterMethod
    {
        get => _state.Selected;
        set
        {
            VendorFooterMethodChoice? selected = value is null
                ? null : _state.Methods.FirstOrDefault(method => method == value);
            Adopt(value is not null && selected is null
                ? _state with { Refusal = Message("vendor-footer.unknown-method") }
                : _state with { Selected = selected, Enabled = _state.Enabled && selected is not null, Refusal = null });
        }
    }

    /// <inheritdoc />
    public UiPortMessage? VendorFooterProblem => _state.Refusal ?? ReadinessProblem(_state);

    /// <inheritdoc />
    public event EventHandler? Changed;

    /// <summary>Arranges a newly declared IC/mode context; its choices start disabled with the profile default.</summary>
    public void SetContext(bool available, IReadOnlyList<VendorFooterMethodChoice> methods)
    {
        Adopt(InitialState(available, methods));
    }

    private static State InitialState(bool available, IReadOnlyList<VendorFooterMethodChoice> methods)
    {
        ArgumentNullException.ThrowIfNull(methods);
        ImmutableArray<VendorFooterMethodChoice> owned = [.. methods];
        VendorFooterMethodChoice? selected = owned.FirstOrDefault(static method =>
            string.Equals(method.Algorithm, "checksum32", StringComparison.Ordinal));
        return new State(available, false, owned, selected, null);
    }

    private static UiPortMessage? ReadinessProblem(State state)
    {
        return !state.Available ? Message("vendor-footer.unavailable")
            : state.Selected is null ? Message("vendor-footer.method-required") : null;
    }

    private static UiPortMessage Message(string code)
    {
        return new UiPortMessage(code, []);
    }

    private void Adopt(State next)
    {
        if ((next with { Methods = _state.Methods }) == _state && next.Methods.SequenceEqual(_state.Methods))
        {
            return;
        }

        _state = next;
        TestEventPublisher.Publish(Changed, this, EventArgs.Empty);
    }

    private sealed record State(bool Available, bool Enabled, ImmutableArray<VendorFooterMethodChoice> Methods,
        VendorFooterMethodChoice? Selected, UiPortMessage? Refusal);
}
