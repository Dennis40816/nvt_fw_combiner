// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>One physical detail band. The inline host owns the selected block facts.</summary>
public sealed class CtrlRamZoomBar : UserControl
{
    internal static readonly StyledProperty<MemoryFocusLaneViewModel?> LaneProperty =
        AvaloniaProperty.Register<CtrlRamZoomBar, MemoryFocusLaneViewModel?>(nameof(Lane));
    /// <summary>Defines the selected physical slice index; -1 clears selection.</summary>
    public static readonly StyledProperty<int> SelectedIndexProperty =
        AvaloniaProperty.Register<CtrlRamZoomBar, int>(nameof(SelectedIndex), -1,
            defaultBindingMode: BindingMode.TwoWay, validate: static index => index >= -1);
    /// <summary>Defines hover emphasis, independently of selection.</summary>
    public static readonly StyledProperty<int> HoveredIndexProperty =
        AvaloniaProperty.Register<CtrlRamZoomBar, int>(nameof(HoveredIndex), -1,
            defaultBindingMode: BindingMode.TwoWay, validate: static index => index >= -1);
    /// <summary>Defines the shell or component resource bundle.</summary>
    public static readonly StyledProperty<object?> LabelsProperty =
        AvaloniaProperty.Register<CtrlRamZoomBar, object?>(nameof(Labels));

    // UI thread only. The control holds visual elements and commands, never workflow state.
    private readonly OutputLayoutPanel _owner;
    private readonly RelayCommand<int> _select;
    private readonly Parts? _parts;

