using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.TextFormatting;
using Avalonia.Reactive;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Hand-built display trees exercise shared bars, rows and interaction.</summary>
public sealed class OutputLayoutTreeTests
{
    /// <summary>The opened row leaves room for the shaped name above the address.</summary>
    [AvaloniaFact]
    public void OpenRowFitsTheFullHeightOfTheSourceName()
    {
        MemoryLayoutNode source = OutputLayoutTreeTestHost.Node("Source 1 · display.bin",
            MemoryLayoutNodeKind.Input, 0, 0x10000, MemoryArtifactKind.Other);
        using var host = new OutputLayoutTreeTestHost(nodes: [source]);
        host.Tree.OpenPath = [source.Id];
        host.Layout();

        Button row = host.Row("0");
        Assert.Contains("open", row.Classes);
        TextBlock name = Assert.Single(row.GetVisualDescendants().OfType<TextBlock>(),
            block => block.Classes.Contains("layoutNodeName"));
        TextLine line = Assert.Single(name.TextLayout.TextLines);
        double textHeight = line.TextRuns.OfType<ShapedTextRun>().Max(static run => run.Size.Height);
        Assert.InRange(textHeight, 1, line.Height);
    }

    /// <summary>Every node gets a bar segment; unassigned gaps have no row.</summary>
    [AvaloniaFact]
    public void EveryVisibleLevelHasOneBarAndRowsForAssignedNodes()
    {
        using var host = new OutputLayoutTreeTestHost();
        host.Tree.OpenPath = ["dp", "initial"]; host.Layout();
        foreach (OutputLayoutRowList list in host.Tree.GetVisualDescendants().OfType<OutputLayoutRowList>().Prepend(host.Tree))
        {
            OutputLayoutBar bar = Assert.Single(list.GetVisualChildren().SelectMany(Descendants).OfType<OutputLayoutBar>(), bar => bar.GetVisualAncestors().OfType<OutputLayoutRowList>().First() == list);
            Assert.Equal(list.Nodes.Count, bar.Children.Count);
            Assert.Equal(list.Nodes.Count(node => !node.IsHatched), list.GetVisualDescendants().OfType<Button>().Count(button =>
                button.Classes.Contains("layoutNodeRow") && button.GetVisualAncestors().OfType<OutputLayoutRowList>().First() == list));
        }
        // Unnamed bytes are hatched in the bar and have no row, at any level.
        OutputLayoutNodeViewModel gap = Assert.IsType<OutputLayoutNodeViewModel>(host.Segment("0.2").DataContext);
        Assert.True(gap.IsHatched); Assert.Equal("Unnamed", gap.DisplayName);
        Assert.False(host.Segment("0.2").IsHitTestVisible);
        Assert.DoesNotContain(host.Tree.GetVisualDescendants().OfType<Button>(), button => AutomationProperties.GetAutomationId(button) == "OutputLayout.Row.0.2");
        Assert.Equal(3, host.Tree.GetVisualDescendants().OfType<OutputLayoutBar>().Count());
        static IEnumerable<Visual> Descendants(Visual visual)
        {
            return visual.GetVisualDescendants().Prepend(visual);
        }
    }

    /// <summary>The realized shared controls use the reference dimensions instead of application defaults.</summary>
    [AvaloniaFact]
    public void V11RowsAndBarsKeepTheirReferenceGeometryAndTypography()
    {
        using var host = new OutputLayoutTreeTestHost();
        Button row = host.Row("0");
        Assert.Equal(52, row.Bounds.Height);
        Assert.Equal(new Thickness(8, 0, 10, 0), row.Padding);
        TextBlock name = Assert.Single(row.GetVisualDescendants().OfType<TextBlock>(), text => text.Classes.Contains("layoutNodeName"));
        Assert.Equal(13, name.FontSize); Assert.Equal(17, name.LineHeight);
        Assert.Equal(FontWeight.SemiBold, name.FontWeight);
        TextBlock length = Assert.Single(row.GetVisualDescendants().OfType<TextBlock>(), text => text.Classes.Contains("layoutNodeLength"));
        TextBlock kib = (TextBlock)((StackPanel)length.GetVisualParent()!).Children[^1];
        Assert.Equal(length.Bounds.Right, kib.Bounds.Right);
        TextBlock barLabel = Assert.Single(host.Segment("0").GetVisualDescendants().OfType<TextBlock>());
        Assert.Equal(FontWeight.SemiBold, barLabel.FontWeight);
        Border pill = Assert.Single(row.GetVisualDescendants().OfType<Border>(), border => border.Classes.Contains("layoutNodePill"));
        Assert.Equal(new Size(3, 30), pill.Bounds.Size); Assert.Equal(new CornerRadius(2), pill.CornerRadius);
        Assert.Equal(36, host.Segment("0").Bounds.Height);
        host.Tree.OpenPath = ["dp"]; host.Layout();
        Assert.Equal(58, host.Row("0").Bounds.Height);
        Assert.Equal(new Thickness(12, 0, 14, 0), host.Row("0").Padding);
        Assert.Equal(28, host.Segment("0.0").Bounds.Height);
        Assert.Equal(new CornerRadius(7), host.Segment("0").CornerRadius);
        OutputLayoutBar top = host.Tree.GetVisualDescendants().OfType<OutputLayoutBar>().First();
        Assert.Equal(36, top.Bounds.Height);
        for (int i = 1; i < top.Children.Count; i++)
        {
            Assert.Equal(top.Children[i - 1].Bounds.Right, top.Children[i].Bounds.Left);
        }
        Button lifted = host.Segment("0");
        Assert.InRange(new Rect(lifted.Bounds.Size).TransformToAABB(lifted.TransformToVisual(top)!.Value).Height, 44.5, 45.5);
        Border body = host.Tree.GetVisualDescendants().OfType<Border>().First(border => border.Classes.Contains("layoutNodeBody"));
        Assert.Equal(new Thickness(12, 8, 8, 10), body.Padding);
        Border frame = Assert.Single(host.Tree.GetVisualDescendants().OfType<Border>(), border => border.Classes.Contains("lifted"));
        Assert.Equal(new Thickness(-4, 7), frame.Margin);
        Assert.Equal(new CornerRadius(10), frame.CornerRadius);
        Assert.Equal(BoxShadows.Parse("0 8 36.4 0 #380F172A"), frame.BoxShadow);
    }

