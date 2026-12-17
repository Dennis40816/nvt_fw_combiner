using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Recursive rows and bars. The outer instance alone owns the observable stable-id open path.</summary>
internal sealed class OutputLayoutRowList : ContentControl
{
    public static readonly StyledProperty<IReadOnlyList<OutputLayoutNodeViewModel>> NodesProperty =
        AvaloniaProperty.Register<OutputLayoutRowList, IReadOnlyList<OutputLayoutNodeViewModel>>(nameof(Nodes), []);
    public static readonly StyledProperty<IReadOnlyList<string>> OpenPathProperty =
        AvaloniaProperty.Register<OutputLayoutRowList, IReadOnlyList<string>>(nameof(OpenPath), [],
            defaultBindingMode: global::Avalonia.Data.BindingMode.TwoWay);
    internal static readonly StyledProperty<IReadOnlyList<OutputLayoutDisplayRange>> IssueRangesProperty =
        AvaloniaProperty.Register<OutputLayoutRowList, IReadOnlyList<OutputLayoutDisplayRange>>(nameof(IssueRanges), []);

    private readonly OutputLayoutRowList _owner;
    private readonly string[] _ancestors;
    private readonly string _indexPath;

    public OutputLayoutRowList() : this(null, [], string.Empty) { }

    private OutputLayoutRowList(OutputLayoutRowList? owner, string[] ancestors, string indexPath)
    {
        _owner = owner ?? this;
        _ancestors = ancestors;
        _indexPath = indexPath;
        Classes.Add("layoutNodeList");
        ClipToBounds = false;
        if (owner is null)
        {
            Resources.MergedDictionaries.Add(new ResourceInclude(new Uri("avares://NvtFwCombiner.Presentation.Avalonia/"))
            { Source = new Uri("avares://NvtFwCombiner.Presentation.Avalonia/Resources/MainWindowSharedTemplates.axaml") });
        }
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        Rebuild();
    }

    /// <summary>The same list supplies both the level's bar and rows.</summary>
    public IReadOnlyList<OutputLayoutNodeViewModel> Nodes
    {
        get => GetValue(NodesProperty);
        set => SetValue(NodesProperty, value);
    }

    /// <summary>Replace the list to publish a path. Node ids survive a tree republish.</summary>
    public IReadOnlyList<string> OpenPath
    {
        get => GetValue(OpenPathProperty);
        set => SetValue(OpenPathProperty, value);
    }

