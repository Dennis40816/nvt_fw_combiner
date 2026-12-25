using CommunityToolkit.Mvvm.ComponentModel;
using NvtFwCombiner.Application.UiPorts;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>A published setting rendered as a switch or a choice, with no firmware policy.</summary>
internal sealed class VendorSettingViewModel(VendorOptionsViewModel owner, string capabilityId, string settingId)
    : ObservableObject
{
    private VendorSetting? _setting;
    public string Id { get; } = settingId;
    public string Label { get; private set; } = string.Empty;
    public string? Reason { get; private set; }
    public bool CanChange { get; private set; }
    public bool IsToggle => _setting is VendorToggleSetting;
    public bool IsChoice => _setting is VendorChoiceSetting;
    public bool IsVisible { get; private set; }
    public IReadOnlyList<VendorOptionChoice> Choices => (_setting as VendorChoiceSetting)?.Choices ?? [];

    public bool ToggleValue
    {
        get => _setting is VendorToggleSetting { Value: true };
        set
        {
            if (CanChange && value != ToggleValue)
            {
                owner.SetToggle(capabilityId, Id, value);
            }
        }
    }

    public VendorOptionChoice? SelectedChoice
    {
        get => _setting is VendorChoiceSetting setting
            ? setting.Choices.FirstOrDefault(choice => StringComparer.Ordinal.Equals(choice.Value, setting.Value)) : null;
        set
        {
            if (CanChange && !StringComparer.Ordinal.Equals(value?.Value, SelectedChoice?.Value))
            {
                owner.SetChoice(capabilityId, Id, value?.Value);
            }
        }
    }

    internal void Refresh(VendorCapability capability, VendorSetting setting, VendorOptionsText text)
    {
        _setting = setting;
        bool footer = capability.TypeId == VendorFooterOptionIds.TypeId;
        Label = footer && Id == VendorFooterOptionIds.Method ? text.FooterMethod
            : IsToggle ? text.Capability(capability.TitleKey) : Id;
        CanChange = capability.IsAvailable && setting.CanChange;
        Reason = (!capability.IsAvailable ? capability.Reason : setting.Reason) is { } reason
            ? text.Message(reason, owner.SelectedVendor?.Vendor?.DisplayName, Label) : null;
        IsVisible = !footer || Id != VendorFooterOptionIds.Method ||
            (owner.ShowsBaseFooter && owner.RecalculateFooter) ||
            capability.Settings.OfType<VendorToggleSetting>().Any(static toggle =>
                toggle.Id == VendorFooterOptionIds.Enabled && toggle.Value);
        OnPropertyChanged(string.Empty);
    }
}