    /// <summary>Segments are rectangles; only a bar's two outer ends are rounded, at both levels.</summary>
    [AvaloniaFact]
    public void SegmentsRoundOnlyTheOuterCornersOfTheirBar()
    {
        using var host = new OutputLayoutTreeTestHost();
        Assert.Equal([new CornerRadius(6, 0, 0, 6), default, new CornerRadius(0, 6, 6, 0)], Radii(string.Empty, 3));
        host.Tree.OpenPath = ["dp"]; host.Layout();
        Assert.Equal([new CornerRadius(6, 0, 0, 6), default, default, default, new CornerRadius(0, 6, 6, 0)], Radii("0.", 5));
        CornerRadius[] Radii(string prefix, int count)
        {
            return [.. Enumerable.Range(0, count).Select(i => host.Segment($"{prefix}{i}").CornerRadius)];
        }
    }

    /// <summary>The selected segment at each level carries a ring in the panel colour: white in light, the panel in dark.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SelectedSegmentsCarryAPanelColouredRingAtBothLevels(bool dark)
    {
        using var host = new OutputLayoutTreeTestHost(dark);
        host.Tree.OpenPath = ["dp", "initial"]; host.Layout();
        Assert.True(host.Window.TryFindResource("NfcMemoryPanelSurfaceBrush", host.Window.ActualThemeVariant, out object? panel));
        foreach (string path in new[] { "0", "0.0" })
        {
            Border outline = Assert.Single(host.Segment(path).GetVisualDescendants().OfType<Border>(), border => border.Name == "NodeSelectionRing");
            Assert.Equal(new Thickness(2), outline.BorderThickness);
            Assert.Equal(((ISolidColorBrush)panel!).Color, Assert.IsType<ISolidColorBrush>(outline.BorderBrush, exactMatch: false).Color);
        }
    }

    /// <summary>Discontiguous input geometry still produces one child bar.</summary>
    [AvaloniaFact]
    public void TwoRangeFileWithGapFirstKeepsSolidNamedRootAndOneChildBar()
    {
        MemoryLayoutNode[] children = [ OutputLayoutTreeTestHost.Node("gap", MemoryLayoutNodeKind.Gap, 0, 100),
            OutputLayoutTreeTestHost.Node("data", MemoryLayoutNodeKind.Region, 200, 300)];
        var root = new MemoryLayoutNode("root", MemoryLayoutNodeKind.Input, "flash",
            children.SelectMany(child => child.Ranges), MemoryArtifactKind.Dp, null, null, null, [], children);
        using var host = new OutputLayoutTreeTestHost(nodes: [root]);
        host.Click(host.Segment("0"));
        OutputLayoutNodeViewModel model = Assert.IsType<OutputLayoutNodeViewModel>(host.Segment("0").DataContext);
        Assert.False(model.IsHatched); Assert.Equal("DP", model.DisplayName);
        Assert.Equal("NfcMemoryDpFillBrush", model.FillBrushKey);
        Assert.Equal(2, host.Tree.GetVisualDescendants().OfType<OutputLayoutBar>().Count());
        Assert.DoesNotContain(host.Tree.GetVisualDescendants().OfType<Button>(), button => AutomationProperties.GetAutomationId(button) == "OutputLayout.Row.0.0");
    }

