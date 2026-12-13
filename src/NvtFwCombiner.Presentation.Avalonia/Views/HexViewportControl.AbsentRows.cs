using Avalonia;
using Avalonia.Media;
using NvtFwCombiner.Presentation.Avalonia.HexViewport;
using static NvtFwCombiner.Presentation.Avalonia.ViewModels.HexRangeViewModel;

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
            DrawCenteredText(context, GetCellRect(index, y), MissingByteText);
        }
        return true;
    }
}
