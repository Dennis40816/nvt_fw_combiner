using CommunityToolkit.Mvvm.ComponentModel;
using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>The Fill byte row of Build settings: a text value with an inline pen edit, like the output file name.</summary>
internal sealed partial class OutputFillByteOptionsViewModel : ObservableObject
{
    private readonly Func<ShellTextResources> _text;
    private readonly Action? _changed;

    internal OutputFillByteOptionsViewModel(
        Func<ShellTextResources> text, string current, string defaultValue, Action changed)
    {
        _text = text;
        AppliedValue = current;
        AcceptedValue = current;
        DefaultValue = defaultValue;
        _changed = changed;
    }

    public ShellTextResources Text => _text();

    /// <summary>Gets the profile default, for example 0xFF.</summary>
    public string DefaultValue { get; }

    /// <summary>Gets the prefix shown before the two digits in the box, taken from the default value.</summary>
    public string HexPrefix => DefaultValue[..2];

    /// <summary>Gets or sets the value the current Merge session was prepared with.</summary>
    internal string AppliedValue { get; set; }

    /// <summary>Gets the value shown as text when the box is closed, for example 0x00.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UsesDefault), nameof(DefaultNote))]
    public partial string AcceptedValue { get; private set; } = string.Empty;

    /// <summary>Gets a value that is true when the box is open.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDisplayed), nameof(IsValid), nameof(HasValidation))]
    public partial bool IsEditing { get; private set; }

    /// <summary>Gets or sets the two hex digits after 0x while the box is open.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsValid), nameof(HasValidation))]
    public partial string CustomText { get; set; } = string.Empty;

    /// <summary>Gets a value that is true when the text value shows and the pen is offered.</summary>
    public bool IsDisplayed => !IsEditing;

    /// <summary>Gets a value that is true when the accepted value is the profile default.</summary>
    public bool UsesDefault => StringComparer.OrdinalIgnoreCase.Equals(AcceptedValue, DefaultValue);

    /// <summary>Gets the muted mark after the value (a space and Default) when the value is the profile default, else empty.</summary>
    public string DefaultNote => UsesDefault ? "\u2002" + Text.OutputFillByteDefaultLabel : string.Empty;

    /// <summary>Gets a value that is true when the box can be closed with the tick and Continue is free.</summary>
    public bool IsValid => !IsEditing || CtrlRamFirmwareVersionDraftState.TryParseHexByte(CustomText, out _);

    public bool HasValidation => !IsValid;

    /// <summary>Gets the value to apply, for example 0x00, or null while the box holds an incomplete value.</summary>
    internal string? Value => !IsValid ? null : IsEditing ? $"0x{CustomText.ToUpperInvariant()}" : AcceptedValue;

    /// <summary>Opens the box with the current digits.</summary>
    internal void BeginEdit()
    {
        if (IsEditing) { return; }
        CustomText = AcceptedValue.Replace("0x", string.Empty, StringComparison.OrdinalIgnoreCase);
        IsEditing = true;
        _changed?.Invoke();
    }

    /// <summary>Keeps the digits and shows them as text again. An incomplete value stays open.</summary>
    internal void CompleteEdit()
    {
        if (!IsEditing || Value is not { } value) { return; }
        AcceptedValue = value;
        IsEditing = false;
        _changed?.Invoke();
    }

    /// <summary>Drops the digits and shows the last accepted value again.</summary>
    internal void CancelEdit()
    {
        if (!IsEditing) { return; }
        IsEditing = false;
        _changed?.Invoke();
    }

    partial void OnCustomTextChanged(string value) => _changed?.Invoke();
}
