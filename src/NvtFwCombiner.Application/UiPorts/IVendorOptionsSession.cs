// Copyright (c) 2026 MSP/FW3. All rights reserved.

namespace NvtFwCombiner.Application.UiPorts;

/// <summary>Declared vendor groups, displayed in this order without sorting within a group.</summary>
public enum VendorKind
{
    /// <summary>Panel manufacturers.</summary>
    PanelMaker,
    /// <summary>Tier 1 suppliers.</summary>
    Tier1,
    /// <summary>Vehicle manufacturers.</summary>
    Oem,
}

/// <summary>A stable data-owned identifier, declared group and literal vendor name.</summary>
public sealed record VendorChoice(string Id, VendorKind Kind, string DisplayName);

/// <summary>A published setting value and label; verification describes sample matching, not Golden certification.</summary>
public sealed record VendorOptionChoice(string Value, string Label, bool IsVerified);

/// <summary>A setting's stable identifier and current edit permission, with a localized refusal reason.</summary>
public abstract record VendorSetting(string Id, bool CanChange, UiPortMessage? Reason);

/// <summary>A boolean setting; capability switches start off in each new IC/mode context.</summary>
public sealed record VendorToggleSetting(string Id, bool Value, bool CanChange, UiPortMessage? Reason)
    : VendorSetting(Id, CanChange, Reason);

/// <summary>
/// A nullable selection from the complete, owned, read-only Choices in declared order.
/// Footer methods default to the value checksum32, regardless of position; no other default is invented.
/// </summary>
public sealed record VendorChoiceSetting(
    string Id, string? Value, IReadOnlyList<VendorOptionChoice> Choices, bool CanChange, UiPortMessage? Reason)
    : VendorSetting(Id, CanChange, Reason)
{
    /// <summary>Finds the published choice for a dialog or command value.</summary>
    public VendorOptionChoice? FindChoice(string? value)
    {
        return Choices.FirstOrDefault(choice => StringComparer.Ordinal.Equals(choice.Value, value));
    }
}

/// <summary>
/// One declared capability in port order. Unavailable capabilities remain published with a Reason;
/// Presentation must not infer availability from IC names, filenames or vendor identifiers.
/// Settings and their choice lists are owned, read-only projections.
/// </summary>
public sealed record VendorCapability(
    string Id, string TypeId, string TitleKey, bool IsAvailable, UiPortMessage? Reason,
    IReadOnlyList<VendorSetting> Settings);

/// <summary>Shared identifiers for the appended footer capability and its two settings.</summary>
public static class VendorFooterOptionIds
{
    /// <summary>The footer capability TypeId.</summary>
    public const string TypeId = "appended-footer";
    /// <summary>The localized capability TitleKey.</summary>
    public const string TitleKey = "vendor.append-footer";
    /// <summary>The VendorToggleSetting Id that enables the footer.</summary>
    public const string Enabled = "enabled";
    /// <summary>The VendorChoiceSetting Id that selects its method.</summary>
    public const string Method = "method";
}

/// <summary>
/// Run-local vendor authoring, without persistence or firmware execution. Application adapts only selected,
/// enabled capabilities to the existing planner/executor; None activates none of them.
/// </summary>
/// <remarks>
/// While a dialog is open, the host keeps the IC and mode fixed, and a setting the dialog has changed
/// stays writable until the dialog closes, so Cancel can write the opening values back through these setters.
/// A new IC or mode starts with no vendor selected.
/// </remarks>
public interface IVendorOptionsSession
{
    /// <summary>
    /// Owned, read-only vendors in PanelMaker, Tier1, Oem order and data order within each group.
    /// Empty when the IC/mode declares no vendor capabilities; temporarily unavailable vendors remain listed.
    /// Presentation omits empty group captions and never sorts or filters vendors.
    /// </summary>
    IReadOnlyList<VendorChoice> Vendors { get; }

    /// <summary>
    /// Defaults to null (None) for every new session and IC/mode context; never persisted.
    /// Accepts only a published vendor value or null. Selection writes immediately; None activates no capabilities.
    /// Switching vendors retains their setting values within this context so dialog cancellation can restore them.
    /// </summary>
    VendorChoice? SelectedVendor { get; set; }