    /// <summary>Selected segments reserve label space within the card.</summary>
    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void SelectedTinySegmentFitsItsNameAndStaysInsideTheCard(int selected)
    {
        MemoryLayoutNode[] nodes = [.. Enumerable.Range(0, 3).Select(i => OutputLayoutTreeTestHost.Node($"node{i}",
            MemoryLayoutNodeKind.Region, i * 1000, (i * 1000) + (i == selected ? 1 : 999), name: "A small named region"))];
        using var host = new OutputLayoutTreeTestHost(nodes: nodes);
        host.Tree.OpenPath = [$"node{selected}"]; host.Layout();
        OutputLayoutBar bar = Assert.Single(host.Tree.GetVisualDescendants().OfType<OutputLayoutBar>());
        Button segment = host.Segment(selected.ToString(System.Globalization.CultureInfo.InvariantCulture));
        TextBlock label = Assert.Single(segment.GetVisualDescendants().OfType<TextBlock>());
        label.Measure(Size.Infinity);
        Assert.True(segment.Bounds.Width >= label.DesiredSize.Width + 17);
        Assert.All(bar.Children, child => { Assert.True(child.Bounds.Left >= 0); Assert.True(child.Bounds.Right <= bar.Bounds.Width + 0.01); });
    }

    /// <summary>Stable ids survive republishing and only the deepest row lifts.</summary>
    [AvaloniaFact]
    public void PathRoundTripsAcrossRepublishAndOnlyInnermostFrameLifts()
    {
        using var host = new OutputLayoutTreeTestHost();
        var observed = new List<IReadOnlyList<string>>();
        using IDisposable subscription = host.Tree.GetObservable(OutputLayoutRowList.OpenPathProperty).Subscribe(new AnonymousObserver<IReadOnlyList<string>>(observed.Add));
        host.Click(host.Row("0"));
        double parent = host.Row("0").TranslatePoint(default, host.Window)!.Value.X + host.Row("0").Padding.Left;
        host.Click(host.Segment("0.0"));
        Assert.Equal(["dp", "initial"], host.Tree.OpenPath);
        Assert.Equal(new CornerRadius(10, 10, 0, 0), host.Row("0.0").CornerRadius);
        Assert.Equal(parent, host.Row("0").TranslatePoint(default, host.Window)!.Value.X + host.Row("0").Padding.Left);
        Border lifted = Assert.Single(host.Tree.GetVisualDescendants().OfType<Border>(), border => border.Classes.Contains("lifted"));
        Assert.Equal("initial", ((OutputLayoutNodeViewModel)lifted.DataContext!).Id);
        host.Tree.Nodes = OutputLayoutTreeTestHost.Models(OutputLayoutTreeTestHost.Example(), host.Text); host.Layout();
        Assert.Equal(["dp", "initial"], host.Tree.OpenPath);
        Assert.Contains(observed, path => path.SequenceEqual(["dp", "initial"]));
        host.Click(host.Row("0.0"));
        Assert.Equal(["dp"], host.Tree.OpenPath);
    }

    /// <summary>Keyboard navigation follows the depth-first visible row order.</summary>
    [AvaloniaFact]
    public void KeyboardMovesThroughAllVisibleRowsAndEnterSpaceToggle()
    {
        using var host = new OutputLayoutTreeTestHost();
        host.Tree.OpenPath = ["dp"]; host.Layout();
        _ = host.Row("0").Focus(NavigationMethod.Directional);
        host.Layout();
        Border focus = Assert.Single(host.Row("0").GetVisualDescendants().OfType<Border>(), border => border.Name == "NodeOutline");
        Assert.NotNull(focus.BorderBrush);
        Assert.True(focus.BorderThickness.Top > 0);
        foreach (string path in new[] { "0.0", "0.1", "0.3", "1", "2" })
        {
            host.Press(Key.Down, PhysicalKey.ArrowDown); Assert.True(host.Row(path).IsFocused, path);
        }
        host.Press(Key.Up, PhysicalKey.ArrowUp); Assert.True(host.Row("1").IsFocused);
        host.Press(Key.Enter, PhysicalKey.Enter); Assert.Equal(["tp"], host.Tree.OpenPath);
        host.Press(Key.Space, PhysicalKey.Space); Assert.Empty(host.Tree.OpenPath);
    }

    /// <summary>Shared names, technical font features and errors reach both views.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ProblemsAccessibilityLocalizationAndHexUseSharedPresentation(bool chinese)
    {
        using var host = new OutputLayoutTreeTestHost(chinese: chinese,
            problems: new Dictionary<string, IReadOnlyList<MemoryRegionFact>> { ["customer"] = [new("Overlap", "0x80000")] });
        host.Tree.OpenPath = ["dp", "customer"]; host.Layout();
        Assert.Contains("problem", host.Row("0.1").Classes); Assert.Contains("problem", host.Segment("0.1").Classes);
        Assert.Equal(chinese ? "未命名" : "Unnamed", ((OutputLayoutNodeViewModel)host.Segment("0.2").DataContext!).DisplayName);
        var model = (OutputLayoutNodeViewModel)host.Row("0.1").DataContext!;
        Assert.Equal(model.AccessibleName, AutomationProperties.GetName(host.Row("0.1")));
        Assert.Equal(model.AccessibleName, AutomationProperties.GetName(host.Segment("0.1")));
        foreach (TextBlock text in host.Tree.GetVisualDescendants().OfType<TextBlock>())
        {
            Assert.DoesNotContain("0×", text.Text ?? string.Empty);
            Assert.Equal(FontFeatureCollection.Parse("-calt,-liga"), text.FontFeatures);
        }
    }

