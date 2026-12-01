// Copyright (c) 2026 MSP/FW3. All rights reserved.

namespace NvtFwCombiner.Application.UiPorts;

/// <summary>One profile-owned method code and exact algorithm identifier, without UI-owned ordering or defaults.</summary>
public sealed record VendorFooterMethodChoice(byte Code, string Algorithm);

/// <summary>Run-local selection for the declared optional Standard Merge footer; this port never executes it.</summary>
public interface IVendorFooterSession
{
    /// <summary>Whether the current IC and mode explicitly declare the optional footer step.</summary>
    bool IsVendorFooterAvailable { get; }

    /// <summary>Defaults to false for every new session and is never persisted; unavailable or unselected requests refuse.</summary>
    bool IsVendorFooterEnabled { get; set; }

    /// <summary>An owned, read-only projection of the complete profile method table in its declared order.</summary>
    IReadOnlyList<VendorFooterMethodChoice> VendorFooterMethods { get; }

    /// <summary>
    /// Defaults to the profile entry whose algorithm is checksum32, independent of its code or position.
    /// Only an exact published code/algorithm pair or null is accepted; null disables the option.
    /// </summary>
    VendorFooterMethodChoice? SelectedVendorFooterMethod { get; set; }

    /// <summary>A typed unavailable, missing-selection or last-assignment refusal; null means no current problem.</summary>
    UiPortMessage? VendorFooterProblem { get; }

    /// <summary>Notifies once after an effective state change, including a refusal; observer failures are isolated.</summary>
    event EventHandler? Changed;
}
