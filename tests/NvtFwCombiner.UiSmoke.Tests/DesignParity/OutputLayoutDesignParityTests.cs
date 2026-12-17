using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.TextFormatting;
using Avalonia.Threading;
using Avalonia.Styling;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests.DesignParity;

/// <summary>
/// Opt-in app side of scripts/design_parity.py: renders the real output-layout panel with the
/// design mock's own data and writes each state as the flat element list the mock exporter writes.
/// </summary>
public sealed class OutputLayoutDesignParityTests
{
    private const string Folder = "tests/NvtFwCombiner.UiSmoke.Tests/DesignParity/output-layout-v11";
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Exports every state of the parity spec in one theme.</summary>
    [AvaloniaTheory]
    [InlineData("light")]
    [InlineData("dark")]
    public async Task ExportsTheOutputLayoutInEverySpecState(string theme)
    {
        string? visual = Environment.GetEnvironmentVariable("NFC_VISUAL_OUTPUT_DIR");
        if (string.IsNullOrWhiteSpace(visual)) { return; }
        string directory = Path.Combine(visual, "parity");
        _ = Directory.CreateDirectory(directory);
        string root = Root();
        using var spec = JsonDocument.Parse(await File.ReadAllTextAsync(
            Path.Combine(root, Folder, "spec.json"), TestContext.Current.CancellationToken));
        using var fixture = JsonDocument.Parse(await File.ReadAllTextAsync(
            Path.Combine(root, Folder, "fixture.json"), TestContext.Current.CancellationToken));

        // A real compiled 951 AB layout supplies the facts that only a snapshot knows, such as "Defined by".
        using var workspace = TempWorkspace.Create("output-layout-design-parity");
        bool dark = theme == "dark";
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, height: 2400, dark: dark, chinese: false);
        UiLaunchOptions options = UiLaunchOptions.Parse(Ab951VisualInputs.Arguments(workspace));
        Assert.Empty(options.Issues);
        host.Shell.ShowHomeCommand.Execute(null);
        await MainWindow.ApplyAbMergeLaunchAsync(host.Shell, options.AbMerge!, TestContext.Current.CancellationToken);
        await host.Shell.WorkflowSession.SetSlotFileAsync("ldc-input", Ab951VisualInputs.Ldc(workspace), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        MemoryLayoutSnapshot layout = Assert.IsType<MemoryLayoutSnapshot>(host.Model.Layout);

        foreach (JsonElement state in spec.RootElement.GetProperty("states").EnumerateArray())
        {
            string name = state.GetProperty("name").GetString() + "-" + theme;
            var panel = new OutputLayoutPanel
            {
                // The mock draws its 1 px ring outside its 430 px card; the app's border is inside the panel.
                Width = 432,
                ReducedMotion = true,
                HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Left,
                VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Top,
                Model = Model(layout, fixture.RootElement),
            };
            var window = new Window
            {
                Width = 520,
                Height = 2400,
                RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light,
                Content = new Border { Padding = new Thickness(12), Child = panel },
            };
            OutputLayoutVisuals.Resource(window, TemplatedControl.BackgroundProperty, "NfcAppBackgroundBrush");
            window.Show();
            try
            {
                await SettleAsync(window);
                if (state.GetProperty("view").GetString() == "bank")
                {
                    RadioButton bank = panel.GetVisualDescendants().OfType<RadioButton>().Last();
                    bank.Command!.Execute(bank.CommandParameter);
                    await SettleAsync(window);
                }
                OutputLayoutRowList tree = panel.FindControl<OutputLayoutRowList>("LayoutTree")!;
                IReadOnlyList<OutputLayoutNodeViewModel> level = tree.Nodes;
                var path = new List<string>();
                foreach (JsonElement index in state.GetProperty("open").EnumerateArray())
                {
                    OutputLayoutNodeViewModel node = level[index.GetInt32()];
                    path.Add(node.Id);
                    level = node.Children;
                }
                tree.OpenPath = path;
                await SettleAsync(window);
                using Bitmap frame = Assert.IsType<Bitmap>(window.CaptureRenderedFrame(), exactMatch: false);
                Save(frame, window, panel, Path.Combine(directory, name + ".png"));
                List<Dictionary<string, object?>> elements = Export(panel);
                await MeasureShadowsAsync(window, panel, frame, elements, spec.RootElement.GetProperty("shadowProbes"));
                await File.WriteAllTextAsync(Path.Combine(directory, name + ".json"),
                    JsonSerializer.Serialize(elements, Json) + "\n", TestContext.Current.CancellationToken);
            }
            finally
            {
                window.Close();
            }
        }
    }

