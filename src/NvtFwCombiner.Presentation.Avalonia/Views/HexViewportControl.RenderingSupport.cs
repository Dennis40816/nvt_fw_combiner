using System.Globalization;
using Avalonia;
using Avalonia.Media;
using static NvtFwCombiner.Presentation.Avalonia.ViewModels.HexRangeViewModel;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

public sealed partial class HexViewportControl
{
    private string FormatReferenceLabel(long address)
    {
        return $"{FormatAddress(address)}  {ComparisonRowLabel}";
    }

    private static void DrawRoundedRectangle(DrawingContext context, IBrush? brush, IPen? pen, Rect rect, double radius)
    {
        context.DrawRectangle(brush, pen, rect, radius, radius, default);
    }

    private static void DrawText(DrawingContext context, string value, IBrush brush, Typeface typeface, double x, double y)
    {
        FormattedText text = CreateText(value, brush, typeface);
        context.DrawText(text, new Point(x, y + ((HexViewport.HexViewportSnapshot.RowHeight - text.Height) / 2)));
    }

    private FormattedText MissingByteText => CreateText("--", ReferenceTextBrush, NormalTypeface);

    private readonly record struct CellText(FormattedText[] Hex, FormattedText[] Ascii);

    private static FormattedText[] CreateHexTextCache(IBrush brush, Typeface typeface)
    {
        FormattedText[] result = new FormattedText[256];
        for (int value = 0; value < result.Length; value++)
        {
            result[value] = CreateText(value.ToString("X2", CultureInfo.InvariantCulture), brush, typeface);
        }

        return result;
    }

    private static CellText CreateCellText(IBrush brush, Typeface typeface, IBrush? asciiBrush = null)
    {
        FormattedText[] ascii = new FormattedText[128];
        for (int value = 0; value < ascii.Length; value++)
        {
            char character = ResolveAsciiCharacter((byte)value, isReference: false);
            ascii[value] = CreateText(character.ToString(), asciiBrush ?? brush, typeface);
        }

        return new(CreateHexTextCache(brush, typeface), ascii);
    }

    private static FormattedText CreateText(string value, IBrush brush, Typeface typeface, double size = 13)
    {
        return new(value, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, size, brush);
    }

    private FormattedText CreateBoundaryText(string value)
    {
        return CreateText(value, StructuralTextBrush, StrongTypeface, 9);
    }
}
