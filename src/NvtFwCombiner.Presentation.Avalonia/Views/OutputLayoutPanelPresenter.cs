// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.LogicalTree;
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
    private readonly Canvas _rowTargets;
    private readonly List<(Entry Entry, Border Block)> _rowBlocks = [];
    private readonly Border _inline;
    private readonly StackPanel _mapping;
    private readonly Expander _context;
    private readonly List<Entry> _entries = [];
    private readonly TimeProvider _clock;
    private readonly TranslateTransform _slide = new();
    private ITimer? _motion;
    private bool _leaving;
    private OutputLayoutPanelModel? _displayedModel;
    private Entry? _active;
    private OutputLayoutDetails? _details;
    private readonly Dictionary<OutputLayoutPanelRow, Entry> _rowEntries = [];
    private (OutputLayoutRowIdentity Key, IReadOnlyList<OutputLayoutRowIdentity> Path, bool Technical)? _pending;
    private FocusAnchor? _pendingFocus;
    private FocusAnchor? _activation;

    internal OutputLayoutPanelPresenter(OutputLayoutPanel owner, TimeProvider clock)
    {
        _clock = clock;
        _owner = owner;
        _owner.Focusable = true;
        KeyboardNavigation.SetIsTabStop(_owner, false);
        _map = Find<StackPanel>("LayoutMap");
        _bar = Find<Canvas>("LayoutBar");
        _lines = Find<Canvas>("LayoutLines");
        _rowTargets = Find<Canvas>("LayoutRowTargets");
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
        Rebuild();
    }

    private void OutsideTouch(object? sender, PointerPressedEventArgs e)
    {
        if (e.Pointer.Type == PointerType.Touch && _active is not null &&
            e.Source is Visual target && !target.GetVisualAncestors().Prepend(target).Any(visual => visual == _map || visual == _mapping))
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
        if (!_leaving && _active is not null && _details is not null)
        {
            _pending = (_active.Key, _details.Path, _details.Technical.IsExpanded);
        }
        Close();
        _details = null;
        _inline.Child = null;
        _lines.Children.Clear();
        _rowTargets.Children.Clear();
        _rowBlocks.Clear();
        if (_inline.Parent is Panel parent) { _ = parent.Children.Remove(_inline); }
        _map.Children.Add(_inline);
        _mapping.Children.Clear();
        _entries.Clear();
        _rowEntries.Clear();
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
            _displayedModel = model;
            if (_pending is { } previous)
            {
                foreach (OutputLayoutRowIdentity key in previous.Path.Reverse().Append(previous.Key))
                {
                    Entry? restored = _rowEntries.Values.FirstOrDefault(entry => entry.Key == key ||
                        FindPath(entry.Row.Children, key) is not null);
                    if (restored is null) { continue; }
                    Open(restored, FindPath(restored.Row.Children, key) ?? previous.Path, previous.Technical);
                    break;
                }
            }
        }
        else { _bar.Children.Clear(); _displayedModel = model; }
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
        Dispatcher.UIThread.Post(() =>
        {
            if (!ReferenceEquals(model, _owner.Model)) { return; }
            _owner.UpdateLayout();
            Control? target = focus.Role == "bank"
                ? bankSlot.GetVisualDescendants().OfType<RadioButton>().FirstOrDefault(static button => button.IsChecked == true)
                : _owner.GetVisualDescendants().OfType<Button>().FirstOrDefault(button =>
                    button.Focusable && button.IsEffectivelyVisible && Equals(button.Tag, focus));
            _ = (target ?? (Control?)_active?.Button ?? _owner).Focus(NavigationMethod.Tab);
        }, DispatcherPriority.Loaded);
    }

    private void AddMapping(OutputLayoutPanelRow row)
    {
        OutputLayoutRowIdentity key = row.Area is { } area
            ? new(null, null, null, null, area.Input.SourceSlotId, null) : OutputLayoutRowIdentity.For(row.Primary);
        Entry entry = new(key, row);
        entry.Header = new OutputLayoutDisclosureButton(() => _active == entry, value =>
        {
            if (value) { Open(entry); }
            else { Close(); }
        })
        {
            Content = OutputLayoutVisuals.Row(_owner, row.Title, row.AddressLabel, row.Size, row.Primary),
            Classes = { "hexChangedBlockRow", "outputLayoutMappingButton" },
            DataContext = row,
            Tag = new FocusAnchor(key, "row"),
            Command = new RelayCommand(() => Toggle(entry)),
        };
        entry.Button = entry.Header;
        entry.Container = OutputLayoutVisuals.Stack("NfcSpace2");
        entry.Container.Children.Add(entry.Header);
        entry.Frame = OutputLayoutVisuals.RowFrame(entry.Container, row);
        string states = string.Join(" · ", row.Members.Select(Text.Badge).Where(static value => value.Length > 0).Distinct());
        if (states.Length == 0) { states = Text.State(row.Group, _owner.Model!.WriteDisposition); }
        TextBlock badge = entry.Header.GetLogicalDescendants().OfType<TextBlock>().First(text => text.Classes.Contains("outputLayoutBadge"));
        badge.Text = states;
        OutputLayoutVisuals.Name(entry.Frame, $"{row.Title}. {row.AddressLabel}. {row.Size}. {states}. {row.Primary.AccessibleDetail}", "OutputLayout.Mapping");
        OutputLayoutVisuals.Name(entry.Header, $"{row.Title}. {row.AddressLabel}. {row.Size}. {states}", $"OutputLayout.Row.{_rowEntries.Count}");
        _rowEntries.Add(row, entry);
        _mapping.Children.Add(entry.Frame);
    }

    private static IReadOnlyList<OutputLayoutRowIdentity>? FindPath(
        IReadOnlyList<MemoryCoverageSegmentViewModel> nodes, OutputLayoutRowIdentity key)
    {
        foreach (MemoryCoverageSegmentViewModel node in nodes)
        {
            OutputLayoutRowIdentity identity = OutputLayoutRowIdentity.For(node);
            if (identity == key) { return [identity]; }
            if (FindPath(node.ExpandableParts, key) is { } path) { return [identity, .. path]; }
        }
        return null;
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
                added.PointerPressed += (_, e) =>
                {
                    if ((e.Pointer.Type == PointerType.Touch || e.GetCurrentPoint(added).Properties.IsLeftButtonPressed) && added.DataContext is MemoryCoverageSegmentViewModel member)
                    {
                        Entry? target = _rowEntries.Values.FirstOrDefault(entry => entry.Row.Contains(member));
                        if (target is not null) { Toggle(target); e.Handled = true; }
                    }
                };
                _bar.Children.Add(added);
            }
            var block = (Border)_bar.Children[i];
            block.DataContext = segment;
            block.IsHitTestVisible = segment.ContentRole != MemoryContentRole.Unmapped && _rowEntries.Values.Any(entry =>
                entry.Row.Contains(segment));
            OutputLayoutPanelRow? area = model.ByFile ? model.Rows[i] : null;
            if (block.Child is Panel content)
            {
                content.Children[0].DataContext = segment;
                if (content.Children[^1] is TextBlock label) { label.Text = area?.Title ?? segment.DisplayTitle; }
            }
            OutputLayoutVisuals.Name(block, area is null ? segment.AccessibleDetail : $"{area.Title}. {area.AddressLabel}. {area.Size}",
                $"OutputLayout.Block.{i}");
        }

        // Replace publishes coarse overview fills separately from its existing physical rows.
        // Paint those row targets at their own coordinates above the retained overview.
        foreach (Entry entry in _rowEntries.Values.Where(entry => !blocks.Any(entry.Row.Contains)))
        {
            foreach (MemoryCoverageSegmentViewModel member in entry.Row.Members)
            {
                Border target = OutputLayoutVisuals.Block(_owner, member);
                target.PointerPressed += (_, e) =>
                {
                    if (e.Pointer.Type == PointerType.Touch || e.GetCurrentPoint(target).Properties.IsLeftButtonPressed)
                    {
                        Toggle(entry);
                        e.Handled = true;
                    }
                };
                OutputLayoutVisuals.Name(target, $"{entry.Row.Title}. {entry.Row.AddressLabel}. {entry.Row.Size}",
                    $"OutputLayout.RowBlock.{_rowBlocks.Count}");
                _rowBlocks.Add((entry, target));
                _rowTargets.Children.Add(target);
            }
        }

        foreach (OutputLayoutPanelRow row in model.Rows.Where(static row => row.Bands.Count > 0).DistinctBy(static row => row.Bands[0]))
        {
            MemoryFocusLaneViewModel lane = row.Bands[0];
            bool endpoint = model.FocusLanes.Contains(lane);
            string title = endpoint ? lane.PositionLabel : row.Title;
            string label = endpoint ? title : model.MappingNumber(row.Primary) ?? title;
            AddEntry(row, title, label, endpoint ? lane.RangeLabel : row.AddressLabel);
        }
        _lines.IsVisible = _entries.Count > 0;
    }

    private bool CanReuseBlock(Control block, MemoryCoverageSegmentViewModel segment, OutputLayoutPanelModel model)
    {
        var old = (MemoryCoverageSegmentViewModel)block.DataContext!;
        return OutputLayoutRowIdentity.For(old) == OutputLayoutRowIdentity.For(segment) &&
            old.IsPrimaryContent == segment.IsPrimaryContent && old.FillRole == segment.FillRole && old.ContentRole == segment.ContentRole &&
            OutputLayoutPanelRow.GroupFor(old) == OutputLayoutPanelRow.GroupFor(segment) &&
            _displayedModel!.MappingFillBrushKey(old) == model.MappingFillBrushKey(segment);
    }

    private void AddEntry(OutputLayoutPanelRow row, string title, string label, string ranges)
    {
        Entry entry = _rowEntries[row];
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
            Tag = new FocusAnchor(entry.Key, "line"),
            DataContext = row,
            Command = new RelayCommand(() => Toggle(entry)),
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
            target.AddHandler(InputElement.PointerPressedEvent, (_, e) =>
            {
                if (e.Pointer.Type == PointerType.Touch || (target is not Button && e.GetCurrentPoint(target).Properties.IsLeftButtonPressed))
                {
                    Toggle(entry);
                    e.Handled = true;
                }
            }, RoutingStrategies.Tunnel);
        }
    }

    private void Toggle(Entry entry)
    {
        _activation = Focused?.Tag as FocusAnchor ?? new(entry.Key, "row");
        if (_active == entry) { Close(); }
        else { Open(entry); }
        Position(entry.Header, _active == entry ? _details!.FirstContent : entry.Header);
    }

    private void Open(Entry entry, IReadOnlyList<OutputLayoutRowIdentity>? selected = null, bool expanded = false)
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
            _details = new(_owner, Text, RefreshSelection, Position);
            _inline.Child = _details.Root;
            _details.Root.RenderTransform = _slide;
        }
        _details.Show(entry.Row, selected, expanded);
        if (_inline.Parent is Panel previous) { _ = previous.Children.Remove(_inline); }
        entry.Container.Children.Add(_inline);
        RefreshSelection();
        if (!_inline.IsVisible || _leaving) { Reveal(true); }
    }

    private void RefreshSelection()
    {
        foreach (Entry entry in _rowEntries.Values)
        {
            bool active = entry == _active;
            entry.Frame.Classes.Set("active", active);
            entry.Frame.Classes.Set("inner", active && _details?.HasOpenChild != true);
            OutputLayoutVisuals.Mask(entry.Frame, _active is not null && !active &&
                !entry.Row.Members.Any(_owner.Model!.HasProblem));
        }
        foreach (Border block in _bar.Children.Cast<Border>())
        {
            var member = (MemoryCoverageSegmentViewModel)block.DataContext!;
            bool active = _active?.Row.Contains(member) == true;
            block.Classes.Set("active", active);
            OutputLayoutVisuals.Mask(block, _active is not null && !active && !_owner.Model!.HasProblem(member));
        }
        foreach ((Entry entry, Border block) in _rowBlocks)
        {
            bool active = entry == _active;
            block.Classes.Set("active", active);
            OutputLayoutVisuals.Mask(block, _active is not null && !active && !entry.Row.Members.Any(_owner.Model!.HasProblem));
        }
        ArrangeMap();
    }

    private void Position(Control row, Control first)
    {
        Dispatcher.UIThread.Post(() =>
        {
            _owner.UpdateLayout();
            ScrollViewer? scroll = _owner.GetVisualAncestors().OfType<ScrollViewer>().FirstOrDefault();
            if (scroll is null || row.TranslatePoint(default, scroll) is not { } top ||
                first.TranslatePoint(new Point(0, first.Bounds.Height), scroll) is not { } bottom) { return; }
            double available = scroll.Viewport.Height;
            if (TopLevel.GetTopLevel(_owner)?.FindControl<StackPanel>("CompositionBuildActionRail") is { IsVisible: true } rail &&
                rail.TranslatePoint(default, scroll) is { } railTop) { available = Math.Min(available, railTop.Y); }
            double delta = bottom.Y > available ? Math.Min(bottom.Y - available, Math.Max(0, top.Y)) : Math.Min(0, top.Y);
            scroll.Offset = new Vector(scroll.Offset.X, Math.Clamp(scroll.Offset.Y + delta, 0, Math.Max(0, scroll.Extent.Height - scroll.Viewport.Height)));
        }, DispatcherPriority.Loaded);
    }

    private void Close()
    {
        if (_active is null) { return; }
        _leaving = true;
        FinishMotion();
    }

    private void Reveal(bool open)
    {
        _motion?.Dispose();
        _leaving = !open;
        _inline.IsVisible = true;
        if (_owner.ReducedMotion && open) { FinishMotion(); return; }

        double from = _inline.Opacity;
        double to = open ? 1 : 0;
        int duration = open ? 120 : 105;
        long start = _clock.GetTimestamp();
        var ease = new CubicEaseOut();
        bool animate = !_owner.ReducedMotion;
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
        if (_leaving)
        {
            _active!.SetActive(false);
            _active = null;
            RefreshSelection();
            _leaving = false;
        }
        _inline.IsVisible = _active is not null;
        _inline.Height = double.NaN;
        _inline.Opacity = _inline.IsVisible ? 1 : 0;
        _slide.Y = 0;
        if (_active is { } active && _details is not null) { Position(active.Header, _details.FirstContent); }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (!_owner.IsKeyboardFocusWithin) { return; }
        if (e.Key == Key.Escape && _details?.Technical.IsExpanded == true && _details.Technical.Root.IsKeyboardFocusWithin)
        {
            _details.Technical.SetExpanded(false);
            _ = _details.Technical.Header.Focus(NavigationMethod.Directional);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && _active is { } active && !_leaving)
        {
            if (_owner.ReducedMotion) { Close(); }
            else { Reveal(false); }
            Button? target = _owner.GetVisualDescendants().OfType<Button>().FirstOrDefault(button =>
                button.IsEffectivelyVisible && button.Focusable && Equals(button.Tag, _activation));
            _ = (target ?? active.Header).Focus(NavigationMethod.Directional);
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
            PlaceBlock(block, area?.DisplayOffset ?? (range.Start - scale.Start), area?.Length ?? range.Length);
        }
        foreach ((Entry _, Border block) in _rowBlocks)
        {
            OutputLayoutDisplayRange range = OutputLayoutPanelModel.RangeFor((MemoryCoverageSegmentViewModel)block.DataContext!)!;
            PlaceBlock(block, range.Start - scale.Start, range.Length);
        }

        void PlaceBlock(Control block, long offset, long sizeInBytes)
        {
            OutputLayoutVisuals.Place(block, width, scale.Length, offset, sizeInBytes);
            bool active = block.Classes.Contains("active");
            block.Height = active ? 42 : 34;
            Canvas.SetTop(block, active ? -4 : 0);
            block.ZIndex = active ? 2 : 0;
            if (block is not Border { Child: Panel content } || content.Children.LastOrDefault() is not TextBlock label) { return; }
            label.IsVisible = true;
            if (active) { label.Text = _active!.Row.Title; }
            label.Measure(Size.Infinity);
            if (active)
            {
                double size = Math.Min(width, Math.Max(block.Width, label.DesiredSize.Width + 18));
                Canvas.SetLeft(block, Math.Clamp(Canvas.GetLeft(block) - ((size - block.Width) / 2), 0, Math.Max(0, width - size)));
                block.Width = size;
            }
            label.IsVisible = label.DesiredSize.Width <= block.Width;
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

    private sealed class Entry(OutputLayoutRowIdentity key, OutputLayoutPanelRow row)
    {
        internal OutputLayoutRowIdentity Key { get; } = key;
        internal OutputLayoutPanelRow Row { get; } = row;
        internal OutputLayoutDisclosureButton Button { get; set; } = null!;
        internal OutputLayoutDisclosureButton Header { get; set; } = null!;
        internal StackPanel Container { get; set; } = null!;
        internal Border Frame { get; set; } = null!;
        internal List<Border> Lines { get; } = [];
        internal Border Connector { get; } = new() { Width = 2, Height = 10, Classes = { "outputLayoutLine" }, IsHitTestVisible = false };

        internal void SetActive(bool value)
        {
            Connector.IsVisible = value;
            Button.Classes.Set("active", value);
            Button.NotifyExpansion(value);
            if (Header != Button) { Header.NotifyExpansion(value); }
        }
    }
}
