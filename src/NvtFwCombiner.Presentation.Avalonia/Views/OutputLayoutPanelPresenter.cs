// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Owns only the standalone panel's UI-thread interaction and visual lifetimes.</summary>
internal sealed partial class OutputLayoutPanelPresenter
{
    private readonly OutputLayoutPanel _owner;
    private readonly StackPanel _map;
    private readonly Canvas _bar;
    private readonly Canvas _lines;
    private readonly Border _inline;
    private readonly StackPanel _mapping;
    private readonly Expander _context;
    private readonly List<Entry> _entries = [];
    private readonly TimeProvider _clock;
    private readonly TranslateTransform _slide = new();
    private ITimer? _motion;
    private Entry? _recent;
    private bool _leaving;
    private bool _seam;
    private OutputLayoutPanelModel? _displayedModel;
    private Entry? _active;
    private OutputLayoutDetails? _details;
    private Border? _highlight;
    private bool _keyboard;
    private (OutputLayoutRowIdentity Key, OutputLayoutRowIdentity? Child, bool Technical)? _pending;
    private FocusAnchor? _pendingFocus;

    internal OutputLayoutPanelPresenter(OutputLayoutPanel owner, TimeProvider clock)
    {
        _clock = clock;
        _owner = owner;
        _owner.Focusable = true;
        KeyboardNavigation.SetIsTabStop(_owner, false);
        _map = Find<StackPanel>("LayoutMap");
        _bar = Find<Canvas>("LayoutBar");
        _lines = Find<Canvas>("LayoutLines");
        _inline = Find<Border>("LayoutInline");
        _mapping = Find<StackPanel>("LayoutMapping");
        _context = Find<Expander>("LayoutContext");
        _context.PropertyChanged += (_, change) =>
        {
            if (change.Property == Expander.IsExpandedProperty && _context.IsExpanded) { ShowContext(); }
        };
        _bar.SizeChanged += (_, _) => ArrangeMap();
        _owner.Loaded += (_, _) => ArrangeMap();
        _owner.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        _owner.AttachedToVisualTree += (_, e) =>
            ((InputElement)e.RootVisual).AddHandler(InputElement.PointerPressedEvent, OutsideTouch, RoutingStrategies.Tunnel);
        _owner.DetachedFromVisualTree += (_, e) =>
        {
            ((InputElement)e.RootVisual).RemoveHandler(InputElement.PointerPressedEvent, OutsideTouch);
            FinishMotion();
        };
        _map.PointerEntered += (_, e) =>
        {
            if (_leaving && e.Pointer.Type == PointerType.Mouse) { Reveal(true); }
        };
        _map.PointerExited += (_, e) =>
        {
            // A seam pause does not animate, so leaving the map during it starts the real close.
            if (e.Pointer.Type == PointerType.Mouse && (!_leaving || _seam) && _active is not null && (!_keyboard || !_map.IsKeyboardFocusWithin))
            {
                Reveal(false);
            }
        };
        _map.PointerMoved += (_, e) =>
        {
            if (e.Pointer.Type != PointerType.Mouse || _active is null || _keyboard) { return; }
            bool gap = e.Source == _lines && e.GetPosition(_lines) is { Y: < 14, X: var x } &&
                _entries[0].Lines[0].Bounds.Right < x && x < _entries[^1].Lines[^1].Bounds.Left;
            if (gap != _leaving) { Reveal(!gap, gap); }
        };
        _map.GotFocus += (_, e) =>
        {
            if (e.NavigationMethod == NavigationMethod.Tab) { _keyboard = true; }
            // Focus that returns into the details during a close keeps them open.
            if (_leaving && e.Source is Visual target && _inline.IsVisualAncestorOf(target)) { Reveal(true); }
        };
        _map.PropertyChanged += (_, change) =>
        {
            if (change.Property == InputElement.IsKeyboardFocusWithinProperty && !_map.IsKeyboardFocusWithin &&
                _keyboard && _active is not null && !_map.IsPointerOver && !_leaving) { Reveal(false); }
        };
        Rebuild();
    }

