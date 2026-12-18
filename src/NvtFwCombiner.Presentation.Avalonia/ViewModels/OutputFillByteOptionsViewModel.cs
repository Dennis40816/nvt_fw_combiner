using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>The Fill byte row of Build settings: the profile default, or one custom byte for this session.</summary>
internal sealed partial class OutputFillByteOptionsViewModel : ObservableObject
{
    private readonly Func<ShellTextResources> _text;
    private readonly Action? _changed;

    internal OutputFillByteOptionsViewModel(
        Func<ShellTextResources> text, string current, string defaultValue, Action changed)
    {
        _text = text;
        AppliedValue = current;
        DefaultValue = defaultValue;
        IsCustomSelected = !StringComparer.OrdinalIgnoreCase.Equals(current, defaultValue);
        CustomText = IsCustomSelected ? current.Replace("0x", string.Empty, StringComparison.OrdinalIgnoreCase) : string.Empty;
        SelectDefaultCommand = new RelayCommand(() => IsCustomSelected = false);
        SelectCustomCommand = new RelayCommand(() => IsCustomSelected = true);
        _changed = changed;
    }

    public ShellTextResources Text => _text();

    /// <summary>Gets the profile default, for example 0xFF.</summary>
    public string DefaultValue { get; }

    /// <summary>Gets the prefix shown before the two custom digits, taken from the default value.</summary>
    public string HexPrefix => DefaultValue[..2];

    /// <summary>Gets or sets the value the current Merge session was prepared with.</summary>
    internal string AppliedValue { get; set; }

    public IRelayCommand SelectDefaultCommand { get; }

    public IRelayCommand SelectCustomCommand { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDefaultSelected), nameof(IsValid), nameof(HasValidation))]
    public partial bool IsCustomSelected { get; set; }

    /// <summary>Gets or sets the two hex digits after 0x.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsValid), nameof(HasValidation))]
    public partial string CustomText { get; set; } = string.Empty;

    public bool IsDefaultSelected => !IsCustomSelected;

    public bool IsValid => !IsCustomSelected || CtrlRamFirmwareVersionDraftState.TryParseHexByte(CustomText, out _);

    public bool HasValidation => !IsValid;

    /// <summary>Gets the value to apply, for example 0x00, or null while the box is incomplete.</summary>
    internal string? Value => !IsValid ? null : IsCustomSelected ? $"0x{CustomText.ToUpperInvariant()}" : DefaultValue;

    partial void OnIsCustomSelectedChanged(bool value) => _changed?.Invoke();

    partial void OnCustomTextChanged(string value) => _changed?.Invoke();
}
