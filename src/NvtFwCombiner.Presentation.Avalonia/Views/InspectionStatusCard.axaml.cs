using Avalonia;
using Avalonia.Controls;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>
/// The floating inspection status shared by Merge and Replace: the status card, its Collapse button and the
/// button that opens it again. A host passes only its page's loading state; its data context is the shell
/// view model. The host's name tells the pages apart, because the parts keep the same names everywhere.
/// </summary>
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
