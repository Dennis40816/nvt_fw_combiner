using CommunityToolkit.Mvvm.ComponentModel;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal enum SettingsSection
{
    Overview,
    Preferences,
    EventBufferFormat,
    Toolchain,
    Scripts,
    Interpreters,
    Version,
    SupportMatrix,
}

internal sealed partial class SettingChoiceViewModel(string value, string label) : ObservableObject
{
    public string Value { get; } = value;

    [ObservableProperty]
    public partial string Label { get; internal set; } = label;
}
