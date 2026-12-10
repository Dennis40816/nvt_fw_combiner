using Avalonia;
using Avalonia.Controls;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>The shared inspection status, collapse action and reopen action for Merge and Replace.</summary>
public sealed partial class InspectionStatusCard : UserControl
{
    /// <summary>Defines <see cref="Loading"/>.</summary>
    internal static readonly StyledProperty<ForegroundLoadingState?> LoadingProperty =
        AvaloniaProperty.Register<InspectionStatusCard, ForegroundLoadingState?>(nameof(Loading));

    /// <summary>Creates the shared status card.</summary>
    public InspectionStatusCard()
    {
        InitializeComponent();
    }

    /// <summary>The inspection state of the hosting page.</summary>
    internal ForegroundLoadingState? Loading
    {
        get => GetValue(LoadingProperty);
        set => SetValue(LoadingProperty, value);
    }
}
