using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.HexViewport;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class IssueHexRangeTests
{
    /// <summary>Missing coordinates come from the capture and requested range, including entirely absent ranges.</summary>
    [Theory]
    [InlineData(64, 32, 64, "")]
    [InlineData(96, 32, 64, "")]
    [InlineData(48, 32, 64, "synthetic.bin is missing 16\u00a0bytes in [0x30, 0x40).")]
    [InlineData(0, 32, 64, "synthetic.bin is missing 32\u00a0bytes in [0x20, 0x40).")]
    [InlineData(16, 32, 64, "synthetic.bin is missing 32\u00a0bytes in [0x20, 0x40).")]
    [InlineData(4096, 4032, 4160, "synthetic.bin is missing 64\u00a0bytes in [0x1000, 0x1040).")]
    public void MissingMessageUsesOnlyTheAbsentIntersection(int length, int start, int end, string fact)
    {
        ArgumentNullException.ThrowIfNull(fact);
        IssueHexRangeViewModel model = Range(new byte[length], new ByteRange(start, end - start));
        string expected = fact.Length == 0 ? string.Empty : $"The BIN is too short.\n{fact}\nSelect a complete, compatible BIN.";
        Assert.Equal(fact.Length > 0, model.HasMissingBytes);
        Assert.Equal(expected, model.MissingBytesMessage);
        Assert.Equal(MergeIssueText.SourceRange(model.Range, model.Text), model.SourceRangeLabel);
    }

    /// <summary>The dialog reuses chip/error styles and localizes the missing-byte notice.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void DialogShowsLabelledChipAndOnlyMissingBytesNotice(bool dark, bool chinese)
    {
        IssueHexRangeViewModel model = Range(new byte[4096], new ByteRange(4032, 128),
            language: chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        var modal = new IssueHexRangeModal { DataContext = model };
        var window = new Window
        {
            Width = 1000,
            Height = 800,
            Content = modal,
            RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light,
        };
        try
        {
            window.Show();
            XamlControlStyleContractTests.RenderIconStates(window);
            Border chip = Assert.Single(modal.GetVisualDescendants().OfType<Border>(), b => b.Classes.Contains("issueListChip"));
            Assert.Equal(new Thickness(2), chip.BorderThickness);
            Assert.NotNull(chip.BorderBrush);
            Assert.Equal(new CornerRadius(4), chip.CornerRadius);
            Assert.Equal(chinese ? "來源 [0xFC0, 0x1040)" : "Source [0xFC0, 0x1040)", Assert.IsType<TextBlock>(chip.Child).Text);
            Assert.Equal(chinese ? "唯讀 · 64 / 128 bytes" : "Read-only · 64 of 128 bytes", model.Summary);
            Border notice = modal.FindControl<Border>("MissingBytesNotice")!;
            Assert.True(notice.IsEffectivelyVisible);
            Assert.Contains("hexInspectorHint", notice.Classes);
            TextBlock message = Assert.Single(notice.GetVisualDescendants().OfType<TextBlock>());
            Assert.Equal(chinese
                ? "BIN 長度不足。\nsynthetic.bin：[0x1000, 0x1040) 缺少 64\u00a0位\u2060元\u2060組。\n請改選完整且相容的 BIN。"
                : "The BIN is too short.\nsynthetic.bin is missing 64\u00a0bytes in [0x1000, 0x1040).\nSelect a complete, compatible BIN.", message.Text);
            Assert.Equal(model.MissingBytesMessage, message.Text);
            global::Avalonia.Controls.Shapes.Path icon = Assert.Single(notice.GetVisualDescendants().OfType<global::Avalonia.Controls.Shapes.Path>());
            Assert.Equal(new Size(20, 20), icon.Bounds.Size);
            Assert.NotNull(icon.Stroke);
            Assert.Equal(2, icon.StrokeThickness);
            HexViewportControl viewport = modal.FindControl<HexViewportControl>("Viewport")!;
            Assert.Equal(chinese ? "位址" : "Address", viewport.ColumnHeaderLabel);
            ScrollBar scrollBar = Assert.Single(modal.GetVisualDescendants().OfType<ScrollBar>());
            Assert.Equal(chinese ? "捲動已解析結構位元組" : "Scroll resolved structure bytes", AutomationProperties.GetName(scrollBar));
            Assert.True(viewport.TranslatePoint(new Point(0, viewport.Bounds.Height), modal)!.Value.Y <=
                notice.TranslatePoint(default, modal)!.Value.Y);
            modal.DataContext = Range(new byte[4160], model.Range, language: model.Text.Language);
            XamlControlStyleContractTests.RenderIconStates(window);
            Assert.False(notice.IsEffectivelyVisible);
        }
        finally { window.Close(); }
    }

    /// <summary>Every measured header text center follows its byte column through resize and range scroll.</summary>
    [AvaloniaTheory]
    [InlineData(640)]
    [InlineData(780)]
    public void OptInHeaderAlignsWithAllSixteenByteColumnsAndStaysFixed(int width)
    {
        IssueHexRangeViewModel model = Range(CreateHexPattern(1024), new ByteRange(17, 768));
        var viewport = new HexViewportControl { Snapshot = model.ViewportSnapshot };
        var window = new Window { Width = width, Height = 400, Content = viewport };
        try
        {
            window.Show();
            XamlControlStyleContractTests.RenderIconStates(window);
            Assert.Null(viewport.ColumnHeaderLabel);
            Assert.True(viewport.TryGetCellBounds(17, out Rect original));
            Assert.Equal(0, original.Top);
            viewport.ColumnHeaderLabel = model.Text.HexEditorAddressColumnLabel;
            XamlControlStyleContractTests.RenderIconStates(window);
            Rect[] headers = [.. Enumerable.Range(0, 16).Select(viewport.GetColumnHeaderTextBounds)];

            // Use an unselected row so the selection background cannot stand in for the byte text.
            Assert.True(viewport.TryGetCellBounds(model.ViewportSnapshot.Rows[1].Address, out Rect firstCell));
            double y = firstCell.Center.Y;
            Color background = IssueListRenderTests.ReadPixel(window, new Point(firstCell.Left + 1, y));
            Assert.Contains(Enumerable.Range(0, (int)headers[0].Width), offset =>
                IssueListRenderTests.ReadPixel(window, new Point(headers[0].Left + offset, y)) != background);

            foreach (int scroll in new[] { 0, 5, model.RangeScrollMaximum })
            {
                model.RangeScrollRow = scroll;
                viewport.Snapshot = model.ViewportSnapshot;
                XamlControlStyleContractTests.RenderIconStates(window);
                for (int column = 0; column < 16; column++)
                {
                    Rect header = viewport.GetColumnHeaderTextBounds(column);
                    Assert.Equal(headers[column], header);
                    long address = model.ViewportSnapshot.Rows[0].Address + column;
                    Assert.True(viewport.TryGetCellBounds(address, out Rect cell));
                    Assert.InRange(Math.Abs(header.Center.X - cell.Center.X), 0, 0.01);
                    Assert.True(header.Bottom <= cell.Top);
                    Assert.False(viewport.TryGetCellAt(header.Center, out _, out _));
                    Assert.True(viewport.TryGetCellAt(cell.Center, out HexViewportCell hit, out _));
                    Assert.Equal(address, hit.Address);
                }
            }
        }
        finally { window.Close(); }
    }
}
