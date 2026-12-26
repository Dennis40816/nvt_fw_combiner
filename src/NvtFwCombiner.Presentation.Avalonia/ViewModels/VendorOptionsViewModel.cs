using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using NvtFwCombiner.Application.UiPorts;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed record VendorListEntry(VendorChoice? Vendor, string Label, bool CanSelect);

/// <summary>Dialog-owned immediate authoring and rollback of the optional vendor session.</summary>
internal sealed class VendorOptionsViewModel(IVendorOptionsSession? defaultSession, Func<ShellTextResources> text, Action refreshed)
    : ObservableObject
{
    private readonly Dictionary<string, (VendorChoice Vendor, VendorCapability[] Capabilities)> _openingValues =
        new(StringComparer.Ordinal);
    private IVendorOptionsSession? _session;
    private VendorChoice? _openingVendor;
    private bool _openingDisableFooter;
    private bool _open;
    private bool _refreshing;
    private readonly Dictionary<(string Capability, string Setting), VendorSettingViewModel> _rows = [];

    public VendorOptionsText Text => new(text().Language);
    public bool IsVisible => _session?.Vendors.Count > 0 || ShowsBaseFooter;
    public IReadOnlyList<VendorListEntry> Vendors { get; private set; } = [];
    public ObservableCollection<VendorSettingViewModel> Settings { get; } = [];
    public bool HasSettings => Settings.Count > 0;
    internal Domain.Firmware.Integrity.VendorFooterIntent? FooterIntent => _session?.FooterIntent;
    internal Domain.Firmware.Integrity.VendorFooterIntent? EffectiveFooter => _session?.EffectiveFooter;
    internal Domain.Firmware.Integrity.VendorFooterDefinition? ResolvedFooter => _session?.ResolvedFooter;
    internal bool DisableFooter => _session?.DisableFooter == true;
    public bool ShowsBaseFooter => _session is { BaseFooter: not null } && !_session.Capabilities.Any(static capability =>
        capability.IsAvailable && capability.Settings.Any(static setting =>
            setting is VendorToggleSetting { Id: VendorFooterOptionIds.Enabled, Value: true }));
    public bool RecalculateFooter
    {
        get => !DisableFooter;
        set
        {
            if (_open && !_refreshing && _session is not null) { _session.DisableFooter = !value; }
        }
    }
    public long? OutputLength => _session?.OutputLength;
    internal long GetOutputLength(long payloadLength) { return _session?.GetOutputLength(payloadLength) ?? payloadLength; }
    public string Warning { get; private set; } = string.Empty;
    public string? ProblemCode => _session?.Problem?.Code;

    internal string ResolveOutputFileName(string fileName)
    {
        return _session?.ResolveOutputFileName(fileName) ?? fileName;
    }

    public VendorListEntry? SelectedVendor
    {
        get => Vendors.FirstOrDefault(entry => entry.CanSelect && entry.Vendor == _session?.SelectedVendor);
        set
        {
            if (!_open || _refreshing || _session is null || value is not { CanSelect: true } ||
                value.Vendor == _session.SelectedVendor) { return; }
            _session.SelectedVendor = value.Vendor;
            RememberValues();
        }
    }

    internal void Open(IVendorOptionsSession? outputSession)
    {
        if (_open) { return; }
        _session = defaultSession ?? outputSession;
        _open = true;
        _openingVendor = _session?.SelectedVendor;
        _openingDisableFooter = DisableFooter;
        _openingValues.Clear();
        RememberValues();
        if (_session is { SelectedVendor: null, BaseFooter: { } footer } &&
            _session.Vendors.FirstOrDefault(vendor => vendor.Id == footer.VendorId) is { } baseVendor)
        {
            _session.SelectedVendor = baseVendor;
            RememberValues();
            _session.SetChoice(footer.CapabilityId, VendorFooterOptionIds.Method, footer.Algorithm);
        }
        _session?.Changed += SessionChanged;
        Refresh();
    }

    internal void Close(bool restore)
    {
        if (!_open) { return; }
        _open = false;
        if (_session is null) { return; }
        _session.Changed -= SessionChanged;
        if (restore)
        {
            foreach ((VendorChoice vendor, VendorCapability[] capabilities) in _openingValues.Values)
            {
                _session.SelectedVendor = vendor;
                foreach (VendorCapability capability in capabilities)
                {
                    // Restore choices first: clearing a footer method can turn its switch off.
                    foreach (VendorChoiceSetting choice in capability.Settings.OfType<VendorChoiceSetting>())
                    {
                        if (_session.Capabilities.FirstOrDefault(current => current.Id == capability.Id)?.Settings
                            .OfType<VendorChoiceSetting>().FirstOrDefault(current => current.Id == choice.Id)?.Value != choice.Value)
                        {
                            _session.SetChoice(capability.Id, choice.Id, choice.Value);
                        }
                    }
                    foreach (VendorToggleSetting toggle in capability.Settings.OfType<VendorToggleSetting>())
                    {
                        if (_session.Capabilities.FirstOrDefault(current => current.Id == capability.Id)?.Settings
                            .OfType<VendorToggleSetting>().FirstOrDefault(current => current.Id == toggle.Id)?.Value != toggle.Value)
                        {
                            _session.SetToggle(capability.Id, toggle.Id, toggle.Value);
                        }
                    }
                }
            }
            _session.SelectedVendor = _openingVendor;
            _session.DisableFooter = _openingDisableFooter;
        }
        _openingValues.Clear();
    }

    internal void SetToggle(string capabilityId, string settingId, bool value)
    {
        if (_open && !_refreshing) { _session?.SetToggle(capabilityId, settingId, value); }
    }

    internal void SetChoice(string capabilityId, string settingId, string? value)
    {
        if (_open && !_refreshing) { _session?.SetChoice(capabilityId, settingId, value); }
    }

    private void RememberValues()
    {
        if (_session?.SelectedVendor is { } vendor && !_openingValues.ContainsKey(vendor.Id))
        {
            _openingValues.Add(vendor.Id, (vendor, [.. _session.Capabilities]));
        }
    }

    private void SessionChanged(object? sender, EventArgs args)
    {
        if (Dispatcher.UIThread.CheckAccess()) { Refresh(); }
        else { Dispatcher.UIThread.Post(Refresh); }
    }

    internal void Refresh()
    {
        if (!_open) { return; }
        _refreshing = true;
        try
        {
            RememberValues();
            VendorOptionsText words = Text;
            List<VendorListEntry> vendors = [new(null, words.None, true)];
            foreach (IGrouping<VendorKind, VendorChoice> group in (_session?.Vendors ?? []).GroupBy(static vendor => vendor.Kind))
            {
                vendors.Add(new(null, words.Group(group.Key), false));
                vendors.AddRange(group.Select(static vendor => new VendorListEntry(vendor, vendor.DisplayName, true)));
            }
            if (!Vendors.SequenceEqual(vendors)) { Vendors = vendors; }
            List<VendorSettingViewModel> settings = [];
            foreach (VendorCapability capability in _session?.Capabilities ?? [])
            {
                foreach (VendorSetting setting in capability.Settings)
                {
                    if (ShowsBaseFooter && capability.TypeId == VendorFooterOptionIds.TypeId &&
                        setting.Id == VendorFooterOptionIds.Enabled) { continue; }
                    (string Capability, string Setting) key = (capability.Id, setting.Id);
                    if (!_rows.TryGetValue(key, out VendorSettingViewModel? row))
                    {
                        row = new VendorSettingViewModel(this, capability.Id, setting.Id);
                        _rows.Add(key, row);
                    }
                    row.Refresh(capability, setting, words);
                    if (row.IsVisible) { settings.Add(row); }
                }
            }
            for (int index = 0; index < settings.Count; index++)
            {
                if (index < Settings.Count && ReferenceEquals(Settings[index], settings[index])) { continue; }
                int previous = Settings.IndexOf(settings[index]);
                if (previous >= 0) { Settings.Move(previous, index); }
                else { Settings.Insert(index, settings[index]); }
            }
            while (Settings.Count > settings.Count) { Settings.RemoveAt(Settings.Count - 1); }
            VendorOptionChoice? unverified = Settings.Where(static row => row.IsChoice)
                .Select(static row => row.SelectedChoice).FirstOrDefault(static choice => choice is { IsVerified: false });
            Warning = _session?.Problem is { } problem ? words.Message(problem, _session.SelectedVendor?.DisplayName)
                : unverified is not null ? words.Unverified(unverified.Label) : string.Empty;
            OnPropertyChanged(string.Empty);
            refreshed();
        }
        finally { _refreshing = false; }
    }
}
