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
    /// <summary>Every visible node gets a row and a segment, including gaps.</summary>
    [AvaloniaFact]
    public void EveryVisibleLevelHasOneBarAndOneRowPerNodeIncludingGaps()
    {
        using var host = new OutputLayoutTreeTestHost();
        host.Tree.OpenPath = ["dp", "initial"]; host.Layout();
        foreach (OutputLayoutRowList list in host.Tree.GetVisualDescendants().OfType<OutputLayoutRowList>().Prepend(host.Tree))
        {
            OutputLayoutBar bar = Assert.Single(list.GetVisualChildren().SelectMany(Descendants).OfType<OutputLayoutBar>(), bar => bar.GetVisualAncestors().OfType<OutputLayoutRowList>().First() == list);
            Assert.Equal(list.Nodes.Count, bar.Children.Count);
            Assert.Equal(list.Nodes.Count, list.GetVisualDescendants().OfType<Button>().Count(button =>
                button.Classes.Contains("layoutNodeRow") && button.GetVisualAncestors().OfType<OutputLayoutRowList>().First() == list));
        }
        Assert.Equal("Unnamed", host.Row("0.2").DataContext is OutputLayoutNodeViewModel gap ? gap.DisplayName : null);
        Assert.Equal(3, host.Tree.GetVisualDescendants().OfType<OutputLayoutBar>().Count());
        static IEnumerable<Visual> Descendants(Visual visual)
        {
            return visual.GetVisualDescendants().Prepend(visual);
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
        Assert.True(((OutputLayoutNodeViewModel)host.Row("0.0").DataContext!).IsHatched);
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
        Rect parent = host.Row("0").Bounds;
        host.Click(host.Segment("0.0"));
        Assert.Equal(["dp", "initial"], host.Tree.OpenPath);
        Assert.Equal(parent, host.Row("0").Bounds);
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
        foreach (string path in new[] { "0.0", "0.1", "0.2", "0.3", "0.4", "1", "2" })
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
            problems: new Dictionary<string, IReadOnlyList<MemoryRegionFact>> { ["dummy"] = [new("Overlap", "0x80000")] });
        host.Tree.OpenPath = ["dp", "dummy"]; host.Layout();
        Assert.Contains("problem", host.Row("0.2").Classes); Assert.Contains("problem", host.Segment("0.2").Classes);
        var model = (OutputLayoutNodeViewModel)host.Row("0.2").DataContext!;
        Assert.Equal(chinese ? "未命名" : "Unnamed", model.DisplayName);
        Assert.Equal(model.AccessibleName, AutomationProperties.GetName(host.Row("0.2")));
        Assert.Equal(model.AccessibleName, AutomationProperties.GetName(host.Segment("0.2")));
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
                    node.Id == "dummy" ? MemoryDiagnosticSeverity.Error : MemoryDiagnosticSeverity.None, []);
            }
        }
        foreach (OutputLayoutNodeViewModel root in host.Tree.Nodes) { root.ApplyProblems(problems, host.Text); }
        host.Tree.OpenPath = ["dp"]; host.Layout();
        Assert.Contains(host.Row("1").GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Warning" && text.IsEffectivelyVisible);
        Assert.Contains(host.Row("0.2").GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Conflict" && text.IsEffectivelyVisible);
        Assert.Contains("problem", host.Row("0").Classes);
        Assert.Contains("problem", host.Segment("0").Classes);
    }

    /// <summary>Leaf selection fades unnamed siblings, other files and both bars like the reference.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void LeafSelectionDimsUnnamedSiblingsAndOtherFiles(bool dark)
    {
        using var host = new OutputLayoutTreeTestHost(dark, nodes: [.. OutputLayoutTreeTestHost.Example(),
            OutputLayoutTreeTestHost.Node("unassigned", MemoryLayoutNodeKind.Gap, 0x80000, 0x81000)]);
        host.Tree.OpenPath = ["dp", "customer"]; host.Layout();
        Assert.False(((OutputLayoutNodeViewModel)host.Row("0.2").DataContext!).IsHatched);
        Assert.Equal("Unnamed", ((OutputLayoutNodeViewModel)host.Row("0.2").DataContext!).DisplayName);
        foreach (string path in new[] { "0.2", "0.4", "1", "2", "3" })
        {
            Assert.Contains("dimmed", host.Row(path).Classes);
            Assert.Equal(0.42, host.Row(path).GetVisualDescendants().OfType<Avalonia.Controls.Presenters.ContentPresenter>()
                .Single(presenter => presenter.Name == "PART_ContentPresenter").Opacity);
            Assert.Contains("dimmed", host.Segment(path).Classes);
            Border mask = Assert.Single(host.Segment(path).GetVisualDescendants().OfType<Border>(), border => border.Classes.Contains("layoutNodeMask"));
            Assert.True(mask.IsVisible);
            Assert.Equal(0.58, mask.Opacity);
        }
        Assert.DoesNotContain("dimmed", host.Row("0").Classes);
        Assert.DoesNotContain("dimmed", host.Row("0.1").Classes);
        Assert.Equal(host.Tree.Nodes[0].FillBrushKey, ((OutputLayoutNodeViewModel)host.Row("0.2").DataContext!).FillBrushKey);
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

    /// <summary>Unselected tiny labels disappear; selecting a gap still lifts and outlines it.</summary>
    [AvaloniaFact]
    public void TinyLabelsHideAndSelectedGapsLiftWithoutLosingTheirRing()
    {
        using var host = new OutputLayoutTreeTestHost(nodes:
            [OutputLayoutTreeTestHost.Node("small", MemoryLayoutNodeKind.Region, 0, 1, name: "Named content"),
             OutputLayoutTreeTestHost.Node("gap", MemoryLayoutNodeKind.Gap, 1, 10000)]);
        TextBlock label = Assert.Single(host.Segment("0").GetVisualDescendants().OfType<TextBlock>());
        Assert.Equal(0, label.Opacity);
        host.Click(host.Segment("1"));
        Assert.Contains("selected", host.Segment("1").Classes);
        Assert.True(host.Segment("1").Bounds.Height > host.Segment("0").Bounds.Height);
        Assert.Equal("Unassigned", ((OutputLayoutNodeViewModel)host.Row("1").DataContext!).DisplayName);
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
        Assert.InRange(Math.Abs(first.Bounds.Width + first.Margin.Right - (2 + ((bar.Bounds.Width - 4) / 3))), 0, 0.01);
        host.Click(host.Row("0"));
        Assert.Equal([new Domain.Composition.ByteRange(0, 100), new(1500, 100)], root.Ranges);
        Assert.Contains(host.Tree.GetVisualDescendants().OfType<TextBlock>(), text => text.IsEffectivelyVisible && text.Text == "0x00000-0x00063");
        Assert.Contains(host.Tree.GetVisualDescendants().OfType<TextBlock>(), text => text.IsEffectivelyVisible && text.Text == "0x005DC-0x0063F");
    }

    /// <summary>Region names and source identities are separate facts in a leaf disclosure.</summary>
    [AvaloniaFact]
    public void NamedRegionsKeepTheirFileSourceAndExactLeafFacts()
    {
        using var host = new OutputLayoutTreeTestHost();
        host.Click(host.Row("0")); host.Click(host.Row("0.1"));
        OutputLayoutNodeViewModel customer = Assert.IsType<OutputLayoutNodeViewModel>(host.Row("0.1").DataContext);
        Assert.Equal("Customer Info", customer.DisplayName);
        Assert.Equal("0x37000-0x37FFF", customer.AddressText);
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
