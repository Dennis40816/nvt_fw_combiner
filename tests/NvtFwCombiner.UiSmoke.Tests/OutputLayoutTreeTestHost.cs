using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;

namespace NvtFwCombiner.UiSmoke.Tests;

internal sealed class OutputLayoutTreeTestHost : IDisposable
{
    internal OutputLayoutTreeTestHost(bool dark = false, bool chinese = false,
        IReadOnlyList<MemoryLayoutNode>? nodes = null,
        IReadOnlyDictionary<string, IReadOnlyList<MemoryRegionFact>>? problems = null, int width = 520)
    {
        Text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        Tree = new OutputLayoutRowList { Nodes = Models(nodes ?? Example(), Text, problems) };
        var heading = new Grid { ColumnDefinitions = new("*,Auto") };
        heading.Children.Add(new TextBlock { Text = "Output layout", FontSize = 17 });
        var capacity = new TextBlock { Text = "0x80000 · 512 KiB", Classes = { "layoutNodeLength" } };
        Grid.SetColumn(capacity, 1); heading.Children.Add(capacity);
        var content = new StackPanel
        {
            Spacing = 12,
            Children = { heading,
            new TextBlock { Text = "NT51951 · 1 IC · 4 Mbit", Classes = { "layoutNodeAddress" } }, Tree }
        };
        var card = new Border
        {
            Padding = new Thickness(16),
            Margin = new Thickness(0, 0, 0, 24),
            VerticalAlignment = VerticalAlignment.Top,
            Child = content
        };
        OutputLayoutVisuals.Resource(card, Border.BackgroundProperty, "NfcMemoryPanelSurfaceBrush");
        OutputLayoutVisuals.Resource(card, Border.CornerRadiusProperty, "NfcSurfaceCornerRadius");
        Window = new Window
        {
            Width = width,
            Height = 1100,
            RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light,
            Content = new Border { Padding = new Thickness(44, 70, 44, 0), Child = card }
        };
        OutputLayoutVisuals.Resource(Window, TemplatedControl.BackgroundProperty, "NfcAppBackgroundBrush");
        Window.Show(); Layout();
    }

    internal Window Window { get; }
    internal OutputLayoutRowList Tree { get; }
    internal ShellTextResources Text { get; }

    internal static IReadOnlyList<OutputLayoutNodeViewModel> Models(IReadOnlyList<MemoryLayoutNode> nodes,
        ShellTextResources text, IReadOnlyDictionary<string, IReadOnlyList<MemoryRegionFact>>? problems = null)
    {
        return OutputLayoutNodeViewModel.Create(nodes, text,
                node => node.File switch { MemoryArtifactKind.Dp => "DP", MemoryArtifactKind.Tp => "TP", MemoryArtifactKind.Ldc => "LDC", MemoryArtifactKind.DpAb or MemoryArtifactKind.DpReplacement or MemoryArtifactKind.TpA or MemoryArtifactKind.TpB or MemoryArtifactKind.TpBWork or MemoryArtifactKind.LdcReplacement or MemoryArtifactKind.Reference or MemoryArtifactKind.Other or null => node.Id, _ => throw new ArgumentOutOfRangeException(nameof(node)) },
                declaration => declaration.RegionId, problems);
    }

    internal T Find<T>(string id) where T : Control
    {
        return Assert.Single(Window.GetVisualDescendants().OfType<T>(),
        control => AutomationProperties.GetAutomationId(control) == id);
    }

    internal Button Row(string path)
    {
        return Find<Button>("OutputLayout.Row." + path);
    }

    internal Button Segment(string path)
    {
        return Find<Button>("OutputLayout.Segment." + path);
    }

    internal void Click(Control control)
    {
        Point point = control.TranslatePoint(default, Window)!.Value + new Vector(control.Bounds.Width / 2, control.Bounds.Height / 2);
        Window.MouseDown(point, MouseButton.Left); Window.MouseUp(point, MouseButton.Left); Layout();
    }
    internal void Press(Key key, PhysicalKey physical)
    {
        Window.KeyPress(key, RawInputModifiers.None, physical, null);
        Window.KeyRelease(key, RawInputModifiers.None, physical, null); Layout();
    }
    internal void Layout()
    {
        Dispatcher.UIThread.RunJobs(); Window.UpdateLayout();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick(); Dispatcher.UIThread.RunJobs();
    }
    public void Dispose()
    {
        Window.Close();
    }