    /// <summary>Output ranges of the selected issue, marked on every visible bar.</summary>
    internal IReadOnlyList<OutputLayoutDisplayRange> IssueRanges
    {
        get => GetValue(IssueRangesProperty);
        set => SetValue(IssueRangesProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (_owner == this && change.Property == NodesProperty)
        {
            IReadOnlyList<OutputLayoutNodeViewModel> level = Nodes;
            var retained = new List<string>();
            foreach (string id in OpenPath)
            {
                OutputLayoutNodeViewModel? node = level.FirstOrDefault(node => node.Id == id);
                if (node is null) { break; }
                retained.Add(id); level = node.Children;
            }
            if (retained.Count != OpenPath.Count) { OpenPath = retained.AsReadOnly(); return; }
        }
        if (_owner == this && change.Property == OpenPathProperty)
        {
            IReadOnlyList<string> previous = change.GetOldValue<IReadOnlyList<string>>();
            foreach (OutputLayoutDisclosureButton header in this.GetVisualDescendants().OfType<OutputLayoutDisclosureButton>())
            {
                string id = ((OutputLayoutNodeViewModel)header.DataContext!).Id;
                if (previous.Contains(id) != OpenPath.Contains(id)) { header.NotifyExpansion(OpenPath.Contains(id)); }
            }
        }
        if (_owner is not null && (change.Property == NodesProperty || change.Property == OpenPathProperty || change.Property == IssueRangesProperty)) { Rebuild(); }
    }

    private void Rebuild()
    {
        string? focusedId = this.GetVisualDescendants().OfType<Button>()
            .FirstOrDefault(button => button.IsFocused) is { } focused
            ? global::Avalonia.Automation.AutomationProperties.GetAutomationId(focused) : null;
        int depth = _ancestors.Length;
        var level = new StackPanel { Spacing = depth == 0 ? 12 : 8 };
        int selected = Nodes.ToList().FindIndex(node => _owner.OpenPath.Count > depth && _owner.OpenPath[depth] == node.Id);
        var bar = new OutputLayoutBar(Nodes, selected, _indexPath, index => Toggle(index, NavigationMethod.Pointer), _owner.IssueRanges);
        bar.Classes.Set("nested", depth > 0);
        level.Children.Add(bar);
        var rows = new StackPanel { Classes = { "layoutNodeRows" } };
        // Unnamed bytes have no row, so first, last and neighbours are counted over the rows that are drawn.
        int[] drawn = [.. Enumerable.Range(0, Nodes.Count).Where(i => !Nodes[i].IsHatched)];
        for (int i = 0; i < Nodes.Count; i++)
        {
            int index = i;
            OutputLayoutNodeViewModel node = Nodes[i];
            if (node.IsHatched) { continue; }
            bool open = i == selected;
            var bodyContent = new StackPanel();
            var body = new Border { Classes = { "layoutNodeBody" }, Child = bodyContent };
            bool childOpen = open && node.Children.Any(child => _owner.OpenPath.Count > depth + 1 && _owner.OpenPath[depth + 1] == child.Id);
            var stack = new StackPanel();
            var frame = new Border { Classes = { "layoutNodeFrame" }, Child = new Panel { Children = { stack, new Border { Classes = { "layoutNodeFrameOutline" }, IsHitTestVisible = false } } }, DataContext = node };
            frame.Classes.Set("lifted", open && !childOpen);
            frame.Classes.Set("ancestor", open && childOpen);
            int position = Array.IndexOf(drawn, i);
            frame.Classes.Set("separator", position > 0 && !open && drawn[position - 1] != selected);
            // The bar gap already separates a nested level's first row; the lift margin does not add to it.
            frame.Classes.Set("leading", depth > 0 && position == 0);
            var header = new OutputLayoutDisclosureButton(() => _owner.OpenPath.Count > depth && _owner.OpenPath[depth] == node.Id,
                _ => Toggle(index, NavigationMethod.Unspecified))
            {
                Classes = { "layoutNodeRow" },
                Content = Row(node, open),
                DataContext = node,
            };
            header.Classes.Set("open", open);
            header.Classes.Set("first", position == 0);
            header.Classes.Set("last", position == drawn.Length - 1);
            header.Classes.Set("problem", node.HasProblem);
            header.Classes.Set("dimmed", selected >= 0 && !open && !node.HasProblem);
            header.Classes.Set("lifted", open && !childOpen);
            OutputLayoutVisuals.Name(header, node.AccessibleName, $"OutputLayout.Row.{_indexPath}{i}");
            header.Click += (_, _) => Toggle(index, NavigationMethod.Pointer);
            header.KeyDown += (_, e) => Navigate(header, e);
            stack.Children.Add(header);
            if (open)
            {
                if (node.Ranges.Count > 1)
                {
                    var ranges = new StackPanel { Margin = new Thickness(4, -1, 4, 9), Classes = { "layoutNodeRanges" } };
                    foreach (string range in node.Ranges) { ranges.Children.Add(Text(range, "layoutNodeAddress")); }
                    bodyContent.Children.Add(ranges);
                }
                if (node.Children.Count > 0)
                {
                    body.Classes.Add("branch");
                    foreach (MemoryRegionFact fact in node.Facts.Skip(node.Facts.Count - node.Node.EndFlags.Count))
                    { bodyContent.Children.Add(Fact(fact, false)); }
                    bodyContent.Children.Add(new OutputLayoutRowList(_owner, [.. _ancestors, node.Id], $"{_indexPath}{i}.") { Nodes = node.Children });
                }
                else
                {
                    var facts = new StackPanel { Spacing = 6, Classes = { "layoutNodeFacts" } };
                    foreach (MemoryRegionFact fact in node.Facts) { facts.Children.Add(Fact(fact, false)); }
                    foreach (MemoryRegionFact fact in node.Problems) { facts.Children.Add(Fact(fact, true)); }
                    body.Classes.Add("leaf");
                    bodyContent.Children.Add(facts);
                }
                stack.Children.Add(body);
            }
            rows.Children.Add(frame);
        }
        var rowsFrame = new Border { Classes = { "layoutNodeRowsFrame" }, Child = rows };
        rowsFrame.Classes.Set("nested", depth > 0);
        level.Children.Add(rowsFrame);
        Content = level;
        if (focusedId is not null)
        {
            _ = this.GetLogicalDescendants().OfType<Button>().FirstOrDefault(button =>
                global::Avalonia.Automation.AutomationProperties.GetAutomationId(button) == focusedId)?.Focus();
        }
    }

    private static Grid Row(OutputLayoutNodeViewModel node, bool open)
    {
        var grid = new Grid { ColumnDefinitions = new("3,*,Auto,12"), ColumnSpacing = 10 };
        var pill = new Border
        {
            Width = 3,
            Height = open ? 34 : 30,
            VerticalAlignment = VerticalAlignment.Center,
            Classes = { "layoutNodePill" },
            Child = OutputLayoutBar.Paint(node)
        };
        var labels = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 8) };
        labels.Children.Add(Text(node.DisplayName, "layoutNodeName"));
        TextBlock address = Text(node.AddressText, "layoutNodeAddress");
        labels.Children.Add(address);
        var size = new StackPanel { MinWidth = 72, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
        if (node.HasProblem || node.HasWarning)
        {
            TextBlock badge = Text(node.ProblemLabel, "outputLayoutBadge");
            badge.Classes.Add(node.HasProblem ? "error" : "warning");
            size.Children.Add(badge);
        }
        size.Children.Add(Text(node.HexLength, "layoutNodeLength"));
        TextBlock kib = Text(node.KiBText, "layoutNodeAddress");
        kib.HorizontalAlignment = HorizontalAlignment.Right;
        kib.TextAlignment = TextAlignment.Right;
        // In a closed row the two lines center on a half pixel; the second line takes the upper one.
        if (!open) { address.Margin = kib.Margin = new Thickness(0, -1, 0, 1); }
        size.Children.Add(kib);
        TextBlock chevron = OutputLayoutVisuals.Chevron();
        chevron.Classes.Set("open", open);
        chevron.RenderTransform = new RotateTransform(open ? 90 : 0);
        chevron.VerticalAlignment = VerticalAlignment.Center;
        grid.Children.Add(pill);
        Grid.SetColumn(labels, 1); grid.Children.Add(labels);
        Grid.SetColumn(size, 2); grid.Children.Add(size);
        Grid.SetColumn(chevron, 3); grid.Children.Add(chevron);
        return grid;
    }

