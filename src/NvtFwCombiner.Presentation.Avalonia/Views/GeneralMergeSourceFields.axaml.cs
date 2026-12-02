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
    private static readonly StyledProperty<SourceCardTextResources> TextProperty =
        AvaloniaProperty.Register<GeneralMergeSourceFields, SourceCardTextResources>(nameof(Text), new(ShellLanguage.English));
    internal SourceCardTextResources Text => GetValue(TextProperty);

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        ArgumentNullException.ThrowIfNull(change);
        base.OnPropertyChanged(change);
        if (change.Property == LabelsProperty)
        {
            SetCurrentValue(TextProperty, new(Labels?.Language ?? ShellLanguage.English));
        }
    }

    /// <summary>Creates the three labelled range editors.</summary>
    public GeneralMergeSourceFields()
    {
        InitializeComponent();
    }
}
