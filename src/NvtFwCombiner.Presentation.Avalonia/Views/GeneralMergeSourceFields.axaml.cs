using Avalonia;
using Avalonia.Controls;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>The source range editors remain bound to the existing mapping row.</summary>
public sealed partial class GeneralMergeSourceFields : UserControl
{
    internal static readonly StyledProperty<ShellTextResources?> LabelsProperty =
        AvaloniaProperty.Register<GeneralMergeSourceFields, ShellTextResources?>(nameof(Labels));
    internal ShellTextResources? Labels
    {
        get => GetValue(LabelsProperty);
        set => SetValue(LabelsProperty, value);
    }

    /// <summary>Creates the three labelled range editors.</summary>
    public GeneralMergeSourceFields()
    {
        InitializeComponent();
    }
}