    /// <summary>How much darker each drop shadow makes the spec's probe points: the frame without shadows minus the drawn frame.</summary>
    private static async Task MeasureShadowsAsync(Window window, OutputLayoutPanel panel, Bitmap drawn,
        List<Dictionary<string, object?>> elements, JsonElement probes)
    {
        Border card = panel.GetVisualDescendants().OfType<Border>().First(border => border.Classes.Contains("outputLayoutFrame"));
        Point origin = card.Child!.TranslatePoint(default, window)!.Value;
        foreach (Border border in panel.GetVisualDescendants().OfType<Border>().Where(border => HasDrop(border.BoxShadow)).ToArray())
        {
            border.BoxShadow = default;
        }
        await SettleAsync(window);
        using Bitmap flat = Assert.IsType<Bitmap>(window.CaptureRenderedFrame(), exactMatch: false);
        byte[] on = Pixels(drawn), off = Pixels(flat);
        foreach (Dictionary<string, object?> element in elements)
        {
            if (!element.Remove("shadowed", out object? value) || value is not true) { continue; }
            double[] bounds = (double[])element["bounds"]!;
            int[] points = [.. probes.GetProperty((string)element["kind"]!).EnumerateArray().Select(probe =>
            {
                int x = (int)(origin.X + bounds[0] + (bounds[2] * probe[0].GetDouble()) + probe[2].GetDouble());
                int y = (int)(origin.Y + bounds[1] + (bounds[3] * probe[1].GetDouble()) + probe[3].GetDouble());
                return ((y * drawn.PixelSize.Width) + x) * 4;
            })];
            element["depth"] = points.Select(at => Math.Round((Sum(off, at) - Sum(on, at)) / 3.0)).ToArray();
            element["under"] = points.Select(at => Math.Round(Sum(off, at) / 3.0)).ToArray();
        }
    }

    private static int Sum(byte[] pixels, int at)
    {
        return pixels[at] + pixels[at + 1] + pixels[at + 2];
    }

    private static byte[] Pixels(Bitmap frame)
    {
        using var image = new WriteableBitmap(frame.PixelSize, frame.Dpi, frame.Format, frame.AlphaFormat);
        using Avalonia.Platform.ILockedFramebuffer buffer = image.Lock();
        byte[] bytes = new byte[buffer.RowBytes * buffer.Size.Height];
        frame.CopyPixels(new PixelRect(frame.PixelSize), buffer.Address, bytes.Length, buffer.RowBytes);
        System.Runtime.InteropServices.Marshal.Copy(buffer.Address, bytes, 0, bytes.Length);
        return bytes;
    }

    private static bool HasDrop(BoxShadows shadows)
    {
        for (int i = 0; i < shadows.Count; i++)
        {
            if (shadows[i].Blur > 0) { return true; }
        }
        return false;
    }

    private static async Task SettleAsync(Window window)
    {
        for (int pass = 0; pass < 4; pass++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            await Task.Delay(120, TestContext.Current.CancellationToken);
        }
    }

