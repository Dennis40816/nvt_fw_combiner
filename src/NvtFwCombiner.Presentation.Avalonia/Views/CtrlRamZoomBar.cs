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
            if (CanSelect(index)) { SetCurrentValue(SelectedIndexProperty, index); }
        }, CanSelect);
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Local);
        TextBlock position = OutputLayoutVisuals.Text(string.Empty, "layoutPartCaption");
        var rail = new Canvas { Name = "CtrlRamZoomRail", Height = 34, ClipToBounds = true };
        var fills = new ProportionalStackPanel { IsHitTestVisible = false, Height = rail.Height };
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
        root.Children.Add(new Border { Child = new Panel { Children = { fills, rail } }, Classes = { "layoutPartTrack" } });
        root.Children.Add(addresses);
        root.Children.Add(tiny);
        _parts = new(root, position, fills, rail, tiny, start, end);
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
        else if (change.Property == SelectedIndexProperty || change.Property == HoveredIndexProperty) { RefreshTargets(); }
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
        parts.Rail.Children.Clear();
        parts.Tiny.Children.Clear();
        parts.Root.IsVisible = Lane is not null;
        if (Lane is { } lane)
        {
            // Keep the byte-exact targets independent of the minimum visible paint width.
            OutputLayoutVisuals.FillParts(_owner, parts.Fills, lane.Ranges.SelectMany(static range => range.Parts));
            foreach (Control fill in parts.Fills.Children)
            {
                if (fill.DataContext is MemoryCoverageSegmentViewModel { IsSelectedForWrite: true }) { fill.MinWidth = 3; }
            }
            for (int index = 0; index < lane.Ranges.Count; index++)
            {
                MemoryCoverageSegmentViewModel range = lane.Ranges[index];
                string title = range.ContentRole == MemoryContentRole.CtrlRam
                    ? ShellTextResources.GetMemoryFocusLabel(range.CtrlRamRegionRole) : range.DisplayTitle;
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

    private Button Target(int index, Control content, string kind)
    {
        var button = new Button
        {
            Content = content,
            DataContext = Lane!.Ranges[index],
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
            bool fits = label.DesiredSize.Width <= button.Width && button.Width >= 24;
            label.IsVisible = fits;
            button.Focusable = fits;
            AutomationProperties.SetAccessibilityView(button, fits ? AccessibilityView.Control : AccessibilityView.Raw);
            parts.Tiny.Children[index].IsVisible = !fits;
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
        int active = HoveredIndex >= 0 ? HoveredIndex : SelectedIndex;
        IReadOnlyList<MemoryCoverageSegmentViewModel>? members = active >= 0 && Lane is { } lane && active < lane.Ranges.Count ? lane.Ranges[active].Parts : null;
        foreach (Control fill in parts.Fills.Children)
        {
            fill.Classes.Set("activePaint", members?.Contains((MemoryCoverageSegmentViewModel)fill.DataContext!) == true);
        }
        foreach (Button target in Targets(parts))
        {
            int index = (int)target.CommandParameter!;
            target.Classes.Set("selected", index == SelectedIndex);
            target.Classes.Set("highlighted", index == HoveredIndex);
        }
    }

    private bool CanSelect(int index)
    {
        return IsEffectivelyEnabled && Lane is { } lane && index >= 0 && index < lane.Ranges.Count;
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
            int count = _parts.Rail.Children.Count;
            if (count == 0) { return; }
            RestoreFocus(OutputLayoutVisuals.NavigationIndex(e.Key, FocusedIndex(), count));
            e.Handled = true;
        }
    }

    private sealed record Parts(StackPanel Root, TextBlock Position, ProportionalStackPanel Fills, Canvas Rail, WrapPanel Tiny, TextBlock Start, TextBlock End);
}