    /// <summary>Warning and conflict badges remain visible without opening a leaf.</summary>
    [AvaloniaFact]
    public void WarningsAndConflictsHaveVisibleBadgesOnRows()
    {
        using var host = new OutputLayoutTreeTestHost();
        var problems = new Dictionary<string, MemoryLayoutNodeProblems>();
        foreach (OutputLayoutNodeViewModel root in host.Tree.Nodes)
        {
            foreach (OutputLayoutNodeViewModel node in root.Children.SelectMany(child => child.Children.Prepend(child)).Prepend(root))
            {
                problems[node.Id] = new(node.Id == "tp" ? MemoryDiagnosticSeverity.Warning :
                    node.Id == "customer" ? MemoryDiagnosticSeverity.Error : MemoryDiagnosticSeverity.None, []);
            }
        }
        foreach (OutputLayoutNodeViewModel root in host.Tree.Nodes) { root.ApplyProblems(problems, host.Text); }
        host.Tree.OpenPath = ["dp"]; host.Layout();
        Assert.Contains(host.Row("1").GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Warning" && text.IsEffectivelyVisible);
        Assert.Contains(host.Row("0.1").GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Conflict" && text.IsEffectivelyVisible);
        Assert.Contains("problem", host.Row("0").Classes);
        Assert.Contains("problem", host.Segment("0").Classes);
    }

    /// <summary>Leaf selection dims only the fills of other rows and segments, including unnamed gaps.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void LeafSelectionDimsUnnamedSiblingsAndOtherFiles(bool dark)
    {
        using var host = new OutputLayoutTreeTestHost(dark, nodes: [.. OutputLayoutTreeTestHost.Example(),
            OutputLayoutTreeTestHost.Node("unassigned", MemoryLayoutNodeKind.Gap, 0x80000, 0x81000)]);
        host.Tree.OpenPath = ["dp", "customer"]; host.Layout();
        foreach (string path in new[] { "0.3", "1", "2" })
        {
            Assert.Contains("dimmed", host.Row(path).Classes);
            Assert.Equal(0.42, Fill(host.Row(path)).Opacity, 3);
            Assert.Contains("dimmed", host.Segment(path).Classes);
            Assert.False(Mask(path).IsVisible);
            Assert.Equal(0.42, Fill(host.Segment(path)).Opacity, 3);
        }
        foreach (string path in new[] { "0.2", "0.4", "3" })
        {
            Assert.True(((OutputLayoutNodeViewModel)host.Segment(path).DataContext!).IsHatched);
            Assert.True(Mask(path).IsVisible);
            Assert.Equal(0.58, Mask(path).Opacity);
        }
        Assert.DoesNotContain("dimmed", host.Row("0").Classes);
        Assert.DoesNotContain("dimmed", host.Row("0.1").Classes);
        Assert.Equal(1, Fill(host.Row("0")).Opacity);
        Assert.Equal(1, Fill(host.Row("0.1")).Opacity);
        Assert.Equal(host.Tree.Nodes[0].FillBrushKey, ((OutputLayoutNodeViewModel)host.Segment("0.2").DataContext!).FillBrushKey);
        static Border Fill(Button button)
        {
            return Assert.Single(button.GetVisualDescendants().OfType<Border>(), border => border.Classes.Contains("layoutNodePaint"));
        }

        Border Mask(string path)
        {
            return Assert.Single(host.Segment(path).GetVisualDescendants().OfType<Border>(), border => border.Classes.Contains("layoutNodeMask"));
        }
    }

    /// <summary>Expanding a region keeps the other clickable rows readable through all painted layers.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnselectedRowTextKeepsContrastAfterExpansion(bool dark)
    {
        using var host = new OutputLayoutTreeTestHost(dark);
        host.Tree.OpenPath = ["dp", "customer"];
        host.Layout();
        Button row = host.Row("1");
        Color background = Assert.IsType<ISolidColorBrush>(row.Background, exactMatch: false).Color;
        TextBlock[] labels = [.. row.GetVisualDescendants().OfType<TextBlock>()];
        Assert.Equal(2, labels.Count(label => label.Classes.Contains("layoutNodeAddress")));
        // A solid patch of the text brush passes through the same overlays without glyph antialiasing.
        foreach (TextBlock label in labels) { label.Background = label.Foreground; }
        host.Layout();
        foreach (TextBlock label in labels)
        {
            Point center = label.TranslatePoint(new Rect(label.Bounds.Size).Center, host.Window)!.Value;
            Color painted = IssueListRenderTests.ReadPixel(host.Window, center);
            XamlControlStyleContractTests.AssertContrast(painted, background, 4.5, $"{row.ActualThemeVariant} {label.Text}");
        }
    }

    /// <summary>Compact sizes distinguish exact values, rounded KiB and bytes.</summary>
    [Theory]
    [InlineData(256, "256 B")]
    [InlineData(4096, "4 KiB")]
    [InlineData(42764, "≈ 41.8 KiB")]
    public void CompactSizesMatchTheLayoutDesign(long bytes, string expected)
    {
        Assert.Equal(expected, OutputLayoutPanelText.KiB(bytes));
    }

    /// <summary>Unselected tiny labels disappear; an unassigned gap is neither focusable nor clickable.</summary>
    [AvaloniaFact]
    public void TinyLabelsHideAndUnassignedGapsStayNonInteractive()
    {
        using var host = new OutputLayoutTreeTestHost(nodes:
            [OutputLayoutTreeTestHost.Node("small", MemoryLayoutNodeKind.Region, 0, 1, name: "Named content"),
             OutputLayoutTreeTestHost.Node("gap", MemoryLayoutNodeKind.Gap, 1, 10000)]);
        TextBlock label = Assert.Single(host.Segment("0").GetVisualDescendants().OfType<TextBlock>());
        Assert.Equal(0, label.Opacity);
        host.Click(host.Segment("1"));
        Assert.Empty(host.Tree.OpenPath);
        Assert.False(host.Segment("1").Focusable);
        Assert.False(host.Segment("1").IsHitTestVisible);
        Assert.DoesNotContain(host.Tree.GetVisualDescendants().OfType<Button>(), button => AutomationProperties.GetAutomationId(button) == "OutputLayout.Row.1");
    }

    /// <summary>Leaving the tree keeps the clicked path; Escape closes one level and then bubbles.</summary>
    [AvaloniaFact]
    public void EscapeCollapsesOneLevelWhileTabAndPointerExitPreserveThePath()
    {
        using var host = new OutputLayoutTreeTestHost();
        host.Click(host.Row("0")); host.Click(host.Row("0.0"));
        host.Press(Key.Tab, PhysicalKey.Tab);
        host.Window.MouseMove(new Point(1, 1), RawInputModifiers.None); host.Layout();
        Assert.Equal(["dp", "initial"], host.Tree.OpenPath);
        var first = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape };
        host.Row("0.0").RaiseEvent(first); host.Layout();
        Assert.True(first.Handled);
        Assert.Equal(["dp"], host.Tree.OpenPath);
        Assert.True(host.Row("0.0").IsFocused);
        host.Press(Key.Escape, PhysicalKey.Escape);
        Assert.Empty(host.Tree.OpenPath);
        Assert.True(host.Row("0").IsFocused);
        var last = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape };
        host.Row("0").RaiseEvent(last);
        Assert.False(last.Handled);
    }