    private static string Root()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, Folder))) { return directory.FullName; }
        }
        throw new DirectoryNotFoundException("The design-parity fixture folder was not found above the test output.");
    }

    private static OutputLayoutPanelModel Model(MemoryLayoutSnapshot layout, JsonElement fixture)
    {
        ShellTextResources text = ShellTextResources.For(ShellLanguage.English);
        var model = new OutputLayoutPanelModel([], text: text,
            context: new OutputLayoutDisplayContext(layout, DeviceLabel: fixture.GetProperty("device").GetString()!));
        var bankNames = new Dictionary<string, string>();
        string Title(MemoryLayoutNode node)
        {
            return node.Kind == MemoryLayoutNodeKind.Bank ? bankNames[node.Id]
                : OutputLayoutPanelText.BankInputTitle(node, layout) ?? OutputLayoutPanelText.InputTitle(layout.InputAreas.Values.First(input => input.ArtifactKind == node.File), ab: true);
        }
        IReadOnlyList<OutputLayoutNodeViewModel> Read(string view)
        {
            MemoryLayoutNode[] nodes = [.. fixture.GetProperty(view).EnumerateArray().Select((node, i) => Node(node, $"{view}/{i}", bankNames))];
            return OutputLayoutNodeViewModel.Create(nodes, text, Title, region => region.RegionId, layout: layout);
        }
        Set("Nodes", Read("file"));
        Set("BankNodes", Read("bank"));
        return model;

        // The model normally projects its nodes from the snapshot; the parity run replaces them with the mock's.
        void Set(string property, IReadOnlyList<OutputLayoutNodeViewModel> value)
        {
            typeof(OutputLayoutPanelModel).GetField($"<{property}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(model, value);
        }
    }

    private static MemoryLayoutNode Node(JsonElement node, string id, Dictionary<string, string> bankNames)
    {
        MemoryLayoutNodeKind kind = Enum.Parse<MemoryLayoutNodeKind>(node.GetProperty("kind").GetString()!);
        IReadOnlyList<ByteRange> ranges = MemoryLayoutNode.Merge(node.GetProperty("ranges").EnumerateArray()
            .Select(range => ByteRange.FromStartEndExclusive(range[0].GetInt64(), range[1].GetInt64())));
        string? name = node.GetProperty("name").GetString();
        if (kind == MemoryLayoutNodeKind.Bank) { bankNames[id] = name!; }
        MemoryLayoutNode[] children = node.TryGetProperty("children", out JsonElement list)
            ? [.. list.EnumerateArray().Select((child, i) => Node(child, $"{id}/{i}", bankNames))] : [];
        MemoryArtifactKind? file = node.GetProperty("file").GetString() is { } value ? Enum.Parse<MemoryArtifactKind>(value) : null;
        FirmwareRegion? declaration = kind == MemoryLayoutNodeKind.Region
            ? new FirmwareRegion(name!, null, FirmwareRegionOwner.Dp, FirmwareRegionKind.Data,
                ByteRange.FromStartEndExclusive(ranges[0].Start, ranges[^1].EndExclusive), FirmwareWriteConstraint.ExplicitRange)
            : null;
        return new(id, kind, "flash", ranges, file, null, declaration, null, [], children);
    }

    private static List<Dictionary<string, object?>> Export(OutputLayoutPanel panel)
    {
        Border card = panel.GetVisualDescendants().OfType<Border>().First(border => border.Classes.Contains("outputLayoutFrame"));
        // Bounds are relative to the box inside the border, which is what the mock calls the card.
        Control inside = card.Child!;
        var output = new List<Dictionary<string, object?>>();
        Visit(card);
        return output;

        double[] Box(Visual visual, Rect local)
        {
            Rect r = local.TransformToAABB(visual.TransformToVisual(inside)!.Value);
            return [R(r.X), R(r.Y), R(r.Width), R(r.Height)];
        }
        double[] Own(Visual visual)
        {
            return Box(visual, new Rect(visual.Bounds.Size));
        }
        void Text(string kind, TextBlock block, int? weight = null)
        {
            TextLine line = block.TextLayout.TextLines[0];
            string text = block.Inlines is { Count: > 0 } runs ? string.Concat(runs.OfType<Run>().Select(run => run.Text)) : block.Text ?? string.Empty;
            output.Add(new()
            {
                ["kind"] = kind,
                ["text"] = text.Trim(),
                ["weight"] = weight ?? (int)block.FontWeight,
                ["bounds"] = Box(block, new Rect(block.Padding.Left + line.Start, block.Padding.Top, line.Width, line.Height)),
            });
        }
        void Visit(Visual visual)
        {
            if (visual is Control { IsVisible: false }) { return; }
            switch (visual)
            {
                case Border border when border == card:
                    output.Add(new() { ["kind"] = "card", ["bounds"] = Own(inside), ["border"] = border.BorderThickness.Top, ["radius"] = Radius(border.CornerRadius) });
                    break;
                case TextBlock { Name: "LayoutTitle" } title:
                    Text("title", title);
                    return;
                case TextBlock { Name: "LayoutCapacity" } total:
                    Text("total", total, (int)(total.Inlines!.OfType<Run>().FirstOrDefault()?.FontWeight ?? total.FontWeight));
                    return;
                case TextBlock { Name: "LayoutDevice" } device:
                    Text("device", device);
                    return;
                case Border border when border.Classes.Contains("layoutPartBankTrack"):
                    output.Add(new() { ["kind"] = "switch", ["bounds"] = Own(border), ["radius"] = Radius(border.CornerRadius) });
                    break;
                case RadioButton choice:
                    output.Add(new()
                    {
                        ["kind"] = "switch-item",
                        ["text"] = choice.Content as string,
                        ["weight"] = (int)choice.FontWeight,
                        ["bounds"] = Own(choice),
                        ["border"] = Ring(choice),
                        ["radius"] = Radius(choice.CornerRadius),
                        ["selected"] = choice.IsChecked == true,
                    });
                    return;
                case OutputLayoutBar bar:
                    Bar(bar);
                    return;
                case Border border when border.Classes.Contains("layoutNodeRowsFrame"):
                    var rows = new Dictionary<string, object?> { ["kind"] = "rows", ["bounds"] = Own(border), ["border"] = border.BorderThickness.Top, ["radius"] = Radius(border.CornerRadius) };
                    if (border.BorderThickness.Top == 0) { rows["corners"] = Corners(border); }
                    output.Add(rows);
                    break;
                case Border border when border.Classes.Contains("layoutNodeFrame"):
                    // The frame's own outline: a descendant search would find a nested row's outline first.
                    Border outline = ((Panel)border.Child!).Children.OfType<Border>().Single(child => child.Classes.Contains("layoutNodeFrameOutline"));
                    if (border.Classes.Contains("lifted") || border.Classes.Contains("ancestor"))
                    {
                        output.Add(new()
                        {
                            ["kind"] = "open-frame",
                            ["bounds"] = Own(border),
                            ["border"] = outline.BorderThickness.Top,
                            ["radius"] = Radius(border.CornerRadius),
                            ["shadowed"] = HasDrop(border.BoxShadow),
                        });
                    }
                    break;
                case Button button when button.Classes.Contains("layoutNodeRow"):
                    output.Add(new()
                    {
                        ["kind"] = "row",
                        ["bounds"] = Own(button),
                        ["radius"] = Radius(button.CornerRadius),
                        ["dimmed"] = button.Classes.Contains("dimmed"),
                        ["separator"] = button.GetVisualAncestors().OfType<Border>().First(border => border.Classes.Contains("layoutNodeFrame")).BorderThickness.Top,
                    });
                    break;
                case Border border when border.Classes.Contains("layoutNodePill"):
                    output.Add(new() { ["kind"] = "pill", ["bounds"] = Own(border), ["radius"] = Radius(border.CornerRadius) });
                    return;
                case TextBlock block when block.Classes.Contains("layoutNodeName"):
                    Text("name", block);
                    return;
                case TextBlock block when block.Classes.Contains("layoutNodeLength"):
                    Text("length", block);
                    return;
                case TextBlock block when block.Classes.Contains("layoutNodeAddress"):
                    Text(block.GetVisualParent() is StackPanel parent && parent.Classes.Contains("layoutNodeRanges") ? "range"
                        : block.GetVisualParent() is StackPanel stack && stack.Children.OfType<TextBlock>().Any(child => child.Classes.Contains("layoutNodeLength")) ? "kib" : "address", block);
                    return;
                case TextBlock block when block.Classes.Contains("layoutNodeChevron"):
                    double[] box = Own(block);
                    output.Add(new()
                    {
                        ["kind"] = "chevron",
                        ["open"] = block.Classes.Contains("open"),
                        ["bounds"] = new[] { R(box[0] + (box[2] / 2) - 6), R(box[1] + (box[3] / 2) - 8), 12, 16 },
                    });
                    return;
                case Border border when border.Classes.Contains("layoutNodeBody"):
                    output.Add(new() { ["kind"] = "body", ["bounds"] = Own(border), ["topLine"] = VisibleTopLine(border) });
                    break;
                case TextBlock block when block.Classes.Contains("layoutNodeFactLabel"):
                    Text("fact-label", block);
                    return;
                case TextBlock block when block.Classes.Contains("layoutNodeFactValue"):
                    Text("fact-value", block);
                    return;
                case TextBlock { Name: "LayoutLegend" } legend:
                    Text("legend", legend);
                    return;
                case Border { Name: "LayoutProblemSummary" } summary:
                    var divider = (Border)summary.GetVisualAncestors().OfType<StackPanel>().First().GetVisualParent()!;
                    double[] at = Own(divider);
                    output.Add(new() { ["kind"] = "divider", ["bounds"] = new[] { at[0], at[1], at[2], divider.BorderThickness.Top } });
                    break;
                case TextBlock block:
                    if (!string.IsNullOrWhiteSpace(block.Text) || block.Inlines is { Count: > 0 })
                    {
                        Text(block.Name == "LayoutIssues" ? "problems" : "other-text", block);
                    }
                    return;
                default:
                    break;
            }
            foreach (Visual child in visual.GetVisualChildren().OrderBy(child => child is Border border && border.Classes.Contains("layoutNodeFrameOutline"))) { Visit(child); }
        }
        void Bar(OutputLayoutBar bar)
        {
            output.Add(new() { ["kind"] = "bar", ["bounds"] = Own(bar) });
            foreach (Button button in bar.Children.OfType<Button>())
            {
                var node = (OutputLayoutNodeViewModel)button.DataContext!;
                var content = (Border)button.Content!;
                TextBlock label = button.GetVisualDescendants().OfType<TextBlock>().First(block => block.Classes.Contains("layoutNodeBarLabel"));
                bool shown = label.Opacity > 0 && !string.IsNullOrEmpty(label.Text);
                Border ring = button.GetVisualDescendants().OfType<Border>().First(border => border.Name == "NodeSelectionRing");
                Border outline = button.GetVisualDescendants().OfType<Border>().First(border => border.Name == "NodeOutline");
                var item = new Dictionary<string, object?>
                {
                    ["kind"] = "part",
                    ["text"] = shown ? label.Text : string.Empty,
                    ["hatch"] = node.IsHatched,
                    ["dimmed"] = button.Classes.Contains("dimmed"),
                    ["bounds"] = Own(button),
                    ["border"] = Math.Max(ring.BorderThickness.Top, outline.BorderThickness.Top),
                    ["radius"] = Radius(content.CornerRadius),
                    ["separator"] = content.BorderThickness.Right,
                    ["shadowed"] = button.GetVisualDescendants().OfType<Border>().Any(border => HasDrop(border.BoxShadow)),
                };
                if (node.IsHatched)
                {
                    // Only a repeating gradient rasterizes like the mock's; any other brush stays unmeasured.
                    LinearGradientBrush? brush = button.GetVisualDescendants().OfType<Border>().Select(border => border.OpacityMask)
                        .OfType<LinearGradientBrush>().FirstOrDefault(gradient => gradient.SpreadMethod == GradientSpreadMethod.Repeat);
                    Vector? axis = brush is null ? null : brush.EndPoint.Point - brush.StartPoint.Point;
                    item["hatchFill"] = brush is null ? null : "repeating-gradient";
                    item["hatchAngle"] = axis is { } to ? R(Math.Atan2(to.X, -to.Y) * 180 / Math.PI) : null;
                    item["hatchPeriod"] = axis?.Length is { } period ? R(period) : null;
                    item["hatchLine"] = brush is not null && axis is { } line ? R(brush.GradientStops[1].Offset * line.Length) : null;
                }
                if (shown) { item["weight"] = (int)label.FontWeight; }
                output.Add(item);
            }
        }
    }

    /// <summary>Whether a top border is a line the eye can find on its own surface.</summary>
    private static bool VisibleTopLine(Border border)
    {
        if (border.BorderThickness.Top <= 0 || border.BorderBrush is not ISolidColorBrush line || line.Color.A == 0) { return false; }
        Color under = border.Background is ISolidColorBrush fill ? fill.Color : default;
        return Math.Abs(line.Color.R - under.R) > 12 || Math.Abs(line.Color.G - under.G) > 12 || Math.Abs(line.Color.B - under.B) > 12;
    }

    /// <summary>The corners a borderless list shows: a row with its own surface paints over the list's radius.</summary>
    private static double[] Corners(Border list)
    {
        Border[] frames = [.. ((StackPanel)list.Child!).Children.OfType<Border>()];
        CornerRadius Shown(Border frame)
        {
            Button row = ((StackPanel)((Panel)frame.Child!).Children[0]).Children.OfType<Button>().First();
            return row.Classes.Contains("open") ? list.CornerRadius : row.CornerRadius;
        }
        return [Shown(frames[0]).TopLeft, Shown(frames[^1]).BottomLeft];
    }

    private static double Ring(TemplatedControl control)
    {
        double width = control.BorderThickness.Top;
        foreach (Border border in control.GetVisualDescendants().OfType<Border>().Where(border => border.IsVisible))
        {
            width = Math.Max(width, border.BorderThickness.Top);
            for (int i = 0; i < border.BoxShadow.Count; i++)
            {
                BoxShadow shadow = border.BoxShadow[i];
                if (shadow is { OffsetX: 0, OffsetY: 0, Blur: 0 } && shadow.Spread > 0) { width = Math.Max(width, shadow.Spread); }
            }
        }
        return width;
    }

    private static double[] Radius(CornerRadius radius)
    {
        return [radius.TopLeft, radius.TopRight, radius.BottomRight, radius.BottomLeft];
    }

    private static double R(double value)
    {
        return Math.Round(value, 1);
    }

    private static void Save(Bitmap frame, Window window, OutputLayoutPanel panel, string path)
    {
        Rect bounds = new Rect(panel.Bounds.Size).TransformToAABB(panel.TransformToVisual(window)!.Value);
        double scale = window.RenderScaling;
        var crop = new PixelRect((int)Math.Floor(bounds.X * scale), (int)Math.Floor(bounds.Y * scale),
            (int)Math.Ceiling(bounds.Width * scale), (int)Math.Ceiling(bounds.Height * scale));
        using var image = new WriteableBitmap(crop.Size, frame.Dpi, frame.Format, frame.AlphaFormat);
        using (Avalonia.Platform.ILockedFramebuffer pixels = image.Lock())
        {
            frame.CopyPixels(crop, pixels.Address, pixels.RowBytes * pixels.Size.Height, pixels.RowBytes);
        }
        image.SavePng(path);
    }
}
