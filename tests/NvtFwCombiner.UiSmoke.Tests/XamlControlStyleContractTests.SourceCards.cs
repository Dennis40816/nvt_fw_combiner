using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class XamlControlStyleContractTests
{
    /// <summary>Standard card and action bounds retain the original frame anchors in both themes.</summary>
    [AvaloniaTheory]
    [InlineData(684, false, false)]
    [InlineData(684, true, true)]
    [InlineData(1100, false, true)]
    [InlineData(1100, true, false)]
    public void StandardCardGeometryKeepsFrameAndActionAnchors(double width, bool dark, bool loaded)
    {
        FirmwareSlotViewModel slot = new("dp", "DP Code", "Choose an input file.", FirmwareSlotKind.Dp)
        {
            FilePath = loaded ? "sample.bin" : null,
        };
        FirmwareSlotCard card = new() { DataContext = slot, BrowseLabel = "Browse", Width = width };
        (Window host, _, _) = HostWithProductionFirmwareSlotStyles(card);
        host.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        host.Measure(new Size(width, 1000));
        card.Measure(new Size(width, 1000));
        card.Arrange(new Rect(0, 0, width, card.DesiredSize.Height));
        Border frame = Assert.Single(card.GetVisualDescendants().OfType<Border>(),
            border => border.Classes.Contains("firmwareSlot"));
        Button browse = card.FindControl<Button>("BrowseButton")!;
        Button trash = card.FindControl<Button>("ClearButton")!;
        Point browseAt = browse.TranslatePoint(default, frame)!.Value;
        Point trashAt = trash.TranslatePoint(default, frame)!.Value;
        double border = loaded ? 1.5 : 2;
        Assert.Equal(width, frame.Bounds.Width, 3);
        Assert.Equal(frame.Bounds.Height + 12, card.Bounds.Height, 3);
        Assert.Equal(new Size(32, 32), browse.Bounds.Size);
        Assert.Equal(new Size(32, 32), trash.Bounds.Size);
        Assert.Equal(width - border - 16 - 32, trashAt.X, tolerance: 0.5);
        Assert.Equal(trashAt.X - 10 - 32, browseAt.X, 3);
        Assert.Equal((frame.Bounds.Height - 32) / 2, browseAt.Y, tolerance: 0.5);
        Assert.Equal(browseAt.Y + 16, trashAt.Y + 16, 3);
        Assert.Equal(new Thickness(16), card.FindControl<Grid>("SlotLayout")!.Margin);
        Assert.False(card.FindControl<ContentControl>("SourceFields")!.IsVisible);
    }
}