    /// <summary>Removed file identities cannot regain an old disclosure when they return.</summary>
    [AvaloniaFact]
    public void RemovingAnIdentityDropsItsPathAndFocus()
    {
        using var host = new OutputLayoutTreeTestHost();
        host.Click(host.Row("0"));
        Button removed = host.Row("0");
        Assert.True(removed.Focus());
        host.Tree.Nodes = OutputLayoutTreeTestHost.Models([OutputLayoutTreeTestHost.Example()[1]], host.Text); host.Layout();
        Assert.False(removed.IsFocused);
        Assert.Empty(host.Tree.OpenPath);
        host.Tree.Nodes = OutputLayoutTreeTestHost.Models(OutputLayoutTreeTestHost.Example(), host.Text); host.Layout();
        Assert.Empty(host.Tree.OpenPath);
    }

    /// <summary>Providers report programmatic, pointer and keyboard changes, without duplicate notifications.</summary>
    [AvaloniaFact]
    public void DisclosurePeersReportOnlyActualTransitionsAndSwitchTheActiveRow()
    {
        using var host = new OutputLayoutTreeTestHost();
        AutomationPeer peer = ControlAutomationPeer.CreatePeerForElement(host.Row("0"));
        IExpandCollapseProvider first = peer.GetProvider<IExpandCollapseProvider>()!;
        IExpandCollapseProvider second = ControlAutomationPeer.CreatePeerForElement(host.Row("1")).GetProvider<IExpandCollapseProvider>()!;
        var changes = new List<ExpandCollapseState>();
        peer.PropertyChanged += (_, args) =>
        {
            if (args.Property == ExpandCollapsePatternIdentifiers.ExpandCollapseStateProperty)
            { changes.Add((ExpandCollapseState)args.NewValue!); }
        };
        Assert.NotNull(peer.GetProvider<IInvokeProvider>());
        Assert.False(first.ShowsMenu);
        first.Collapse(); Assert.Empty(changes);
        first.Expand(); first.Expand(); host.Layout();
        Assert.Equal([ExpandCollapseState.Expanded], changes);
        IExpandCollapseProvider late = ControlAutomationPeer.CreatePeerForElement(host.Row("0")).GetProvider<IExpandCollapseProvider>()!;
        Assert.Equal(ExpandCollapseState.Expanded, late.ExpandCollapseState);
        var switched = new List<ExpandCollapseState>();
        AutomationPeer beforeSwitch = ControlAutomationPeer.CreatePeerForElement(host.Row("0"));
        beforeSwitch.PropertyChanged += (_, args) =>
        {
            if (args.Property == ExpandCollapsePatternIdentifiers.ExpandCollapseStateProperty)
            { switched.Add((ExpandCollapseState)args.NewValue!); }
        };
        second.Expand(); host.Layout();
        Assert.Equal([ExpandCollapseState.Collapsed], switched);
        Assert.Equal(ExpandCollapseState.Collapsed, first.ExpandCollapseState);
        Assert.Equal(ExpandCollapseState.Expanded, second.ExpandCollapseState);
        first.Collapse(); Assert.Equal(["tp"], host.Tree.OpenPath);
        var current = new List<ExpandCollapseState>();
        AutomationPeer active = ControlAutomationPeer.CreatePeerForElement(host.Row("1"));
        active.PropertyChanged += (_, args) =>
        {
            if (args.Property == ExpandCollapsePatternIdentifiers.ExpandCollapseStateProperty)
            { current.Add((ExpandCollapseState)args.NewValue!); }
        };
        host.Press(Key.Space, PhysicalKey.Space);
        Assert.Equal([ExpandCollapseState.Collapsed], current);
        Assert.Empty(host.Tree.OpenPath);
        host.Click(host.Row("0"));
        Assert.Equal(ExpandCollapseState.Expanded,
            ControlAutomationPeer.CreatePeerForElement(host.Row("0")).GetProvider<IExpandCollapseProvider>()!.ExpandCollapseState);
    }

