using Avalonia.Controls;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Shared trash glyph with an enabled danger color and inherited disabled styling.</summary>
public sealed partial class TrashIcon : UserControl
{
    /// <summary>Initializes the themed trash glyph; FontSize preserves the caller's icon size.</summary>
    public TrashIcon()
    {
        InitializeComponent();
    }
}
