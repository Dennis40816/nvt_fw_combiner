// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>An inline CtrlRAM lane with exact geometry; host rows own the selected block details.</summary>
public sealed class CtrlRamZoomBar : UserControl
{
    /// <summary>Defines the immutable lane display snapshot supplied by the presentation adapter.</summary>
    public static readonly StyledProperty<CtrlRamZoomData?> DataProperty =
        AvaloniaProperty.Register<CtrlRamZoomBar, CtrlRamZoomData?>(nameof(Data));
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
    private readonly RelayCommand<int> _select;
    private readonly Parts? _parts;

    /// <summary>Creates an inline view with immediate, reduced-motion-safe state changes.</summary>
    public CtrlRamZoomBar()
    {
        _select = new RelayCommand<int>(index =>
        {
            if (CanSelect(index)) { SetCurrentValue(SelectedIndexProperty, index); }
        }, CanSelect);
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Local);
        // The position header's focus outline hangs outside the lane; the rail clips its own fills.
        ClipToBounds = false;
        var position = new Button
        {
            Classes = { "layoutPartPosition" },
            TabIndex = 0,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Command = new RelayCommand(() =>
            {
                _select.Execute(0);
                RestoreFocus(0);
            }, () => CanSelect(0)),
        };
        var rail = new Canvas { Name = "CtrlRamZoomRail", Height = 34, ClipToBounds = true };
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
        root.Children.Add(new Border { Child = rail, Classes = { "layoutPartTrack" }, ClipToBounds = true });
        root.Children.Add(addresses);
        root.Children.Add(tiny);
        _parts = new(root, position, rail, tiny, start, end);
        Content = root;
        rail.SizeChanged += (_, _) => LayoutSlices();
        Rebuild();
    }

    /// <summary>Gets or sets the published lane snapshot; null collapses the inner content.</summary>
    public CtrlRamZoomData? Data { get => GetValue(DataProperty); set => SetValue(DataProperty, value); }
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
        if (change.Property == DataProperty)
        {
            SetCurrentValue(HoveredIndexProperty, -1);
            Rebuild();
        }
        else if (change.Property == LabelsProperty) { RefreshText(); }
        else if (change.Property == SelectedIndexProperty || change.Property == HoveredIndexProperty) { RefreshTargets(); }
        else if (change.Property == IsEffectivelyEnabledProperty || change.Property == IsVisibleProperty)
        {
            if (!IsEffectivelyEnabled || !IsEffectivelyVisible) { SetCurrentValue(HoveredIndexProperty, -1); }
            _select.NotifyCanExecuteChanged();
            (_parts.Position.Command as IRelayCommand)?.NotifyCanExecuteChanged();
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
        parts.Rail.Children.Clear();
        parts.Tiny.Children.Clear();
        parts.Root.IsVisible = Data is { Slices.Count: > 0 };
        if (Data is { } data)
        {
            for (int index = 0; index < data.Slices.Count; index++)
            {
                CtrlRamZoomSlice slice = data.Slices[index];
                var fills = new Canvas { IsHitTestVisible = false };
                foreach (CtrlRamZoomFill fill in slice.Fills) { fills.Children.Add(OutputLayoutVisuals.ZoomFill(fill)); }
                TextBlock label = OutputLayoutVisuals.FillLabel(slice.Label, "layoutPartFillLabel", slice.ForegroundResourceKey);
                var content = new Grid { Children = { fills, label }, ClipToBounds = true };
                parts.Rail.Children.Add(Target(index, content, "Slice"));
                parts.Tiny.Children.Add(Target(index, OutputLayoutVisuals.Text(slice.Label, "layoutPartBody"), "Tiny"));
            }
        }
        RefreshText();
        RefreshTargets();
        LayoutSlices();
        _select.NotifyCanExecuteChanged();
        (parts.Position.Command as IRelayCommand)?.NotifyCanExecuteChanged();
        RestoreFocus(focusedIndex);
    }

    private Button Target(int index, Control content, string kind)
    {
        var button = new Button
        {
            Content = content,
            Command = _select,
            CommandParameter = index,
            TabIndex = index + 1,
            Classes = { "layoutPartTarget", $"layoutPart{kind}" },
        };
        OutputLayoutVisuals.Name(button, Data!.Slices[index].AccessibleName, $"CtrlRamZoom.{kind}.{index}");
        button.PointerEntered += (_, _) => SetCurrentValue(HoveredIndexProperty, index);
        button.PointerExited += (_, _) => { if (HoveredIndex == index) { SetCurrentValue(HoveredIndexProperty, -1); } };
        return button;
    }

    private void LayoutSlices()
    {
        if (_parts is not { } parts || Data is not { } data) { return; }
        int focusedIndex = FocusedIndex();
        double width = parts.Rail.Bounds.Width;
        long length = data.EndExclusive - data.Start;
        for (int index = 0; index < data.Slices.Count; index++)
        {
            CtrlRamZoomSlice slice = data.Slices[index];
            var button = (Button)parts.Rail.Children[index];
            double left = OutputLayoutVisuals.Pixels(width, slice.Start - data.Start, length);
            double right = OutputLayoutVisuals.Pixels(width, slice.EndExclusive - data.Start, length);
            Canvas.SetLeft(button, left);
            button.Width = Math.Max(0, right - left);
            button.Height = parts.Rail.Height;
            var content = (Grid)button.Content!;
            var fills = (Canvas)content.Children[0];
            foreach (Border block in fills.Children.Cast<Border>())
            {
                var fill = (CtrlRamZoomFill)block.DataContext!;
                OutputLayoutVisuals.Place(block, width, length, fill.Start - slice.Start, fill.EndExclusive - fill.Start);
                block.Height = parts.Rail.Height;
            }
            var label = (TextBlock)content.Children[1];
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
        if (_parts is not { } parts || Data is not { } data) { return; }
        var text = OutputLayoutPanelText.From(Labels);
        string caption = $"{data.PositionLabel} · {text.Shell.MemoryCtrlRamDetailLabel}";
        parts.Position.Content = OutputLayoutVisuals.Text($"{caption} · {data.SizeLabel} · {data.AddressSpace}", "layoutPartCaption");
        OutputLayoutVisuals.Name(parts.Position, $"{caption} · {data.AddressSpace} · {data.RangeLabel}", "CtrlRamZoom.Position");
        AutomationProperties.SetHelpText(parts.Position, text.PositionHint);
        parts.Start.Text = OutputLayoutPanelText.Address(data.Start);
        parts.End.Text = OutputLayoutPanelText.Address(data.EndExclusive - 1);
    }

    private void RefreshTargets()
    {
        if (_parts is not { } parts) { return; }
        foreach (Button target in Targets(parts))
        {
            int index = (int)target.CommandParameter!;
            target.Classes.Set("selected", index == SelectedIndex);
            target.Classes.Set("highlighted", index == HoveredIndex);
        }
    }

    private bool CanSelect(int index)
    {
        return IsEffectivelyEnabled && Data is { } data && index >= 0 && index < data.Slices.Count;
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
        if (index < 0 || _parts is not { } parts) { return; }
        Button target = index >= parts.Rail.Children.Count ? parts.Position
            : (Button)(parts.Tiny.Children[index].IsVisible ? parts.Tiny.Children[index] : parts.Rail.Children[index]);
        if (!target.IsFocused) { _ = target.Focus(NavigationMethod.Directional); }
    }

    internal bool ClearSelection()
    {
        if (Data is not { } data || SelectedIndex < 0 || SelectedIndex >= data.Slices.Count) { return false; }
        SetCurrentValue(SelectedIndexProperty, -1);
        SetCurrentValue(HoveredIndexProperty, -1);
        return true;
    }

    /// <inheritdoc />
    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnKeyDown(e);
        if (!IsEffectivelyEnabled || _parts is null) { return; }
        if (e.Key == Key.Escape && ClearSelection())
        {
            _ = _parts.Position.Focus(NavigationMethod.Directional);
            e.Handled = true;
        }
        else if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End)
        {
            int count = _parts.Rail.Children.Count;
            if (count == 0) { return; }
            RestoreFocus(OutputLayoutVisuals.NavigationIndex(e.Key, FocusedIndex(), count));
            e.Handled = true;
        }
    }

    private sealed record Parts(StackPanel Root, Button Position, Canvas Rail, WrapPanel Tiny, TextBlock Start, TextBlock End);
}