    /// <summary>Long names wrap within their column without hiding warnings or shifting sibling columns.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void NarrowRowsKeepNamesBadgesAndSizeColumnsSeparate(bool dark)
    {
        using var host = new OutputLayoutTreeTestHost(dark, nodes:
            [OutputLayoutTreeTestHost.Node("long", MemoryLayoutNodeKind.Region, 0, 100, name: new string('W', 180)),
             OutputLayoutTreeTestHost.Node("short", MemoryLayoutNodeKind.Region, 100, 300, name: "Short")],
            problems: new Dictionary<string, IReadOnlyList<MemoryRegionFact>> { ["long"] = [new("Overlap", "0x00010")] }, width: 480);
        Grid first = Assert.IsType<Grid>(host.Row("0").Content);
        Grid second = Assert.IsType<Grid>(host.Row("1").Content);
        TextBlock name = Assert.Single(first.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == new string('W', 180));
        TextBlock badge = Assert.Single(first.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Conflict");
        Assert.True(name.Bounds.Height > 0);
        Assert.True(badge.IsEffectivelyVisible);
        Assert.True(name.TranslatePoint(default, host.Window)!.Value.X + name.Bounds.Width <= badge.TranslatePoint(default, host.Window)!.Value.X);
        Assert.Equal(first.Children[1].TranslatePoint(default, host.Window)!.Value.X,
            second.Children[1].TranslatePoint(default, host.Window)!.Value.X);
        Assert.Equal(first.Children[2].TranslatePoint(default, host.Window)!.Value.X + first.Children[2].Bounds.Width,
            second.Children[2].TranslatePoint(default, host.Window)!.Value.X + second.Children[2].Bounds.Width);
    }

    /// <summary>A detached tree measures the latest publication on reattachment.</summary>
    [AvaloniaFact]
    public void DetachedReplacementMeasuresOnlyTheCurrentLabels()
    {
        using var host = new OutputLayoutTreeTestHost();
        Border parent = Assert.IsType<Border>(host.Window.Content);
        Control card = parent.Child!;
        double width = host.Tree.Bounds.Width;
        parent.Child = null; host.Layout();
        host.Tree.Nodes = OutputLayoutTreeTestHost.Models(
            [OutputLayoutTreeTestHost.Node("replacement", MemoryLayoutNodeKind.Region, 0, 100, name: "Current replacement label")], host.Text);
        parent.Child = card; host.Layout();
        TextBlock label = Assert.Single(host.Row("0").GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Current replacement label");
        Assert.Equal(width, host.Tree.Bounds.Width);
        Assert.True(label.Bounds.Width > 0 && label.Bounds.Height > 0);
        Assert.True(label.TranslatePoint(default, host.Row("0"))!.Value.X + label.Bounds.Width <= host.Row("0").Bounds.Width);
        Assert.DoesNotContain(host.Tree.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "DP");
    }

    /// <summary>An empty publication draws no stale rows or segments.</summary>
    [AvaloniaFact]
    public void EmptyPublicationClearsTheTreeGeometry()
    {
        using var host = new OutputLayoutTreeTestHost();
        host.Tree.OpenPath = ["dp"]; host.Layout();
        host.Tree.Nodes = []; host.Layout();
        Assert.Empty(host.Tree.OpenPath);
        Assert.Empty(Assert.Single(host.Tree.GetVisualDescendants().OfType<OutputLayoutBar>()).Children);
        Assert.DoesNotContain(host.Tree.GetVisualDescendants().OfType<Button>(), button => button.Classes.Contains("layoutNodeRow"));
    }

    private static readonly string[] DpOpenPath = ["dp"];

    /// <summary>Touch uses the same row toggle as pointer and keyboard activation.</summary>
    [AvaloniaFact]
    public void TouchContactTogglesThePublishedRow()
    {
        using var host = new OutputLayoutTreeTestHost();
        using var pointer = new Pointer(42, PointerType.Touch, true);
        for (int i = 0; i < 2; i++)
        {
            Button row = host.Row("0");
            Point point = row.TranslatePoint(default, host.Window)!.Value + new Vector(row.Bounds.Width / 2, row.Bounds.Height / 2);
            row.RaiseEvent(new PointerPressedEventArgs(row, pointer, host.Window, point, 0,
                new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed), KeyModifiers.None, 1));
            row.RaiseEvent(new PointerReleasedEventArgs(row, pointer, host.Window, point, 1,
                new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased), KeyModifiers.None, MouseButton.Left));
            host.Layout();
            Assert.Equal(i == 0 ? DpOpenPath : [], host.Tree.OpenPath);
        }
    }

