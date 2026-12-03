// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests.UiPorts;

/// <summary>Copyable UI fake of published vendor facts; contains no profile table, planner or firmware calculator.</summary>
public sealed class FakeVendorOptionsSession : IVendorOptionsSession
{
    private ImmutableArray<VendorChoice> _vendors = [];
    private ImmutableDictionary<string, ImmutableArray<VendorCapability>> _capabilities =
        [];
    private VendorChoice? _selected;

    /// <summary>Starts a new context at None with disabled capabilities and declared checksum32 defaults.</summary>
    public FakeVendorOptionsSession(IReadOnlyList<VendorChoice> vendors,
        IReadOnlyDictionary<string, IReadOnlyList<VendorCapability>> capabilities)
    {
        SetContext(vendors, capabilities);
    }

    /// <inheritdoc />
    public IReadOnlyList<VendorChoice> Vendors => _vendors;

    /// <inheritdoc />
    public VendorChoice? SelectedVendor
    {
        get => _selected;
        set
        {
            VendorChoice? accepted = value is null ? null : _vendors.FirstOrDefault(vendor => vendor == value);
            if (value is not null && accepted is null) { Refuse("vendor-options.unknown-vendor"); return; }
            bool changed = _selected != accepted || Problem is not null;
            _selected = accepted;
            Problem = null;
            if (changed) { Publish(); }
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<VendorCapability> Capabilities => _selected is { } vendor &&
        _capabilities.TryGetValue(vendor.Id, out ImmutableArray<VendorCapability> capabilities) ? capabilities : [];

    /// <inheritdoc />
    public long? OutputLength { get; private set; }

    /// <inheritdoc />
    public UiPortMessage? Problem { get; private set; }

    /// <inheritdoc />
    public event EventHandler? Changed;

    /// <summary>Allows lifecycle tests to prove the dialog removes its one event subscription.</summary>
    public bool HasSubscribers => Changed is not null;

    /// <inheritdoc />
    public void SetToggle(string capabilityId, string settingId, bool value)
    {
        VendorCapability? capability = Editable(capabilityId, settingId);
        if (capability is null) { return; }
        if (capability.Settings.First(setting => setting.Id == settingId) is not VendorToggleSetting toggle)
        {
            Refuse("vendor-options.unknown-setting");
            return;
        }
        if (value && IsFooter(capability) && settingId == VendorFooterOptionIds.Enabled &&
            capability.Settings.OfType<VendorChoiceSetting>().FirstOrDefault(static setting =>
                setting.Id == VendorFooterOptionIds.Method)?.Value is null)
        {
            Refuse("vendor-options.method-required");
            return;
        }
        Replace(capability, [.. capability.Settings.Select(setting => setting.Id == settingId
            ? toggle with { Value = value } : setting)]);
    }

    /// <inheritdoc />
    public void SetChoice(string capabilityId, string settingId, string? value)
    {
        VendorCapability? capability = Editable(capabilityId, settingId);
        if (capability is null) { return; }
        if (capability.Settings.First(setting => setting.Id == settingId) is not VendorChoiceSetting choice)
        {
            Refuse("vendor-options.unknown-setting");
            return;
        }
        if (value is not null && !choice.Choices.Any(option => StringComparer.Ordinal.Equals(option.Value, value)))
        {
            Refuse("vendor-options.unknown-choice");
            return;
        }
        Replace(capability, [.. capability.Settings.Select(setting => setting.Id == settingId
            ? choice with { Value = value }
            : value is null && IsFooter(capability) && settingId == VendorFooterOptionIds.Method &&
                setting is VendorToggleSetting { Id: VendorFooterOptionIds.Enabled } toggle
                ? toggle with { Value = false } : setting)]);
    }

    /// <summary>Publishes a new IC/mode declaration, clearing selection and all run-local values atomically.</summary>
    public void SetContext(IReadOnlyList<VendorChoice> vendors,
        IReadOnlyDictionary<string, IReadOnlyList<VendorCapability>> capabilities)
    {
        ArgumentNullException.ThrowIfNull(vendors);
        ArgumentNullException.ThrowIfNull(capabilities);
        ImmutableArray<VendorChoice> nextVendors = [.. vendors];
        var nextCapabilities = capabilities.ToImmutableDictionary(
            static pair => pair.Key, static pair => ImmutableArray.CreateRange(pair.Value.Select(OwnDefaults)), StringComparer.Ordinal);
        bool changed = !_vendors.SequenceEqual(nextVendors) || _selected is not null || Problem is not null ||
            OutputLength is not null || _capabilities.Count != nextCapabilities.Count ||
            nextCapabilities.Any(pair => !_capabilities.TryGetValue(pair.Key, out ImmutableArray<VendorCapability> current) ||
                !EqualCapabilities(current, pair.Value));
        _vendors = nextVendors;
        _capabilities = nextCapabilities;
        _selected = null;
        Problem = null;
        OutputLength = null;
        if (changed) { Publish(); }
    }

    /// <summary>Arranges a planner projection without calculating a length or deciding firmware semantics.</summary>
    public void SetOutputState(long? length, UiPortMessage? problem = null)
    {
        if (OutputLength == length && EqualMessage(Problem, problem)) { return; }
        OutputLength = length;
        Problem = problem;
        Publish();
    }

    /// <summary>Arranges updated availability and edit permissions while retaining the supplied values.</summary>
    public void SetCapabilities(string vendorId, IReadOnlyList<VendorCapability> capabilities)
    {
        ArgumentNullException.ThrowIfNull(capabilities);
        ImmutableArray<VendorCapability> owned = [.. capabilities.Select(Own)];
        if (_capabilities.TryGetValue(vendorId, out ImmutableArray<VendorCapability> current) &&
            EqualCapabilities(current, owned)) { return; }
        _capabilities = _capabilities.SetItem(vendorId, owned);
        Publish();
    }

    private VendorCapability? Editable(string capabilityId, string settingId)
    {
        VendorCapability? capability = Capabilities.FirstOrDefault(candidate => candidate.Id == capabilityId);
        VendorSetting? setting = capability?.Settings.FirstOrDefault(candidate => candidate.Id == settingId);
        if (capability is null || setting is null) { Refuse("vendor-options.unknown-setting"); return null; }
        if (!capability.IsAvailable) { Refuse(capability.Reason ?? Message("vendor-options.unavailable")); return null; }
        if (!setting.CanChange) { Refuse(setting.Reason ?? Message("vendor-options.read-only")); return null; }
        return capability;
    }

    private void Replace(VendorCapability capability, ImmutableArray<VendorSetting> settings)
    {
        if (_selected is null) { return; }
        VendorCapability replacement = capability with { Settings = settings };
        bool changed = !EqualSettings(capability.Settings, settings) || Problem is not null;
        _capabilities = _capabilities.SetItem(_selected.Id,
            [.. Capabilities.Select(current => current.Id == capability.Id ? replacement : current)]);
        Problem = null;
        if (changed) { Publish(); }
    }

    private static VendorCapability OwnDefaults(VendorCapability capability)
    {
        VendorCapability owned = Own(capability);
        return owned with
        {
            Settings = [.. owned.Settings.Select(setting => setting switch
        {
            VendorToggleSetting toggle => toggle with { Value = false },
            VendorChoiceSetting choice when IsFooter(owned) && choice.Id == VendorFooterOptionIds.Method =>
                choice with { Value = choice.Choices.FirstOrDefault(static option => option.Value == "checksum32")?.Value },
            _ => setting,
        })]
        };
    }

    // A list that cannot change is already owned, so a later publication reuses it, as a port may.
    private static VendorCapability Own(VendorCapability capability)
    {
        return capability with
        {
            Settings = [.. capability.Settings.Select(static setting =>
            setting is VendorChoiceSetting { Choices: not ImmutableList<VendorOptionChoice> } choice
                ? choice with { Choices = [.. choice.Choices] } : setting)]
        };
    }

    private static bool IsFooter(VendorCapability capability)
    {
        return capability.TypeId == VendorFooterOptionIds.TypeId;
    }

    private static bool EqualCapabilities(IReadOnlyList<VendorCapability> left, IReadOnlyList<VendorCapability> right)
    {
        return left.Count == right.Count && left.Zip(right).All(static pair =>
            pair.First with { Settings = pair.Second.Settings, Reason = pair.Second.Reason } == pair.Second &&
            EqualMessage(pair.First.Reason, pair.Second.Reason) && EqualSettings(pair.First.Settings, pair.Second.Settings));
    }

    private static bool EqualSettings(IReadOnlyList<VendorSetting> left, IReadOnlyList<VendorSetting> right)
    {
        return left.Count == right.Count && left.Zip(right).All(static pair =>
            pair.First is VendorChoiceSetting first && pair.Second is VendorChoiceSetting second
                ? first with { Choices = second.Choices, Reason = second.Reason } == second &&
                    first.Choices.SequenceEqual(second.Choices) && EqualMessage(first.Reason, second.Reason)
                : pair.First with { Reason = pair.Second.Reason } == pair.Second && EqualMessage(pair.First.Reason, pair.Second.Reason));
    }

    private static bool EqualMessage(UiPortMessage? left, UiPortMessage? right)
    {
        return left == right || (left is not null && right is not null && left.Code == right.Code &&
            left.Arguments.Count == right.Arguments.Count && left.Arguments.All(pair =>
                right.Arguments.TryGetValue(pair.Key, out RuleValue? value) && pair.Value == value));
    }

    private void Refuse(string code)
    {
        Refuse(Message(code));
    }

    private void Refuse(UiPortMessage problem)
    {
        if (EqualMessage(Problem, problem)) { return; }
        Problem = problem;
        Publish();
    }

    private static UiPortMessage Message(string code)
    {
        return new UiPortMessage(code, []);
    }

    private void Publish()
    {
        TestEventPublisher.Publish(Changed, this, EventArgs.Empty);
    }
}