    private static TextBlock Text(string value, string role)
    {
        return new() { Text = value, Classes = { role }, TextWrapping = TextWrapping.Wrap };
    }

    private static Grid Fact(MemoryRegionFact fact, bool problem)
    {
        var grid = new Grid { ColumnDefinitions = new("Auto,*"), ColumnSpacing = 16 };
        TextBlock label = Text(fact.Label, "layoutNodeFactLabel");
        label.Classes.Set("problem", problem);
        grid.Children.Add(label);
        TextBlock value = Text(fact.Value, "layoutNodeFactValue");
        value.HorizontalAlignment = HorizontalAlignment.Right;
        value.TextAlignment = TextAlignment.Right;
        value.Classes.Set("problem", problem);
        Grid.SetColumn(value, 1); grid.Children.Add(value);
        return grid;
    }

    private void Toggle(int index, NavigationMethod method)
    {
        OutputLayoutNodeViewModel node = Nodes[index];
        int depth = _ancestors.Length;
        bool open = _owner.OpenPath.Count > depth && _owner.OpenPath[depth] == node.Id;
        _owner.OpenPath = Array.AsReadOnly(open ? _ancestors : [.. _ancestors, node.Id]);
        string id = $"OutputLayout.Row.{_indexPath}{index}";
        _ = _owner.GetLogicalDescendants().OfType<Button>().FirstOrDefault(button =>
            global::Avalonia.Automation.AutomationProperties.GetAutomationId(button) == id)?.Focus(method);
    }

    private void Navigate(Button header, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Space)
        {
            Toggle(Nodes.ToList().IndexOf((OutputLayoutNodeViewModel)header.DataContext!), NavigationMethod.Directional);
            e.Handled = true;
        }
        else if (e.Key is Key.Up or Key.Down)
        {
            Button[] visible = [.. _owner.GetVisualDescendants().OfType<Button>()
                .Where(button => button.Classes.Contains("layoutNodeRow") && button.IsEffectivelyVisible)];
            int current = Array.IndexOf(visible, header);
            _ = visible[Math.Clamp(current + (e.Key == Key.Up ? -1 : 1), 0, visible.Length - 1)].Focus(NavigationMethod.Directional);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && _owner.OpenPath.Count > 0)
        {
            string closing = _owner.OpenPath[^1];
            _owner.OpenPath = [.. _owner.OpenPath.Take(_owner.OpenPath.Count - 1)];
            // The rebuilt row can take focus only after it joins the visual tree.
            _owner.UpdateLayout();
            _ = _owner.GetVisualDescendants().OfType<Button>().FirstOrDefault(button =>
                button.Classes.Contains("layoutNodeRow") && button.DataContext is OutputLayoutNodeViewModel node && node.Id == closing)?.Focus();
            e.Handled = true;
        }
    }
}