    /// <summary>Shared-input content remains passive, localizable and absent for empty or generic hints.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SharedInputHintPublishesOnlySuppliedTextWithoutChangingHostVisibility(bool chinese)
    {
        using var host = new OutputLayoutTreeTestHost(chinese: chinese, nodes: []);
        var hint = new SharedInputHintRow { Labels = host.Text };
        var banks = new OutputLayoutBankSwitch();
        host.Window.Content = new StackPanel { Children = { hint, banks } }; host.Layout();
        var visibility = new CheckBox { IsChecked = false };
        using IDisposable hintBinding = hint.Bind(Visual.IsVisibleProperty,
            new Binding(nameof(CheckBox.IsChecked)) { Source = visibility, Mode = BindingMode.TwoWay });
        using IDisposable bankBinding = banks.Bind(Visual.IsVisibleProperty,
            new Binding(nameof(CheckBox.IsChecked)) { Source = visibility, Mode = BindingMode.TwoWay });
        hint.Hint = "NF / Normal: shared inputs, separate target ranges.";
        banks.CanSwitchBanks = true; host.Layout();
        Assert.False(hint.IsVisible); Assert.False(banks.IsVisible); Assert.False(visibility.IsChecked);
        visibility.IsChecked = true; host.Layout();
        TextBlock row = Assert.IsType<TextBlock>(hint.Content);
        Assert.True(row.IsEffectivelyVisible);
        Assert.Equal(hint.Hint, row.Text);
        Assert.Contains(hint.Hint, AutomationProperties.GetName(hint), StringComparison.Ordinal);
        Assert.False(hint.Focusable); Assert.Null(ToolTip.GetTip(hint));
        foreach (string? empty in new[] { null, "", "  ", host.Text.MemoryFocusHint })
        {
            hint.Hint = empty; banks.CanSwitchBanks = false; host.Layout();
            Assert.True(visibility.IsChecked); Assert.True(hint.IsVisible); Assert.True(banks.IsVisible);
            Assert.False(row.IsEffectivelyVisible);
            Assert.Equal(0, hint.DesiredSize.Height);
            Assert.True(string.IsNullOrEmpty(AutomationProperties.GetName(hint)));
        }
        hint.Hint = host.Text.MemoryFocusHint;
        hint.Labels = ShellTextResources.For(chinese ? ShellLanguage.English : ShellLanguage.ChineseTraditional); host.Layout();
        Assert.False(row.IsEffectivelyVisible);
        hint.IsVisible = false; banks.IsVisible = false;
        hint.Hint = "Shared replacement"; banks.CanSwitchBanks = true; host.Layout();
        Assert.False(hint.IsVisible); Assert.False(banks.IsVisible);
    }

    /// <summary>Bars compress physical discontinuities but retain each exact published range in the disclosure.</summary>
    [AvaloniaFact]
    public void DisconnectedRangesKeepTheirLengthsAndExactEndpoints()
    {
        var root = new MemoryLayoutNode("input", MemoryLayoutNodeKind.Input, "flash",
            [new(0, 100), new(1500, 100)], MemoryArtifactKind.Dp, "input", null, null, []);
        using var host = new OutputLayoutTreeTestHost(nodes: [root,
            OutputLayoutTreeTestHost.Node("tp", MemoryLayoutNodeKind.Input, 1600, 2000, MemoryArtifactKind.Tp)]);
        OutputLayoutBar bar = Assert.Single(host.Tree.GetVisualDescendants().OfType<OutputLayoutBar>());
        Control first = bar.Children[0];
        Assert.Equal(Math.Round(1 + ((bar.Bounds.Width - 1) / 3)), first.Bounds.Width);
        host.Click(host.Row("0"));
        Assert.Equal([new Domain.Composition.ByteRange(0, 100), new(1500, 100)], root.Ranges);
        Assert.Contains(host.Tree.GetVisualDescendants().OfType<TextBlock>(), text => text.IsEffectivelyVisible && text.Text == "0x00000–0x00063");
        Assert.Contains(host.Tree.GetVisualDescendants().OfType<TextBlock>(), text => text.IsEffectivelyVisible && text.Text == "0x005DC–0x0063F");
    }