    /// <summary>
    /// Complete capabilities for the selected vendor in declared order, or empty for None.
    /// Capabilities disallowed by the current IC remain present, unavailable and accompanied by their reason.
    /// </summary>
    IReadOnlyList<VendorCapability> Capabilities { get; }

    /// <summary>The footer that the accepted Base or the deciding Merge input brings, or null without one. Selecting None keeps it.</summary>
    Domain.Firmware.Integrity.VendorFooterIntent? BaseFooter { get; }

    /// <summary>Publishes that input observation without changing the user's footer choice.</summary>
    void SetBaseFooter(Domain.Firmware.Integrity.VendorFooterIntent? footer);

    /// <summary>Suppresses explicit and input footers for this run; the only way to drop an input footer. Defaults to false.</summary>
    bool DisableFooter { get; set; }

    /// <summary>The resolved footer for marking bundle names after applying user edits.</summary>
    Domain.Firmware.Integrity.VendorFooterDefinition? ResolvedFooter { get; }

    /// <summary>Projects the delivery filename through the host's declared vendor naming owner.</summary>
    string ResolveOutputFileName(string fileName)
    {
        return fileName;
    }

    /// <summary>
    /// Captures the selected, available footer method for one run: an enabled footer, or another method chosen
    /// on the Base's own footer, which needs no switch.
    /// </summary>
    Domain.Firmware.Integrity.VendorFooterIntent? FooterIntent
    {
        get
        {
            static bool Enabled(VendorCapability capability)
            {
                return capability.Settings.Any(static setting =>
                    setting is VendorToggleSetting { Id: VendorFooterOptionIds.Enabled, Value: true });
            }

            VendorCapability? footer = Capabilities.FirstOrDefault(capability =>
                capability is { IsAvailable: true, TypeId: VendorFooterOptionIds.TypeId } &&
                (capability.Id == BaseFooter?.CapabilityId || Enabled(capability)));
            return SelectedVendor is { } vendor && footer?.Settings.OfType<VendorChoiceSetting>()
                .FirstOrDefault(static setting => setting.Id == VendorFooterOptionIds.Method)?.Value is { } method &&
                (Enabled(footer) || (vendor.Id == BaseFooter?.VendorId && method != BaseFooter.Algorithm))
                ? new(vendor.Id, footer.Id, method) : null;
        }
    }

    /// <summary>The footer this run appends: the explicit choice, else <see cref="BaseFooter"/>; null when switched off.</summary>
    Domain.Firmware.Integrity.VendorFooterIntent? EffectiveFooter => DisableFooter ? null : FooterIntent ?? BaseFooter;

    /// <summary>
    /// Immediately assigns a published toggle on the selected vendor. Unknown, unavailable or read-only settings
    /// refuse without altering accepted values. A footer cannot enable without a selected published method.
    /// Dialogs retain opening values and write them back on Cancel, Escape or close; Continue keeps writes.
    /// </summary>
    void SetToggle(string capabilityId, string settingId, bool value);

    /// <summary>
    /// Immediately assigns an exact published choice Value or null; foreign values refuse with Problem.
    /// Clearing a footer method disables its toggle; disabling its toggle retains the accepted method.
    /// Unknown, unavailable or read-only settings refuse without altering accepted values.
    /// </summary>
    void SetChoice(string capabilityId, string settingId, string? value);

    /// <summary>
    /// Complete nonnegative output length from the same planner Build uses, including enabled vendor capabilities.
    /// Null means not yet calculable; Presentation retains its existing size display and never adds a footer size.
    /// </summary>
    long? OutputLength { get; }

    /// <summary>Returns the complete length of a FlashCode payload with the current vendor settings.</summary>
    long GetOutputLength(long payloadLength)
    {
        return checked(payloadLength + (EffectiveFooter is null ? 0 : Domain.Firmware.Integrity.VendorFooterReader.Length));
    }

    /// <summary>A typed current planning or assignment problem for the dialog status line; null means no problem.</summary>
    UiPortMessage? Problem { get; }

    /// <summary>
    /// Notifies once after each effective change, including a changed refusal, with the entire state adopted.
    /// Equal assignments and equal context publications are silent; observer failures are isolated.
    /// Dialog subscribers refresh from the port and unsubscribe on close.
    /// </summary>
    event EventHandler? Changed;
}