    internal static MemoryLayoutNode Node(string id, MemoryLayoutNodeKind kind, long start, long end,
        MemoryArtifactKind? file = null, MemoryLayoutNode[]? children = null, string? name = null)
    {
        return new(id, kind, "flash", [ByteRange.FromStartEndExclusive(start, end)], file, null,
                kind == MemoryLayoutNodeKind.Region ? new FirmwareRegion(name ?? id, null, FirmwareRegionOwner.Dp,
                    FirmwareRegionKind.Data, ByteRange.FromStartEndExclusive(start, end), FirmwareWriteConstraint.ExplicitRange) : null,
                null, [], children);
    }

    // Pass droppedFileName for a rejected typed value only: the panel then shows a General source without it.
    internal static void AssertSameCoverage(OutputLayoutPublication expected, OutputLayoutPublication actual,
        string? droppedFileName = null)
    {
        OutputLayoutPanelModel before = Assert.IsType<OutputLayoutPanelModel>(expected.Panel);
        OutputLayoutPanelModel after = Assert.IsType<OutputLayoutPanelModel>(actual.Panel);
        Assert.Equal(before.Context.Notice, after.Context.Notice);
        Assert.Equal(before.Context.Pending?.Severity, after.Context.Pending?.Severity);
        Assert.Equal(expected.RangeLabel, actual.RangeLabel);
        Assert.Equal(before.Nodes.Select(node => (Shown(node.DisplayName), node.AddressText, node.HexLength, node.FillBrushKey)),
            after.Nodes.Select(node => (Shown(node.DisplayName), node.AddressText, node.HexLength, node.FillBrushKey)));
        Assert.Equal(before.Nodes.SelectMany(node => node.Facts).Select(fact => fact with { Value = Shown(fact.Value) }),
            after.Nodes.SelectMany(node => node.Facts).Select(fact => fact with { Value = Shown(fact.Value) }));
        Assert.Equal(before.Nodes.SelectMany(node => node.Ranges), after.Nodes.SelectMany(node => node.Ranges));

        string Shown(string value)
        {
            return droppedFileName is null ? value : value.Replace(droppedFileName, string.Empty, StringComparison.Ordinal);
        }
    }

    internal static IReadOnlyList<MemoryLayoutNode> Example()
    {
        MemoryLayoutNode initial = Node("initial", MemoryLayoutNodeKind.Region, 0, 0xA000, name: "Initial Code", children:
        [Node("header", MemoryLayoutNodeKind.Region, 0, 0x1000, name: "DP Header"),
         Node("tables", MemoryLayoutNodeKind.Region, 0x1000, 0xA000, name: "Display tables")]);
        return [new("dp", MemoryLayoutNodeKind.Input, "flash",
            [ByteRange.FromStartEndExclusive(0, 0xA000), ByteRange.FromStartEndExclusive(0x37000, 0x41000), ByteRange.FromStartEndExclusive(0x5E000, 0x80000)],
            MemoryArtifactKind.Dp, null, null, null, [],
            [initial, Node("customer", MemoryLayoutNodeKind.Region, 0x37000, 0x38000, name: "Customer Info"),
             Node("dummy", MemoryLayoutNodeKind.Gap, 0x38000, 0x41000, MemoryArtifactKind.Dp),
             Node("osd", MemoryLayoutNodeKind.Region, 0x5E000, 0x77000, name: "OSD image data"),
             Node("tail", MemoryLayoutNodeKind.Gap, 0x77000, 0x80000, MemoryArtifactKind.Dp)]),
            Node("tp", MemoryLayoutNodeKind.Input, 0xA000, 0x37000, MemoryArtifactKind.Tp,
                [Node("tp-gap", MemoryLayoutNodeKind.Gap, 0xA000, 0xA11C),
                 Node("crc", MemoryLayoutNodeKind.Region, 0xA11C, 0xA120, name: "Header CRC"),
                 Node("tp-data", MemoryLayoutNodeKind.Region, 0xA120, 0x37000, name: "Touch firmware")]),
            Node("ldc", MemoryLayoutNodeKind.Input, 0x41000, 0x5E000, MemoryArtifactKind.Ldc)];
    }
}
