using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class IcFileEditorTests
{
    /// <summary>Full frames preserve the reference's three-column anchors in both themes and states.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task FullFrameMatchesReferenceAnchorsAndCaptures(bool dark, bool error)
    {
        using IcEditorTestHost host = await IcEditorTestHost.CreateAsync(dark: dark, tree: true);
        await host.OpenAsync();
        await host.EditAsync(error ? "9000" : "2000");
        host.Layout();
        Border header = host.Modal.FindControl<Border>("HeaderCard")!;
        Border tabs = host.Modal.FindControl<Border>("TabCard")!;
        Border issues = host.Modal.FindControl<Border>("IssuesCard")!;
        Rect HeaderBounds(Control control)
        {
            return new Rect(control.TranslatePoint(default, host.Window)!.Value, control.Bounds.Size);
        }
        Rect headerBounds = HeaderBounds(header);
        Rect tabBounds = HeaderBounds(tabs);
        Rect issueBounds = HeaderBounds(issues);
        Assert.InRange(headerBounds.X, 238, 244);
        Assert.InRange(headerBounds.Y, 70, 76);
        Assert.InRange(issueBounds.Width, 298, 302);
        Assert.InRange(issueBounds.X - headerBounds.Right, 10, 14);
        Assert.InRange(tabBounds.Y - headerBounds.Bottom, 10, 14);
        Assert.InRange(host.Field("size-0").Bounds.Height, 33, 35);
        Rect icBounds = HeaderBounds(host.Field("ic"));
        Assert.InRange(icBounds.X - headerBounds.X, 16, 20);
        Assert.InRange(icBounds.Width, 128, 132);
        Assert.Equal(error ? 1 : 0, host.Model.Issues.Count);
        using WriteableBitmap? frame = host.Window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        Assert.Equal(new PixelSize(1280, 800), frame.PixelSize);
        string? directory = Environment.GetEnvironmentVariable("NFC_VISUAL_OUTPUT_DIR");
        if (!string.IsNullOrWhiteSpace(directory))
        {
            _ = Directory.CreateDirectory(directory);
            frame.SavePng(Path.Combine(directory, $"ic-editor-{(dark ? "dark" : "light")}-{(error ? "one-error" : "normal")}.png"));
        }
    }
}
