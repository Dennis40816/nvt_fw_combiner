using Avalonia;
using Avalonia.Media;
using NvtFwCombiner.Presentation.Avalonia.HexViewport;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

public sealed partial class HexViewportControl
{
    internal static readonly StyledProperty<string> EndOfFileLabelProperty =
        AvaloniaProperty.Register<HexViewportControl, string>(nameof(EndOfFileLabel), "End of file");

    internal string EndOfFileLabel
    {
        get => GetValue(EndOfFileLabelProperty);
        set => SetValue(EndOfFileLabelProperty, value);
    }

    private bool DrawAbsentRow(DrawingContext context, HexViewportRow row, double y)
    {
        if (row.IsEndOfFile)
        {
            DrawText(context, $"── {EndOfFileLabel} {FormatAddress(row.Address)} ──",
                NormalTextBrush, StrongTypeface, AddressTextStart, y);
            return true;
        }
        if (row.MissingByteCount == 0) { return false; }
        DrawText(context, FormatAddress(row.Address), ReferenceTextBrush, StrongTypeface, AddressTextStart, y);
        for (int index = 0; index < row.MissingByteCount; index++)
        {
            Rect rect = GetCellRect(index, y);
            FormattedText text = CreateText("--", ReferenceTextBrush, NormalTypeface);
            context.DrawText(text, new Point(rect.Center.X - (text.Width / 2), rect.Center.Y - (text.Height / 2)));
        }
        return true;
    }
}
