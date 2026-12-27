using Avalonia;
using Avalonia.Media;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

public sealed partial class HexViewportControl
{
    // A label opts this host into a fixed header; existing hosts keep their layout.
    internal static readonly StyledProperty<string?> ColumnHeaderLabelProperty =
        AvaloniaProperty.Register<HexViewportControl, string?>(nameof(ColumnHeaderLabel));

    internal string? ColumnHeaderLabel
    {
        get => GetValue(ColumnHeaderLabelProperty);
        set => SetValue(ColumnHeaderLabelProperty, value);
    }

    private double ColumnHeaderHeight => ColumnHeaderLabel is null ? 0 : HexViewport.HexViewportSnapshot.RowHeight;

    internal Rect GetColumnHeaderTextBounds(int column)
    {
        FormattedText text = ColumnHeaderText(column);
        Rect cell = GetCellRect(column, 0);
        return new Rect(cell.Center.X - (text.Width / 2), cell.Center.Y - (text.Height / 2), text.Width, text.Height);
    }

    private FormattedText ColumnHeaderText(int column)
    {
        return CreateText(column.ToString("X2", System.Globalization.CultureInfo.InvariantCulture), NormalTextBrush, StrongTypeface);
    }

    private void DrawColumnHeader(DrawingContext context)
    {
        if (ColumnHeaderLabel is not { } label) { return; }
        DrawText(context, label, NormalTextBrush, StrongTypeface, AddressTextStart, 0);
        for (int column = 0; column < HexViewport.HexViewportSnapshot.BytesPerRow; column++)
        {
            context.DrawText(ColumnHeaderText(column), GetColumnHeaderTextBounds(column).TopLeft);
        }
    }
}