    private void OutsideTouch(object? sender, PointerPressedEventArgs e)
    {
        if (e.Pointer.Type == PointerType.Touch && _active is not null &&
            e.Source is Visual target && !_map.IsVisualAncestorOf(target) && target != _map)
        {
            Close();
        }
    }

    private void ShowContext()
    {
        StackPanel facts = Find<StackPanel>("LayoutFacts");
        if (_owner.Model is { CanShowMap: true } model && facts.Children.Count == 0)
        {
            OutputLayoutDetails.AddContext(facts, model, Text.Shell);
        }
    }

    private OutputLayoutPanelText Text => OutputLayoutPanelText.From(_owner.Labels ?? _owner.Model?.Text);
    private T Find<T>(string name) where T : Control
    {
        return _owner.FindControl<T>(name)!;
    }

    private Control? Focused => _owner.IsKeyboardFocusWithin
        ? TopLevel.GetTopLevel(_owner)?.FocusManager?.GetFocusedElement() as Control : null;

    internal void Rebuild()
    {
        Control? focused = Focused;
        FocusAnchor? focus = focused?.Tag as FocusAnchor ?? _pendingFocus;
        if (_inline.IsKeyboardFocusWithin && focused?.DataContext is MemoryCoverageSegmentViewModel child)
        {
            focus = new(OutputLayoutRowIdentity.For(child), "child");
        }
        if (!_leaving && _active is not null && _details is not null)
        {
            _pending = (_active.Key, _details.Selected, _details.Technical.IsExpanded);
        }
        Close();
        _recent = null;
        _details = null;
        _inline.Child = null;
        _lines.Children.Clear();
        _mapping.Children.Clear();
        _entries.Clear();
        Find<StackPanel>("LayoutFacts").Children.Clear();
        Find<TextBlock>("LayoutTitle").Text = Text.Title;
        OutputLayoutPanelModel? model = _owner.Model;
        Find<TextBlock>("LayoutCapacity").Text = model?.CapacityLabel;
        Find<TextBlock>("LayoutStart").Text = model?.StartAddress;
        Find<TextBlock>("LayoutEnd").Text = model?.EndAddress;
        TextBlock issues = Find<TextBlock>("LayoutIssues");
        issues.Text = model is { BlockingInputIssueCount: > 0 }
            ? Text.Shell.FormatBlockedByInputIssues(model.BlockingInputIssueCount)
            : Text.Issues(model?.WarningCount ?? 0, model?.ErrorCount ?? 0);
        issues.IsVisible = model is { WarningCount: > 0 } or { ErrorCount: > 0 };
        issues.Classes.Set("error", model is { ErrorCount: > 0 });
        BuildInputErrors(model);
        SharedInputHintRow hint = Find<SharedInputHintRow>("LayoutSharedHint");
        hint.Labels = _owner.Labels ?? model?.Text;
        hint.Hint = model?.SharedInputHint;
        ContentControl bankSlot = Find<ContentControl>("LayoutBank");
        bankSlot.Content = null;
        if (model?.Bank is { } bank)
        {
            var selector = new OutputLayoutBankSwitch
            {
                CanSwitchBanks = true,
                IsViewingBankB = bank.IsViewingBankB,
                BankALabel = bank.BankALabel,
                BankBLabel = bank.BankBLabel,
                Labels = _owner.Labels ?? model.Text,
            };
            selector.PropertyChanged += (_, change) =>
            {
                if (change.Property == OutputLayoutBankSwitch.IsViewingBankBProperty &&
                    selector.IsViewingBankB != bank.IsViewingBankB)
                {
                    bank.SelectBankCommand.Execute(selector.IsViewingBankB);
                }
            };
            bankSlot.Content = selector;
        }
        bankSlot.IsVisible = model?.Bank is not null;
        TextBlock summary = Find<TextBlock>("LayoutSummary");
        summary.Text = model?.SummaryText;
        summary.IsVisible = !string.IsNullOrEmpty(summary.Text);
        TextBlock range = Find<TextBlock>("LayoutRange");
        range.Text = model?.RangeLabel;
        range.IsVisible = model is { Notice: null } && !string.IsNullOrEmpty(range.Text);
        bool available = model is { CanShowMap: true };
        _context.Header = Text.Shell.MemoryProcessingDetailsLabel;
        _context.IsVisible = summary.IsVisible || range.IsVisible || (available &&
            (model!.ContextRows.Count > 0 || model.Rows.Any(static row => row.Bands.Count == 0)));
        if (_context.IsExpanded) { ShowContext(); }
        BuildNotice(model?.Notice);
        TextBlock mappingTitle = Find<TextBlock>("LayoutMappingTitle");
        mappingTitle.Text = Text.Mapping;
        mappingTitle.IsVisible = _mapping.IsVisible = available && model!.Rows.Count > 0;
        _map.IsVisible = available && DisplayScale(model!) is not null;
        Find<Grid>("LayoutAddresses").IsVisible = model is { ByFile: false };
        TextBlock unavailable = Find<TextBlock>("LayoutScaleUnavailable");
        unavailable.Text = Text.ScaleUnavailable;
        unavailable.IsVisible = available && !_map.IsVisible && model!.Segments.Count > 0;
        if (available)
        {
            foreach (OutputLayoutPanelRow row in model!.Rows) { AddMapping(row); }
        }
        if (_map.IsVisible)
        {
            BuildMap(model!);
            if (_pending is { } previous && _entries.FirstOrDefault(entry => entry.Key == previous.Key) is { } restored)
            {
                Open(restored, previous.Child, previous.Technical);
            }
        }
        else { _bar.Children.Clear(); }
        _displayedModel = model;
        ArrangeMap();
        RefreshMotion();
        _pendingFocus = null;
        if (model is { AwaitingInspection: true })
        {
            _pendingFocus = focus;
            return;
        }
        _pending = null;
        if (focus is null) { return; }
        if (focus.Role is "bank" or "child")
        {
            // The bank selector and the visible slice or tiny target attach during layout.
            Dispatcher.UIThread.Post(() =>
            {
                if (!ReferenceEquals(model, _owner.Model)) { return; }
                _owner.UpdateLayout();
                Control? target = focus.Role == "bank"
                    ? bankSlot.GetVisualDescendants().OfType<RadioButton>().FirstOrDefault(static button => button.IsChecked == true)
                    : _inline.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => button.Focusable &&
                        button.IsEffectivelyVisible && button.DataContext is MemoryCoverageSegmentViewModel member &&
                        OutputLayoutRowIdentity.For(member) == focus.Key);
                _ = (target ?? (Control?)_active?.Button ?? _owner).Focus(NavigationMethod.Directional);
            }, DispatcherPriority.Loaded);
            return;
        }
        Button? replacement = _owner.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => Equals(button.Tag, focus));
        _ = (replacement ?? (Control?)_active?.Button ?? _owner).Focus(NavigationMethod.Tab);
    }

    private void AddMapping(OutputLayoutPanelRow row)
    {
        Grid grid = OutputLayoutVisuals.Grid("10,*,Auto");
        grid.Children.Add(OutputLayoutVisuals.Swatch(_owner, row.Primary));
        StackPanel labels = OutputLayoutVisuals.Stack("NfcSpace2");
        labels.Children.Add(OutputLayoutVisuals.Text(row.Title, "bodyEmphasisText"));
        labels.Children.Add(OutputLayoutVisuals.Text(row.AddressLabel, "technicalValue"));
        Grid.SetColumn(labels, 1);
        grid.Children.Add(labels);
        StackPanel status = OutputLayoutVisuals.Stack("NfcSpace2");
        string states = string.Join(" · ", row.Members.Select(Text.Badge).Where(static value => value.Length > 0).Distinct());
        if (states.Length == 0) { states = Text.State(row.Group, _owner.Model!.WriteDisposition); }
        TextBlock badge = OutputLayoutVisuals.Text(states, "outputLayoutBadge");
        MemoryDiagnosticSeverity severity = row.Members.Max(static member => member.DiagnosticSeverity);
        badge.Classes.Set("warning", severity == MemoryDiagnosticSeverity.Warning);
        badge.Classes.Set("error", severity == MemoryDiagnosticSeverity.Error);
        status.Children.Add(badge);
        status.Children.Add(OutputLayoutVisuals.Text(row.Size, "captionText"));
        Grid.SetColumn(status, 2);
        grid.Children.Add(status);
        var mapping = new Border { Classes = { "outputLayoutRow" }, Child = grid, DataContext = row, IsHitTestVisible = false };
        OutputLayoutVisuals.Name(mapping, $"{row.Title}. {row.AddressLabel}. {row.Size}. {states}. {row.Primary.AccessibleDetail}", "OutputLayout.Mapping");
        AutomationProperties.SetAccessibilityView(mapping, AccessibilityView.Content);
        _mapping.Children.Add(mapping);
    }

    private void BuildMap(OutputLayoutPanelModel model)
    {
        OutputLayoutVisuals.Name(_bar, $"{Text.Title}. {model.RangeLabel}", "OutputLayout.Bar");
        AutomationProperties.SetAccessibilityView(_bar, AccessibilityView.Content);
        MemoryCoverageSegmentViewModel[] blocks = model.ByFile ? [.. model.Rows.Select(static row => row.Primary)]
            : [.. model.Segments.Where(segment => OutputLayoutPanelModel.RangeFor(segment) is not null)];
        if (blocks.Length != _bar.Children.Count || !blocks.Select((segment, index) =>
            CanReuseBlock(_bar.Children[index], segment, model)).All(static reusable => reusable))
        {
            _bar.Children.Clear();
        }
        for (int i = 0; i < blocks.Length; i++)
        {
            MemoryCoverageSegmentViewModel segment = blocks[i];
            if (i == _bar.Children.Count)
            {
                Border added = OutputLayoutVisuals.Block(_owner, segment);
                AutomationProperties.SetAccessibilityView(added, AccessibilityView.Content);
                _bar.Children.Add(added);
            }
            var block = (Border)_bar.Children[i];
            block.DataContext = segment;
            OutputLayoutPanelRow? area = model.ByFile ? model.Rows[i] : null;
            if (block.Child is Panel content)
            {
                content.Children[0].DataContext = segment;
                if (content.Children[^1] is TextBlock label) { label.Text = area?.Title ?? segment.DisplayTitle; }
            }
            OutputLayoutVisuals.Name(block, area is null ? segment.AccessibleDetail : $"{area.Title}. {area.AddressLabel}. {area.Size}",
                $"OutputLayout.Block.{i}");
        }

        foreach (OutputLayoutPanelRow row in model.Rows.Where(static row => row.Bands.Count > 0).DistinctBy(static row => row.Bands[0]))
        {
            MemoryFocusLaneViewModel lane = row.Bands[0];
            bool endpoint = model.FocusLanes.Contains(lane);
            string title = endpoint ? lane.PositionLabel : row.Title;
            string label = endpoint ? title : model.MappingNumber(row.Primary) ?? title;
            OutputLayoutRowIdentity key = row.Area is { } area
                ? new(null, null, null, null, area.Input.SourceSlotId, null)
                : OutputLayoutRowIdentity.For(lane.Ranges[0]) with { End = lane.EndExclusive };
            AddEntry(row, key, title, label, endpoint ? lane.RangeLabel : row.AddressLabel);
        }
        _lines.IsVisible = _entries.Count > 0;
    }

    private bool CanReuseBlock(Control block, MemoryCoverageSegmentViewModel segment, OutputLayoutPanelModel model)
    {
        var old = (MemoryCoverageSegmentViewModel)block.DataContext!;
        return OutputLayoutRowIdentity.For(old) == OutputLayoutRowIdentity.For(segment) &&
            old.IsPrimaryContent == segment.IsPrimaryContent && old.FillRole == segment.FillRole &&
            OutputLayoutPanelRow.GroupFor(old) == OutputLayoutPanelRow.GroupFor(segment) &&
            _displayedModel!.MappingFillBrushKey(old) == model.MappingFillBrushKey(segment);
    }

    private void AddEntry(OutputLayoutPanelRow row, OutputLayoutRowIdentity key, string title, string label, string ranges)
    {
        Entry entry = new(key, row, title);
        TextBlock caption = OutputLayoutVisuals.Text(label, "outputLayoutLabel");
        caption.TextWrapping = TextWrapping.NoWrap;
        caption.TextTrimming = TextTrimming.CharacterEllipsis;
        entry.Button = new OutputLayoutDisclosureButton(() => _active == entry, value =>
        {
            if (value) { Open(entry); }
            else { Close(); }
        })
        {
            Content = caption,
            Classes = { "hexChangedBlockRow", "outputLayoutEntry" },
            Tag = new FocusAnchor(key, "line"),
            DataContext = row,
            Command = new RelayCommand(() => Open(entry)),
        };
        OutputLayoutVisuals.Name(entry.Button, $"{title}. {ranges}", $"OutputLayout.Line.{_entries.Count}");
        _entries.Add(entry);
        _lines.Children.Add(entry.Button);
        Wire(entry.Button);
        foreach (MemoryFocusLaneViewModel band in row.Bands)
        {
            var line = new Border { Classes = { "outputLayoutLine" }, VerticalAlignment = VerticalAlignment.Center };
            var hit = new Border { Child = line, Background = Brushes.Transparent, Height = 14, IsHitTestVisible = true };
            entry.Lines.Add(hit);
            _lines.Children.Add(hit);
            Wire(hit);
            if (_owner.Model!.ByFile) { break; }
        }
        entry.Connector.IsVisible = false;
        _lines.Children.Add(entry.Connector);

        void Wire(Control target)
        {
            // A replacement entry under a stationary pointer is not a new hover.
            target.PointerMoved += (_, e) =>
            {
                if (e.Pointer.Type != PointerType.Mouse || (_keyboard && _inline.IsKeyboardFocusWithin)) { return; }
                if (entry != _active) { _keyboard = false; }
                Open(entry);
            };
            target.AddHandler(InputElement.PointerPressedEvent, (_, e) =>
            {
                if (e.Pointer.Type == PointerType.Touch)
                {
                    if (_active == entry) { Close(); }
                    else { Open(entry); }
                    e.Handled = true;
                }
                else if (e.GetCurrentPoint(target).Properties.IsLeftButtonPressed)
                {
                    _keyboard = false;
                    Open(entry);
                }
            }, RoutingStrategies.Tunnel);
        }
    }

    private void Open(Entry entry, OutputLayoutRowIdentity? selected = null, bool expanded = false)
    {
        if (entry == _active)
        {
            if (_leaving) { Reveal(true); }
            return;
        }
        _active?.SetActive(false);
        _active = entry;
        entry.SetActive(true);
        if (_details is null)
        {
            _details = new(_owner, Text, Highlight);
            _inline.Child = _details.Root;
            _details.Root.RenderTransform = _slide;
        }
        if (entry != _recent)
        {
            _recent = entry;
            _details.Show(entry.Key, entry.Title, entry.Row.Bands, selected, expanded);
        }
        else { Highlight(_details.Current); }
        if (!_inline.IsVisible || _leaving) { Reveal(true); }
    }

    private void Highlight(MemoryCoverageSegmentViewModel member)
    {
        if (_active is null) { return; }
        var identity = OutputLayoutRowIdentity.For(member);
        SetHighlight(_mapping.Children.Cast<Border>().First(control =>
            control.DataContext is OutputLayoutPanelRow row && row.Members.Any(item => OutputLayoutRowIdentity.For(item) == identity)));
    }

    private void SetHighlight(Border? mapping)
    {
        _ = _highlight?.Classes.Remove("active");
        _highlight = mapping;
        mapping?.Classes.Set("active", true);
    }

    private void Close()
    {
        if (_active is null) { return; }
        _leaving = true;
        FinishMotion();
    }

    private void Reveal(bool open, bool seam = false)
    {
        _motion?.Dispose();
        _leaving = !open;
        _seam = seam;
        _inline.IsVisible = true;
        if (_owner.ReducedMotion && open) { FinishMotion(); return; }

        double from = _inline.Opacity;
        double to = open ? 1 : 0;
        int duration = open ? 120 : 105;
        long start = _clock.GetTimestamp();
        var ease = new CubicEaseOut();
        bool animate = !seam && !_owner.ReducedMotion;
        if (animate) { Frame(from); }
        ITimer? timer = null;
        timer = _motion = _clock.CreateTimer(_ => Dispatcher.UIThread.Post(() =>
        {
            if (timer != _motion) { return; }
            double elapsed = _clock.GetElapsedTime(start).TotalMilliseconds;
            if (!animate || elapsed >= duration) { FinishMotion(); }
            else { Frame(from + ((to - from) * ease.Ease(elapsed / duration))); }
        }), null, TimeSpan.FromMilliseconds(animate ? 15 : duration), TimeSpan.FromMilliseconds(15));
    }

    private void Frame(double progress)
    {
        Control child = _inline.Child!;
        child.Measure(new Size(Math.Max(0, _map.Bounds.Width - _inline.BorderThickness.Left), double.PositiveInfinity));
        _inline.Height = child.DesiredSize.Height * progress;
        _inline.Opacity = progress;
        _slide.Y = -8 * (1 - progress);
    }

    private void FinishMotion()
    {
        _motion?.Dispose();
        _motion = null;
        _seam = false;
        if (_leaving)
        {
            _active!.SetActive(false);
            _active = null;
            SetHighlight(null);
            _leaving = false;
        }
        _inline.IsVisible = _active is not null;
        _inline.Height = double.NaN;
        _inline.Opacity = _inline.IsVisible ? 1 : 0;
        _slide.Y = 0;
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (!_map.IsKeyboardFocusWithin) { return; }
        _keyboard = true;
        if (e.Key is Key.Enter or Key.Space && e.Source is Button { DataContext: MemoryCoverageSegmentViewModel })
        {
            _details?.ClearHover();
        }
        else if (e.Key == Key.Escape && _active is { } active && !_leaving)
        {
            if (_owner.ReducedMotion) { Close(); }
            else { Reveal(false); }
            _ = active.Button.Focus(NavigationMethod.Directional);
            e.Handled = true;
        }
        else if (_lines.IsKeyboardFocusWithin && e.Key is Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End)
        {
            int index = _entries.FindIndex(static entry => entry.Button.IsFocused);
            _ = _entries[OutputLayoutVisuals.NavigationIndex(e.Key, index, _entries.Count)].Button.Focus(NavigationMethod.Directional);
            e.Handled = true;
        }
    }

    internal void RefreshMotion()
    {
        if (_owner.ReducedMotion) { FinishMotion(); }
        _owner.Classes.Set("reducedMotion", _owner.ReducedMotion);
        foreach (Control control in _owner.GetVisualDescendants().OfType<Control>())
        {
            control.Classes.Set("reducedMotion", _owner.ReducedMotion);
        }
    }

    internal static OutputLayoutDisplayRange? DisplayScale(OutputLayoutPanelModel model)
    {
        OutputLayoutDisplayRange[] ranges = [.. model.Segments.Select(OutputLayoutPanelModel.RangeFor).OfType<OutputLayoutDisplayRange>()];
        string[] spaces = [.. model.Segments.Concat(model.RowSegments)
            .Concat(model.FocusLanes.SelectMany(static lane => lane.Ranges))
            .Select(OutputLayoutPanelModel.RangeFor).OfType<OutputLayoutDisplayRange>()
            .Select(static range => range.Space).Distinct(StringComparer.Ordinal)];
        return ranges.Length > 0 && spaces.Length == 1
            ? new(spaces[0], ranges.Min(static range => range.Start), ranges.Max(static range => range.EndExclusive))
            : null;
    }

    private void ArrangeMap()
    {
        if (!_map.IsVisible || _displayedModel is not { } model || DisplayScale(model) is not { } scale) { return; }
        double width = _bar.Bounds.Width;
        if (width <= 0) { return; }
        for (int i = 0; i < _bar.Children.Count; i++)
        {
            Control block = _bar.Children[i];
            OutputLayoutDisplayRange range = OutputLayoutPanelModel.RangeFor((MemoryCoverageSegmentViewModel)block.DataContext!)!;
            OutputLayoutArea? area = model.ByFile ? model.DisplayAreas[i] : null;
            OutputLayoutVisuals.Place(block, width, scale.Length, area?.DisplayOffset ?? (range.Start - scale.Start),
                area?.Length ?? range.Length);
        }

        // Lines keep their byte positions. Move only the labels, wrapping when a row cannot fit.
        const double gap = 6;
        double used = 0, next = 0, top = 14;
        int first = 0;
        for (int i = 0; i < _entries.Count; i++)
        {
            Entry entry = _entries[i];
            for (int j = 0; j < entry.Lines.Count; j++)
            {
                MemoryFocusLaneViewModel band = entry.Row.Bands[j];
                OutputLayoutArea? area = model.ByFile ? entry.Row.Area : null;
                Border hit = entry.Lines[j];
                double left = OutputLayoutVisuals.Pixels(width, area?.DisplayOffset ?? (band.Start - scale.Start), scale.Length);
                double span = OutputLayoutVisuals.Pixels(width, area?.Length ?? (band.EndExclusive - band.Start), scale.Length);
                hit.Width = Math.Max(2, span);
                Canvas.SetLeft(hit, Math.Clamp(left, 0, Math.Max(0, width - hit.Width)));
            }
            Button button = entry.Button;
            button.MaxWidth = width;
            button.Measure(Size.Infinity);
            double size = button.DesiredSize.Width;
            if (used > 0 && used + size > width)
            {
                AlignRight(first, i, top);
                first = i;
                top += 34;
                used = next = 0;
            }
            double x = Math.Max(next, Canvas.GetLeft(entry.Lines[0]) + ((entry.Lines[0].Width - size) / 2));
            Canvas.SetLeft(button, x);
            Canvas.SetTop(button, top);
            used += size + gap;
            next = x + size + gap;
        }
        AlignRight(first, _entries.Count, top);
        _lines.Height = top + 34;

        void AlignRight(int start, int end, double y)
        {
            double edge = width;
            for (int i = end - 1; i >= start; i--)
            {
                Entry entry = _entries[i];
                double size = entry.Button.DesiredSize.Width;
                double left = Math.Min(Canvas.GetLeft(entry.Button), edge - size);
                Canvas.SetLeft(entry.Button, left);
                edge = left - gap;
                Canvas.SetLeft(entry.Connector, left + ((size - entry.Connector.Width) / 2));
                Canvas.SetTop(entry.Connector, y + 24);
            }
        }
    }

    internal sealed record FocusAnchor(OutputLayoutRowIdentity? Key, string Role);

    private sealed class Entry(OutputLayoutRowIdentity key, OutputLayoutPanelRow row, string title)
    {
        internal OutputLayoutRowIdentity Key { get; } = key;
        internal OutputLayoutPanelRow Row { get; } = row;
        internal string Title { get; } = title;
        internal OutputLayoutDisclosureButton Button { get; set; } = null!;
        internal List<Border> Lines { get; } = [];
        internal Border Connector { get; } = new() { Width = 2, Height = 10, Classes = { "outputLayoutLine" }, IsHitTestVisible = false };

        internal void SetActive(bool value)
        {
            Connector.IsVisible = value;
            Button.Classes.Set("active", value);
            Button.NotifyExpansion(value);
        }
    }
}
