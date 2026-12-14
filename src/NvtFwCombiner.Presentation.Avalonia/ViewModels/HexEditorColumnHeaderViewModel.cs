using CommunityToolkit.Mvvm.ComponentModel;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class HexEditorColumnHeaderViewModel(int index) : ObservableObject
{
    public string Label { get; } = index.ToString("X2", System.Globalization.CultureInfo.InvariantCulture);

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}