    /// <summary>Region names and source identities are separate facts in a leaf disclosure.</summary>
    [AvaloniaFact]
    public void NamedRegionsKeepTheirFileSourceAndExactLeafFacts()
    {
        using var host = new OutputLayoutTreeTestHost();
        host.Click(host.Row("0")); host.Click(host.Row("0.1"));
        OutputLayoutNodeViewModel customer = Assert.IsType<OutputLayoutNodeViewModel>(host.Row("0.1").DataContext);
        Assert.Equal("Customer Info", customer.DisplayName);
        Assert.Equal("0x37000–0x37FFF", customer.AddressText);
        Assert.Equal([new MemoryRegionFact("From", "DP"), new("Bytes", "4,096")], customer.Facts);
        Assert.Contains(host.Tree.GetVisualDescendants().OfType<TextBlock>(), text => text.IsEffectivelyVisible && text.Text == "4,096");
        Assert.DoesNotContain(customer.Facts, fact => fact.Label == "Path");
        OutputLayoutNodeViewModel tp = Assert.IsType<OutputLayoutNodeViewModel>(host.Row("1").DataContext);
        Assert.Equal("TP", tp.DisplayName);
        Assert.Contains(tp.Facts, fact => fact.Label == "From" && fact.Value == "TP");
    }

    /// <summary>Theme brush changes repaint selection without modifying any published range or row geometry.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ThemeUpdatesKeepSelectionAndPublishedRanges(bool dark)
    {
        using var host = new OutputLayoutTreeTestHost(dark);
        host.Window.MouseMove(host.Row("0").TranslatePoint(default, host.Window)!.Value + new Vector(20, 10), RawInputModifiers.None);
        host.Layout(); Assert.Empty(host.Tree.OpenPath);
        host.Click(host.Row("0"));
        Rect[] bounds = [.. host.Tree.GetVisualDescendants().OfType<OutputLayoutBar>().First().Children.Select(child => child.Bounds)];
        ByteRange[][] ranges = [.. host.Tree.Nodes.Select(node => node.Node.Ranges.ToArray())];
        host.Window.Resources["NfcMemoryDpFillBrush"] = Brushes.Magenta; host.Layout();
        Assert.Equal(["dp"], host.Tree.OpenPath);
        Assert.Equal(bounds, host.Tree.GetVisualDescendants().OfType<OutputLayoutBar>().First().Children.Select(child => child.Bounds));
        Assert.Equal(ranges.SelectMany(range => range), host.Tree.Nodes.SelectMany(node => node.Node.Ranges));
        Assert.Contains(host.Segment("0").GetVisualDescendants().OfType<Border>(), border =>
            border.Classes.Contains("layoutNodePaint") && border.Background is ISolidColorBrush brush && brush.Color == Colors.Magenta);
    }

    /// <summary>Unknown initialization never claims fill bytes; explicit initialization retains its actual byte.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnassignedSourcesClaimInitializationOnlyWhenKnown(bool chinese)
    {
        var text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        (bool IsInitialization, string? Value, _) = text.GetMemoryUnassignedSource(null);
        Assert.False(IsInitialization);
        Assert.DoesNotContain("0x", Value, StringComparison.Ordinal);
        (bool IsInitialization, string Value, string Detail) initialized = text.GetMemoryUnassignedSource(0xA5);
        Assert.True(initialized.IsInitialization);
        Assert.Equal("0xA5", initialized.Value);
    }

    /// <summary>Opt-in captures provide the six reference review states.</summary>
    [AvaloniaFact]
    public void CaptureSyntheticTreeInBothThemesWhenRequested()
    {
        string? directory = Environment.GetEnvironmentVariable("NFC_VISUAL_OUTPUT_DIR");
        if (string.IsNullOrWhiteSpace(directory)) { return; }
        _ = Directory.CreateDirectory(directory);
        foreach (bool dark in new[] { false, true })
        {
            using var host = new OutputLayoutTreeTestHost(dark);
            foreach ((string state, string[] path) in new (string, string[])[]
                { ("collapsed", []), ("root", ["dp"]), ("leaf", ["dp", "initial", "header"]) })
            {
                host.Tree.OpenPath = path; host.Layout();
                using WriteableBitmap? frame = host.Window.CaptureRenderedFrame(); Assert.NotNull(frame);
                frame.SavePng(Path.Combine(directory, $"layout-tree-{(dark ? "dark" : "light")}-{state}.png"));
            }
        }
    }
}