    internal CtrlRamZoomBar(OutputLayoutPanel owner)
    {
        _owner = owner;
        _select = new RelayCommand<int>(index =>
        {
            if (CanSelect(index)) { SetCurrentValue(SelectedIndexProperty, SelectedIndex == index ? -1 : index); }
        }, CanSelect);
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Local);
        TextBlock position = OutputLayoutVisuals.Text(string.Empty, "layoutPartCaption");
        var rail = new Canvas { Name = "CtrlRamZoomRail", Height = 34, ClipToBounds = false };
        var fills = new ProportionalStackPanel { IsHitTestVisible = false, Height = rail.Height };
        var endFlags = new Canvas { Name = "CtrlRamEndFlags", IsHitTestVisible = false };
        var tiny = new WrapPanel { Name = "CtrlRamTinyTargets" };
        OutputLayoutVisuals.Resource(tiny, WrapPanel.ItemSpacingProperty, "NfcSpace8");
        OutputLayoutVisuals.Resource(tiny, WrapPanel.LineSpacingProperty, "NfcSpace4");
        StackPanel root = OutputLayoutVisuals.Stack("NfcSpace4");
        var addresses = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        TextBlock start = OutputLayoutVisuals.Text(string.Empty, "layoutPartAddress");
        TextBlock end = OutputLayoutVisuals.Text(string.Empty, "layoutPartAddress");
        end.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(end, 1);
        addresses.Children.Add(start);
        addresses.Children.Add(end);
        root.Children.Add(position);
        root.Children.Add(new Border { Child = new Panel { Children = { fills, endFlags, rail } }, Classes = { "layoutPartTrack" }, ClipToBounds = false });
        root.Children.Add(addresses);
        root.Children.Add(tiny);
        _parts = new(root, position, fills, rail, tiny, start, end, endFlags);
        Content = root;
        rail.SizeChanged += (_, _) => LayoutSlices();
        Rebuild();
    }

    internal MemoryFocusLaneViewModel? Lane { get => GetValue(LaneProperty); set => SetValue(LaneProperty, value); }
    /// <inheritdoc cref="SelectedIndexProperty" />
    public int SelectedIndex { get => GetValue(SelectedIndexProperty); set => SetValue(SelectedIndexProperty, value); }
    /// <inheritdoc cref="HoveredIndexProperty" />
    public int HoveredIndex { get => GetValue(HoveredIndexProperty); set => SetValue(HoveredIndexProperty, value); }
    /// <inheritdoc cref="LabelsProperty" />
    public object? Labels { get => GetValue(LabelsProperty); set => SetValue(LabelsProperty, value); }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        ArgumentNullException.ThrowIfNull(change);
        base.OnPropertyChanged(change);
        if (_parts is null) { return; }
        if (change.Property == LaneProperty)
        {
            SetCurrentValue(HoveredIndexProperty, -1);
            if (Lane is null || SelectedIndex >= Lane.Ranges.Count) { SetCurrentValue(SelectedIndexProperty, -1); }
            Rebuild();
        }
        else if (change.Property == LabelsProperty) { RefreshText(); }
        else if (change.Property == SelectedIndexProperty || change.Property == HoveredIndexProperty)
        {
            RefreshTargets();
            if (change.Property == SelectedIndexProperty)
            {
                foreach (OutputLayoutDisclosureButton button in Targets(_parts).OfType<OutputLayoutDisclosureButton>())
                {
                    int index = (int)button.CommandParameter!;
                    if (index == change.GetOldValue<int>() || index == SelectedIndex) { button.NotifyExpansion(index == SelectedIndex); }
                }
                LayoutSlices();
            }
        }
        else if (change.Property == IsEffectivelyEnabledProperty || change.Property == IsVisibleProperty)
        {
            if (!IsEffectivelyEnabled || !IsEffectivelyVisible) { SetCurrentValue(HoveredIndexProperty, -1); }
            _select.NotifyCanExecuteChanged();
            if (!IsVisible) { SetCurrentValue(SelectedIndexProperty, -1); }
        }
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        SetCurrentValue(HoveredIndexProperty, -1);
        base.OnDetachedFromVisualTree(e);
    }

    private void Rebuild()
    {
        if (_parts is not { } parts) { return; }
        int focusedIndex = FocusedIndex();
        parts.Fills.Children.Clear();
        parts.EndFlags.Children.Clear();
        parts.Rail.Children.Clear();
        parts.Tiny.Children.Clear();
        parts.Root.IsVisible = Lane is not null;
        if (Lane is { } lane)
        {
            // Keep the byte-exact targets independent of the minimum visible paint width.
            OutputLayoutVisuals.FillParts(_owner, parts.Fills, lane.Ranges.SelectMany(static range => range.Parts).Where(static range => range.EndFlag is null));
            foreach (MemoryCoverageSegmentViewModel flag in lane.Ranges.Where(static range => range.EndFlag is not null))
            {
                Control paint = OutputLayoutVisuals.Fill(_owner, flag);
                paint.DataContext = flag;
                paint.Height = parts.Rail.Height;
                parts.EndFlags.Children.Add(paint);
            }
            foreach (Control fill in parts.Fills.Children)
            {
                if (fill.DataContext is MemoryCoverageSegmentViewModel { IsSelectedForWrite: true }) { fill.MinWidth = 3; }
            }
            for (int index = 0; index < lane.Ranges.Count; index++)
            {
                MemoryCoverageSegmentViewModel range = lane.Ranges[index];
                string title = range.ContentRole == MemoryContentRole.Unmapped ? string.Empty : range.DisplayTitle;
                TextBlock label = OutputLayoutVisuals.FillLabel(title, "layoutPartFillLabel", range.FillLabelForegroundResourceKey);
                parts.Rail.Children.Add(Target(index, label, "Slice"));
                parts.Tiny.Children.Add(Target(index, OutputLayoutVisuals.Text(title, "layoutPartBody"), "Tiny"));
            }
        }
        RefreshText();
        RefreshTargets();
        LayoutSlices();
        _select.NotifyCanExecuteChanged();
        RestoreFocus(focusedIndex);
    }

    private OutputLayoutDisclosureButton Target(int index, Control content, string kind)
    {
        var button = new OutputLayoutDisclosureButton(() => SelectedIndex == index, value =>
        {
            if (value) { SetCurrentValue(SelectedIndexProperty, index); }
            else if (SelectedIndex == index) { SetCurrentValue(SelectedIndexProperty, -1); }
        })
        {
            Content = content,
            DataContext = Lane!.Ranges[index],
            Tag = new OutputLayoutPanelPresenter.FocusAnchor(OutputLayoutRowIdentity.For(Lane!.Ranges[index]), kind),
            Command = _select,
            CommandParameter = index,
            TabIndex = index + 1,
            Classes = { "layoutPartTarget", $"layoutPart{kind}" },
        };
        OutputLayoutVisuals.Name(button, Lane!.Ranges[index].AccessibleDetail, $"CtrlRamZoom.{kind}.{index}");
        button.PointerEntered += (_, _) => SetCurrentValue(HoveredIndexProperty, index);
        button.PointerExited += (_, _) => { if (HoveredIndex == index) { SetCurrentValue(HoveredIndexProperty, -1); } };
        return button;
    }

    private void LayoutSlices()
    {
        if (_parts is not { } parts || Lane is not { } lane) { return; }
        int focusedIndex = FocusedIndex();
        double width = parts.Rail.Bounds.Width;
        long length = lane.EndExclusive - lane.Start;
        foreach (Control paint in parts.EndFlags.Children)
        {
            var flag = (MemoryCoverageSegmentViewModel)paint.DataContext!;
            OutputLayoutVisuals.Place(paint, width, length, flag.RangeStart!.Value - lane.Start,
                flag.RangeEndExclusive!.Value - flag.RangeStart.Value);
        }
        for (int index = 0; index < lane.Ranges.Count; index++)
        {
            MemoryCoverageSegmentViewModel range = lane.Ranges[index];
            var button = (Button)parts.Rail.Children[index];
            long start = range.RangeStart!.Value;
            OutputLayoutVisuals.Place(button, width, length, start - lane.Start, range.RangeEndExclusive!.Value - start);
            button.Height = parts.Rail.Height;
            var label = (TextBlock)button.Content!;
            label.IsVisible = true;
            label.Measure(Size.Infinity);
            bool targetFits = label.DesiredSize.Width <= button.Width && button.Width >= 24;
            bool selected = index == SelectedIndex;
            if (selected)
            {
                double expanded = Math.Min(width, Math.Max(button.Width, label.DesiredSize.Width + 18));
                Canvas.SetLeft(button, Math.Clamp(Canvas.GetLeft(button) - ((expanded - button.Width) / 2), 0, Math.Max(0, width - expanded)));
                button.Width = expanded;
                button.Height = 42;
            }
            Canvas.SetTop(button, selected ? -4 : 0);
            button.ZIndex = selected ? 2 : 0;
            Border? fill = parts.Fills.Children.OfType<Border>().FirstOrDefault(item => item.DataContext is MemoryCoverageSegmentViewModel physical && range.Parts.Contains(physical));
            button.Background = selected ? fill?.Background : global::Avalonia.Media.Brushes.Transparent;
            bool fits = label.DesiredSize.Width <= button.Width && button.Width >= 24;
            bool defined = range.ContentRole != MemoryContentRole.Unmapped;
            label.IsVisible = fits && defined;
            button.Focusable = targetFits && defined;
            AutomationProperties.SetAccessibilityView(button, targetFits && defined ? AccessibilityView.Control : AccessibilityView.Raw);
            parts.Tiny.Children[index].IsVisible = !targetFits && defined;
        }
        parts.Tiny.IsVisible = parts.Tiny.Children.Any(static child => child.IsVisible);
        RestoreFocus(focusedIndex);
    }

    private void RefreshText()
    {
        if (_parts is not { } parts || Lane is not { } lane) { return; }
        string heading = OutputLayoutPanelText.From(Labels).DetailHeading(lane);
        parts.Position.Text = heading;
        OutputLayoutVisuals.Name(parts.Position, heading, "CtrlRamZoom.Position");
        parts.Start.Text = OutputLayoutPanelText.Address(lane.Start);
        parts.End.Text = OutputLayoutPanelText.Address(lane.EndExclusive - 1);
    }

    private void RefreshTargets()
    {
        if (_parts is not { } parts) { return; }
        foreach (Button target in Targets(parts))
        {
            int index = (int)target.CommandParameter!;
            target.Classes.Set("selected", index == SelectedIndex);
            target.Classes.Set("highlighted", index == HoveredIndex);
            if (target.Content is TextBlock label)
            {
                var segment = (MemoryCoverageSegmentViewModel)target.DataContext!;
                bool masked = SelectedIndex >= 0 && index != SelectedIndex && _owner.Model?.HasProblem(segment) != true;
                target.Classes.Set("masked", masked);
                OutputLayoutVisuals.Resource(label, TextBlock.ForegroundProperty, masked || target.Classes.Contains("layoutPartTiny") ? "NfcTextStrongBrush" : segment.FillLabelForegroundResourceKey);
                label.Opacity = masked ? 0.72 : 1;
            }
        }
    }

    private bool CanSelect(int index)
    {
        return IsEffectivelyEnabled && Lane is { } lane && index >= 0 && index < lane.Ranges.Count && lane.Ranges[index].ContentRole != MemoryContentRole.Unmapped;
    }

    private static IEnumerable<Button> Targets(Parts parts)
    {
        return parts.Rail.Children.Concat(parts.Tiny.Children).Cast<Button>();
    }

    private int FocusedIndex()
    {
        if (_parts is not { } parts) { return -1; }
        Button? focused = Targets(parts).FirstOrDefault(static target => target.IsFocused);
        return focused is null ? -1 : (int)focused.CommandParameter!;
    }

    private void RestoreFocus(int index)
    {
        if (_parts is not { } parts || index < 0 || index >= parts.Rail.Children.Count) { return; }
        var target = (Button)(parts.Tiny.Children[index].IsVisible ? parts.Tiny.Children[index] : parts.Rail.Children[index]);
        if (!target.IsFocused) { _ = target.Focus(NavigationMethod.Directional); }
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnKeyDown(e);
        if (!IsEffectivelyEnabled || _parts is null) { return; }
        if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End)
        {
            int[] targets = [.. Enumerable.Range(0, _parts.Rail.Children.Count).Where(CanSelect)];
            if (targets.Length == 0) { return; }
            int position = Array.IndexOf(targets, FocusedIndex());
            RestoreFocus(targets[OutputLayoutVisuals.NavigationIndex(e.Key, position, targets.Length)]);
            e.Handled = true;
        }
    }

    private sealed record Parts(StackPanel Root, TextBlock Position, ProportionalStackPanel Fills, Canvas Rail, WrapPanel Tiny, TextBlock Start, TextBlock End, Canvas EndFlags);
}
