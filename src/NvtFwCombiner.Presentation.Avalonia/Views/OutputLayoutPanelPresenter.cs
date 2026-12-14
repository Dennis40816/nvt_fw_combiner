// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Automation;
using Avalonia.Automation.Peers;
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
    private readonly Canvas _bar;
    private readonly Canvas _pins;
    private readonly Dictionary<EntryKey, Entry> _entries = [];
    private readonly Dictionary<OutputLayoutGroupKind, OutputLayoutDisclosure> _groups = [];
    private (Dictionary<EntryKey, (bool Expanded, bool Technical)> Rows,
        Dictionary<OutputLayoutGroupKind, bool> Groups)? _pendingExpansion;
    private readonly Dictionary<OutputLayoutDisclosure, Border> _pinClusters = [];
    private EntryKey? _hovered;
    private readonly HashSet<EntryKey> _clusterEmphasis = [];
    private readonly Dictionary<CtrlRamZoomBar, IReadOnlyList<EntryKey>> _zoomEmphasis = [];
    private OutputLayoutPanelModel? _displayedModel;
    private OutputLayoutPanelModel? _arrangedPinModel;
    private double _arrangedPinWidth = double.NaN;
    private FocusAnchor? _pendingFocus;

    internal OutputLayoutPanelPresenter(OutputLayoutPanel owner)
    {
        _owner = owner;
        _owner.Focusable = true;
        KeyboardNavigation.SetIsTabStop(_owner, false);
        _bar = Find<Canvas>("LayoutBar");
        _pins = Find<Canvas>("LayoutPins");
        _bar.SizeChanged += (_, _) => ArrangeMap();
        _pins.SizeChanged += (_, _) => ArrangeMap();
        _owner.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Bubble);
        _owner.GotFocus += (_, _) => RefreshHighlight();
        _owner.LostFocus += (_, _) => RefreshHighlight();
        _owner.Loaded += (_, _) => ArrangeMap();
        Rebuild();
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
        FocusAnchor? focus = Focused?.Tag as FocusAnchor ?? _pendingFocus;
        bool hadFocus = _owner.IsKeyboardFocusWithin || _pendingFocus is not null;
        Dictionary<EntryKey, (bool Expanded, bool Technical)> previous = _pendingExpansion?.Rows ?? _entries.ToDictionary(static pair => pair.Key,
            static pair => (Expanded: pair.Value.Disclosure.IsExpanded, Technical: pair.Value.Technical?.IsExpanded == true));
        Dictionary<OutputLayoutGroupKind, bool> groups = _pendingExpansion?.Groups ?? _groups.ToDictionary(static pair => pair.Key, static pair => pair.Value.IsExpanded);
        _pendingExpansion = _owner.Model is { AwaitingInspection: true } ? (previous, groups) : null;
        _entries.Clear();
        _groups.Clear();
        _pinClusters.Clear();
        _hovered = null;
        _clusterEmphasis.Clear();
        _zoomEmphasis.Clear();
        _pins.Children.Clear();
        _arrangedPinModel = null;
        _arrangedPinWidth = double.NaN;
        Find<StackPanel>("LayoutPinGroups").Children.Clear();
        Find<StackPanel>("LayoutGroups").Children.Clear();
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
        Expander context = Find<Expander>("LayoutContext");
        context.Header = Text.Shell.MemoryProcessingDetailsLabel;
        context.IsVisible = summary.IsVisible || range.IsVisible;
        BuildNotice(model?.Notice);
        if (model is { CanShowMap: true })
        {
            BuildGroups(model, previous, groups);
            RefreshMap(model);
        }
        else
        {
            _bar.Children.Clear();
            Find<StackPanel>("LayoutMap").IsVisible = false;
            Find<TextBlock>("LayoutScaleUnavailable").IsVisible = false;
        }
        _displayedModel = model;
        ArrangeMap();
        RefreshMotion();
        if (hadFocus)
        {
            _pendingFocus = focus;
            if (focus?.Role == "bank" && model?.Bank is not null)
            {
                // ContentControl attaches the replacement selector during layout, after this publication.
                Dispatcher.UIThread.Post(() =>
                {
                    if (!ReferenceEquals(model, _owner.Model)) { return; }
                    _owner.UpdateLayout();
                    RadioButton? selected = bankSlot.GetVisualDescendants().OfType<RadioButton>()
                        .FirstOrDefault(static button => button.IsChecked == true);
                    if (selected is not null) { _ = selected.Focus(NavigationMethod.Directional); }
                    _pendingFocus = null;
                }, DispatcherPriority.Loaded);
                return;
            }
            Control? replacement = focus is null ? null : _owner.GetVisualDescendants().OfType<Control>()
                .FirstOrDefault(control => Equals(control.Tag, focus) && control.Focusable &&
                    (focus.Role != "bank" || control is RadioButton { IsChecked: true }));
            if (replacement is null && focus?.Key is { } key && _entries.TryGetValue(key, out Entry? surviving))
            {
                replacement = surviving.Disclosure.Header;
            }
            if (replacement is not null) { RevealParents(replacement); _ = replacement.Focus(NavigationMethod.Tab); }
            else { _ = _owner.Focus(); }
            _pendingFocus = null;
        }
    }

    private void BuildGroups(OutputLayoutPanelModel model, Dictionary<EntryKey, (bool Expanded, bool Technical)> previous,
        Dictionary<OutputLayoutGroupKind, bool> groups)
    {
        foreach (OutputLayoutGroupKind kind in Enum.GetValues<OutputLayoutGroupKind>())
        {
            OutputLayoutPanelRow[] rows = [.. model.Rows.Where(row => row.Group == kind)];
            if (rows.Length == 0) { continue; }
            StackPanel body = OutputLayoutVisuals.Stack("NfcSpace4");
            foreach (OutputLayoutPanelRow row in rows) { body.Children.Add(BuildRow(row, previous).Disclosure.Root); }
            Grid header = OutputLayoutVisuals.Grid("Auto,*,Auto");
            header.Children.Add(OutputLayoutVisuals.Swatch(_owner, rows[0].Members[0], neutral: kind != OutputLayoutGroupKind.Kept));
            string groupTitle = GroupTitle(kind, model);
            TextBlock title = OutputLayoutVisuals.Text(groupTitle, "bodyEmphasisText");
            Grid.SetColumn(title, 1);
            header.Children.Add(title);
            TextBlock count = OutputLayoutVisuals.Text(FormattableString.Invariant($"{rows.Sum(static row => row.Members.Count)}"), "captionText");
            count.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(count, 2);
            header.Children.Add(count);
            var group = new OutputLayoutDisclosure(header, body, groupTitle, $"OutputLayout.Group.{kind}",
                groups.GetValueOrDefault(kind, kind is not (OutputLayoutGroupKind.NotWritten or OutputLayoutGroupKind.Kept)), chevronFirst: true);
            group.Header.Tag = new FocusAnchor(null, kind, "group");
            _groups.Add(kind, group);
            StackPanel container = OutputLayoutVisuals.Stack();
            container.Children.Add(new Border { Classes = { "outputLayoutDivider" } });
            container.Children.Add(group.Root);
            Find<StackPanel>("LayoutGroups").Children.Add(container);
        }
    }

    private string GroupTitle(OutputLayoutGroupKind kind, OutputLayoutPanelModel model)
    {
        string title = Text.Group(kind, model.WriteDisposition);
        if (kind != OutputLayoutGroupKind.Write) { return title; }
        string[] positions = [.. model.LaneLinks.Select(static link => link.Lane.PositionLabel)
            .Where(static label => !string.IsNullOrWhiteSpace(label) && label != "•")
            .Distinct(StringComparer.Ordinal)];
        return positions.Length == 1 ? $"{title} · {positions[0]}" : title;
    }

    private Entry BuildRow(OutputLayoutPanelRow row, Dictionary<EntryKey, (bool Expanded, bool Technical)> previous)
    {
        EntryKey key = RowKey(row);
        MemoryCoverageSegmentViewModel segment = row.Members[0];
        StackPanel body = OutputLayoutVisuals.Stack();
        OutputLayoutDisclosure? technical = null;
        OutputLayoutPanelModel model = _owner.Model!;
        OutputLayoutPreparedLaneLink? laneLink = row.Members.Count == 1
            ? model.LaneLinks.FirstOrDefault(link => MatchesRowLink(segment, link.Row))
            : null;
        CtrlRamZoomBar? zoom = laneLink?.Zoom is { } zoomData
            ? new CtrlRamZoomBar
            {
                Data = zoomData,
                Labels = _owner.Labels ?? model.Text,
                SelectedIndex = Array.FindIndex(laneLink.Lane.Ranges.ToArray(), range => MatchesRowLink(segment, OutputLayoutRowIdentity.For(range))),
            }
            : null;
        if (row.Members.Count > 1)
        {
            body.Children.Add(BuildSmallBlockBar(row));
            for (int index = 0; index < row.Members.Count; index++)
            {
                MemoryCoverageSegmentViewModel member = row.Members[index];
                var child = new OutputLayoutPanelRow(row.FirstPin + index, [member], row.Group,
                    model.RangeFor(member)!, model.MappingLabel([member]));
                body.Children.Add(OutputLayoutVisuals.Indent(BuildRow(child, previous).Disclosure.Root));
            }
        }
        else
        {
            var details = new OutputLayoutDetails(_owner, Text, key, segment,
                previous.GetValueOrDefault(key).Technical, zoom);
            body.Children.Add(details.Root);
            technical = details.Technical;
        }
        if (laneLink is not null && zoom is not null)
        {
            WireZoom(zoom, laneLink, key);
        }
        Grid header = OutputLayoutVisuals.MarkerGrid("10,*,Auto");
        Control marker = OutputLayoutVisuals.Pin(row.PinLabel);
        // A range without a mapping keeps the column so names stay aligned.
        marker.Opacity = row.PinLabel.Length > 0 ? 1 : 0;
        header.Children.Add(marker);
        Control swatch = OutputLayoutVisuals.Swatch(_owner, segment);
        Grid.SetColumn(swatch, 1);
        header.Children.Add(swatch);
        StackPanel labels = OutputLayoutVisuals.Stack("NfcSpace2");
        string title = row.Members.Count == 1 ? (model.MappingTitle(segment) ?? segment.DisplayTitle)
            : (model.MarksMappings && row.Group == OutputLayoutGroupKind.Write)
                ? string.Join(" / ", row.Members.Select(member => model.MappingTitle(member) ?? member.DisplayTitle)
                    .Distinct(StringComparer.Ordinal)) : Text.SmallBlocks(row.Members.Count);
        labels.Children.Add(OutputLayoutVisuals.Text(title, "bodyEmphasisText"));
        labels.Children.Add(OutputLayoutVisuals.Text(row.AddressLabel, "technicalValue"));
        Grid.SetColumn(labels, 2);
        header.Children.Add(labels);
        string states = string.Join(" · ", row.Members.Select(Text.Badge).Where(static state => state.Length > 0).Distinct());
        TextBlock badge = OutputLayoutVisuals.Text(states, "outputLayoutBadge");
        badge.VerticalAlignment = VerticalAlignment.Center;
        MemoryDiagnosticSeverity severity = row.Members.Max(static member => member.DiagnosticSeverity);
        badge.Classes.Set("warning", severity == MemoryDiagnosticSeverity.Warning);
        badge.Classes.Set("error", severity == MemoryDiagnosticSeverity.Error);
        badge.IsVisible = !string.IsNullOrEmpty(badge.Text);
        Grid.SetColumn(badge, 3);
        header.Children.Add(badge);
        var highlight = new Border { Classes = { "outputLayoutRow" }, Child = header };
        string accessible = row.Members.Count == 1 ? segment.AccessibleDetail :
            $"{Text.SmallBlocks(row.Members.Count)}. {string.Join(". ", row.Members.Select(static member => member.AccessibleDetail))}";
        var disclosure = new OutputLayoutDisclosure(highlight, body,
            row.PinLabel.Length > 0 ? $"{row.PinLabel}. {accessible}" : accessible,
            $"OutputLayout.Row.{row.Id}", previous.GetValueOrDefault(key).Expanded);
        disclosure.Header.DataContext = row;
        disclosure.Header.Tag = new FocusAnchor(key, null, "row");
        var entry = new Entry(key, row, disclosure, technical, highlight);
        _entries.Add(key, entry);
        WireHover(disclosure.Root, key);
        return entry;
    }

    private void WireZoom(CtrlRamZoomBar zoom, OutputLayoutPreparedLaneLink laneLink, EntryKey ownerKey)
    {
        zoom.PropertyChanged += (_, change) =>
        {
            if (change.Property != CtrlRamZoomBar.SelectedIndexProperty &&
                change.Property != CtrlRamZoomBar.HoveredIndexProperty)
            {
                return;
            }
            int index = change.Property == CtrlRamZoomBar.HoveredIndexProperty && zoom.HoveredIndex >= 0
                ? zoom.HoveredIndex : zoom.SelectedIndex;
            Entry[] targets = index >= 0 && index < laneLink.Lane.Ranges.Count
                ? FindExactEntries(laneLink.Lane.Ranges[index])
                : [];
            _zoomEmphasis[zoom] = [.. targets.Select(static target => target.Key)];
            if (change.Property == CtrlRamZoomBar.SelectedIndexProperty)
            {
                foreach (Entry target in targets)
                {
                    RevealParents(target.Disclosure.Header);
                    target.Disclosure.SetExpanded(true);
                }
            }
            RefreshHighlight();
        };
        zoom.AddHandler(InputElement.KeyDownEvent, (_, args) =>
        {
            if (args.Key == Key.Escape && zoom.ClearSelection())
            {
                _ = _entries[ownerKey].Disclosure.Header.Focus(NavigationMethod.Directional);
                args.Handled = true;
            }
        }, RoutingStrategies.Tunnel);
    }

    private Border BuildSmallBlockBar(OutputLayoutPanelRow row)
    {
        var bar = new Canvas { Height = 10, ClipToBounds = true };
        OutputLayoutDisplayRange[] ranges = [.. row.Members.Select(member => _owner.Model!.RangeFor(member)!)];
        foreach (MemoryCoverageSegmentViewModel member in row.Members)
        {
            bar.Children.Add(new Border { Child = OutputLayoutVisuals.Fill(_owner, member), IsHitTestVisible = false, Height = 10 });
        }
        bar.SizeChanged += (_, _) =>
        {
            for (int index = 0; index < ranges.Length; index++)
            {
                OutputLayoutDisplayRange range = ranges[index];
                OutputLayoutVisuals.Place(bar.Children[index], bar.Bounds.Width, row.Range.Length, range.Start - row.Range.Start, range.Length);
            }
        };
        return new Border { Child = bar, Classes = { "outputLayoutLocalBar" }, ClipToBounds = true };
    }

    private void RefreshMap(OutputLayoutPanelModel model)
    {
        OutputLayoutVisuals.Name(_bar, $"{Text.Title}. {model.RangeLabel}", "OutputLayout.Bar");
        AutomationProperties.SetAccessibilityView(_bar, AccessibilityView.Content);
        MemoryCoverageSegmentViewModel[] railSegments = [.. model.Segments.Concat(
            model.LaneLinks.SelectMany(static link => link.Lane.Ranges).SelectMany(static range => range.Parts))
            .DistinctBy(OutputLayoutRowIdentity.For)];
        var blocks = new List<(MemoryCoverageSegmentViewModel Segment, EntryKey? Key)>(railSegments.Length);
        bool reuse = _displayedModel?.MarksMappings == model.MarksMappings;
        foreach (MemoryCoverageSegmentViewModel segment in railSegments)
        {
            if (model.RangeFor(segment) is not { } outer) { continue; }
            Entry? entry = null;
            if (segment.IsPrimaryContent)
            {
                entry = _entries.Values.FirstOrDefault(item => item.Row.Members.Any(member =>
                    member.Parts.Contains(segment)));
                // A listed row with no block of its own keeps the larger block that contains it.
                entry ??= _entries.Values.FirstOrDefault(item => item.Row.Members.Any(member =>
                    !member.Parts.Intersect(railSegments).Any() &&
                    model.RangeFor(member) is { } row && row.Space == outer.Space &&
                    row.Start >= outer.Start && row.EndExclusive <= outer.EndExclusive));
            }
            // A block's input handlers capture its original row key.
            if (reuse)
            {
                reuse = blocks.Count < _bar.Children.Count &&
                    CanReuseBlock(_bar.Children[blocks.Count], segment, entry?.Key, model);
            }
            blocks.Add((segment, entry?.Key));
        }

        reuse &= _bar.Children.Count == blocks.Count;
        if (!reuse) { _bar.Children.Clear(); }
        for (int index = 0; index < blocks.Count; index++)
        {
            (MemoryCoverageSegmentViewModel segment, EntryKey? key) = blocks[index];
            Border block;
            if (reuse)
            {
                block = (Border)_bar.Children[index];
                block.DataContext = segment;
                if (block.Child is Panel content)
                {
                    content.Children[0].DataContext = segment;
                    if (content.Children[^1] is TextBlock label) { label.Text = segment.DisplayTitle; }
                }
            }
            else
            {
                block = OutputLayoutVisuals.Block(_owner, segment);
                if (key is not null) { WireMapTarget(block, key, "block"); }
                AutomationProperties.SetAccessibilityView(block, AccessibilityView.Content);
                _bar.Children.Add(block);
            }
            OutputLayoutVisuals.Name(block, segment.AccessibleDetail, $"OutputLayout.Block.{index}");
        }
        if (reuse) { RefreshHighlight(); }
    }

    private bool CanReuseBlock(Control block, MemoryCoverageSegmentViewModel segment, EntryKey? key, OutputLayoutPanelModel model)
    {
        var old = (MemoryCoverageSegmentViewModel)block.DataContext!;
        return (block.Tag as FocusAnchor)?.Key == key &&
            (ReferenceEquals(old, segment) || OutputLayoutRowIdentity.For(old) == OutputLayoutRowIdentity.For(segment)) &&
            old.IsPrimaryContent == segment.IsPrimaryContent && old.FillRole == segment.FillRole &&
            OutputLayoutPanelRow.GroupFor(old) == OutputLayoutPanelRow.GroupFor(segment) &&
            _displayedModel!.MappingFillBrushKey(old) == model.MappingFillBrushKey(segment);
    }

    private static bool MatchesRowLink(MemoryCoverageSegmentViewModel member, OutputLayoutRowIdentity link)
    {
        return OutputLayoutRowIdentity.For(member) == link ||
            member.Parts.Any(part => OutputLayoutRowIdentity.For(part) == link) ||
            (member.AddressSpaceId == link.Space && member.RangeStart is { } start &&
            member.RangeEndExclusive is { } end && link.Start is { } linkStart &&
            link.End is { } linkEnd && linkStart <= start && end <= linkEnd);
    }

    private Entry[] FindExactEntries(MemoryCoverageSegmentViewModel laneRange)
    {
        OutputLayoutRowIdentity[] identities = [.. laneRange.Parts.Append(laneRange)
            .Select(OutputLayoutRowIdentity.For).Distinct()];
        return [.. _entries.Values.Where(entry => entry.Row.Members.Any(member =>
            identities.Contains(OutputLayoutRowIdentity.For(member)) ||
            member.Parts.Any(part => identities.Contains(OutputLayoutRowIdentity.For(part)))))];
    }

    private void WireMapTarget(Control target, EntryKey key, string role)
    {
        target.Focusable = true;
        target.IsHitTestVisible = true;
        target.Tag = new FocusAnchor(key, null, role);
        AutomationProperties.SetAccessibilityView(target, AccessibilityView.Content);
        AutomationProperties.SetControlTypeOverride(target, AutomationControlType.Button);
        WireHover(target, key);
        target.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(target).Properties.IsLeftButtonPressed) { Open(key); e.Handled = true; }
        };
        target.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { Open(key); }
            e.Handled |= e.Key is Key.Enter or Key.Space;
        };
        // A button toggles on Space release, so opening on press would move focus there and close the row again.
        target.KeyUp += (_, e) =>
        {
            if (e.Key == Key.Space) { Open(key); e.Handled = true; }
        };
    }

    private void Open(EntryKey key)
    {
        Entry entry = _entries[key];
        RevealParents(entry.Disclosure.Header);
        entry.Disclosure.SetExpanded(true);
        entry.Disclosure.Focus();
        RefreshHighlight();
    }

    private void RevealParents(Control target)
    {
        foreach (OutputLayoutDisclosure disclosure in _groups.Values.Concat(_entries.Values.Select(static entry => entry.Disclosure)))
        {
            if (!ReferenceEquals(target, disclosure.Header) && disclosure.Owns(target)) { disclosure.SetExpanded(true); }
        }
    }

    private void WireHover(Control target, EntryKey key)
    {
        target.PointerEntered += (_, _) => { _hovered = key; RefreshHighlight(); };
        target.PointerExited += (_, _) =>
        {
            // Leaving a child row keeps its parent lit while the pointer is still inside the parent.
            if (Equals(_hovered, key))
            {
                _hovered = _entries.Values.FirstOrDefault(entry => !Equals(entry.Key, key) && entry.Disclosure.Root.IsPointerOver)?.Key;
            }
            RefreshHighlight();
        };
    }

    private void RefreshHighlight()
    {
        var active = new HashSet<OutputLayoutRowIdentity>();
        Include((Focused?.Tag as FocusAnchor)?.Key);
        Include(_hovered);
        foreach (EntryKey key in _clusterEmphasis) { Include(key); }
        foreach (EntryKey key in _zoomEmphasis.Values.SelectMany(static keys => keys)) { Include(key); }

        foreach (Entry entry in _entries.Values)
        {
            entry.Highlight.Classes.Set("active", active.Overlaps(entry.Row.Members.Select(OutputLayoutRowIdentity.For)));
        }
        foreach (Control target in _bar.Children.Concat(_pins.Children))
        {
            target.Classes.Set("active", target.Tag is FocusAnchor { Key: { } key } &&
                _entries.TryGetValue(key, out Entry? entry) && entry.Highlight.Classes.Contains("active"));
        }

        void Include(EntryKey? key)
        {
            if (key is not null && _entries.TryGetValue(key, out Entry? entry))
            {
                active.UnionWith(entry.Row.Members.Select(OutputLayoutRowIdentity.For));
            }
        }
    }

    internal void RefreshMotion()
    {
        foreach (Control control in _owner.GetVisualDescendants().OfType<Control>())
        {
            control.Classes.Set("reducedMotion", _owner.ReducedMotion);
        }
    }

    private const double MinimumMappedBlockWidth = 4;

    internal static OutputLayoutDisplayRange? DisplayScale(OutputLayoutPanelModel model)
    {
        OutputLayoutDisplayRange[] ranges = [.. model.Segments.Select(model.RangeFor).OfType<OutputLayoutDisplayRange>()];
        string[] spaces = [.. model.Segments.Concat(model.RowSegments)
            .Concat(model.LaneLinks.SelectMany(static link => link.Lane.Ranges))
            .Select(model.RangeFor).OfType<OutputLayoutDisplayRange>()
            .Select(static range => range.Space).Distinct(StringComparer.Ordinal)];
        return ranges.Length > 0 && spaces.Length == 1
            ? new(spaces[0], ranges.Min(static range => range.Start), ranges.Max(static range => range.EndExclusive))
            : null;
    }

    private void ArrangeMap()
    {
        if (_displayedModel is not { CanShowMap: true } model) { return; }
        OutputLayoutDisplayRange? scale = DisplayScale(model);
        bool hasScale = scale is not null;
        Find<StackPanel>("LayoutMap").IsVisible = hasScale;
        TextBlock unavailable = Find<TextBlock>("LayoutScaleUnavailable");
        unavailable.Text = Text.ScaleUnavailable;
        unavailable.IsVisible = !hasScale && model.Segments.Count > 0;
        _bar.IsVisible = hasScale;
        _pins.IsVisible = hasScale;
        if (scale is null) { return; }
        foreach (Control block in _bar.Children)
        {
            var segment = (MemoryCoverageSegmentViewModel)block.DataContext!;
            OutputLayoutDisplayRange range = model.RangeFor(segment)!;
            if (range.Space != scale.Space)
            {
                block.IsVisible = false;
                continue;
            }
            block.IsVisible = true;
            OutputLayoutVisuals.Place(block, _bar.Bounds.Width, scale.Length, range.Start - scale.Start, range.Length);
            if (model.MarksMappings && segment.IsSelectedForWrite)
            {
                // Keep a few mapped bytes visible in a large image.
                block.Width = Math.Max(MinimumMappedBlockWidth, block.Width);
                Canvas.SetLeft(block, Math.Max(0, Math.Min(Canvas.GetLeft(block), _bar.Bounds.Width - block.Width)));
                block.ZIndex = 1;
            }
            if (block is Border { Child: Panel content } && content.Children[^1] is TextBlock label)
            {
                label.IsVisible = block.Width >= Math.Max(80, _bar.Bounds.Width * 0.12);
            }
        }
        BuildPins(model, scale);
    }

    private void BuildPins(OutputLayoutPanelModel model, OutputLayoutDisplayRange scale)
    {
        if (ReferenceEquals(_arrangedPinModel, model) && _arrangedPinWidth == _pins.Bounds.Width)
        {
            return;
        }
        _arrangedPinModel = model;
        _arrangedPinWidth = _pins.Bounds.Width;
        _pins.Children.Clear();
        _pinClusters.Clear();
        StackPanel clusterRows = Find<StackPanel>("LayoutPinGroups");
        clusterRows.Children.Clear();
        List<OutputLayoutPanelPinLayout.Candidate> candidates = [];
        for (int index = 0; index < model.Rows.Count; index++)
        {
            OutputLayoutPanelRow row = model.Rows[index];
            if (row.PinLabel.Length == 0 || row.Range.Space != scale.Space) { continue; }
            double width = OutputLayoutVisuals.MeasurePinWidth(_pins, row.PinLabel);
            double center = OutputLayoutVisuals.Pixels(_pins.Bounds.Width, row.Range.Center - scale.Start, scale.Length);
            candidates.Add(new(index, center, width));
        }
        IReadOnlyList<OutputLayoutPanelPinLayout.Cluster> clusters = OutputLayoutPanelPinLayout.Arrange(
            candidates, _pins.Bounds.Width, indices => OutputLayoutVisuals.MeasurePinWidth(_pins, ClusterLabel(model, indices)));
        foreach (OutputLayoutPanelPinLayout.Cluster cluster in clusters)
        {
            AddPinCluster(model, cluster, clusterRows);
        }
    }

    private void AddPinCluster(OutputLayoutPanelModel model, OutputLayoutPanelPinLayout.Cluster cluster,
        StackPanel clusterRows)
    {
        OutputLayoutPanelRow[] rows = [.. cluster.Indices.Select(index => model.Rows[index])];
        string label = ClusterLabel(model, cluster.Indices);
        Border pin = OutputLayoutVisuals.Pin(label);
        pin.Width = cluster.Width;
        pin.DataContext = rows;
        pin.Focusable = true;
        pin.Classes.Add("memoryCoverageLinkedRow");
        string accessible = $"{label}. {string.Join(". ", rows.SelectMany(static row => row.Members)
            .Select(static member => member.AccessibleDetail))}";
        OutputLayoutVisuals.Name(pin, accessible, $"OutputLayout.Pin.{label}");
        if (rows.Length == 1) { WireMapTarget(pin, RowKey(rows[0]), "pin"); }
        else { AddMergedPinTarget(pin, rows, label, accessible, clusterRows); }
        Canvas.SetLeft(pin, cluster.Left);
        _pins.Children.Add(pin);
    }

    private void AddMergedPinTarget(Border pin, OutputLayoutPanelRow[] rows,
        string label, string accessible, StackPanel clusterRows)
    {
        EntryKey[] keys = [.. rows.Select(RowKey)];
        pin.Tag = new FocusAnchor(keys[0], null, "pin-cluster");
        pin.PointerEntered += (_, _) => { _clusterEmphasis.UnionWith(keys); RefreshHighlight(); };
        pin.PointerExited += (_, _) => { _clusterEmphasis.ExceptWith(keys); RefreshHighlight(); };
        pin.GotFocus += (_, _) => { _clusterEmphasis.UnionWith(keys); RefreshHighlight(); };
        pin.LostFocus += (_, _) => { _clusterEmphasis.ExceptWith(keys); RefreshHighlight(); };
        StackPanel members = OutputLayoutVisuals.Stack("NfcSpace4");
        foreach (OutputLayoutPanelRow row in rows)
        {
            EntryKey key = RowKey(row);
            var member = new Button
            {
                Background = Brushes.Transparent,
                Content = $"{row.PinLabel} · {string.Join(" · ", row.Members.Select(static item => item.DisplayTitle))}",
                Command = new RelayCommand(() => Open(key)),
                Tag = new FocusAnchor(key, null, "pin-member"),
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            OutputLayoutVisuals.Name(member,
                $"{row.PinLabel}. {string.Join(". ", row.Members.Select(static item => item.AccessibleDetail))}",
                $"OutputLayout.PinMember.{row.PinLabel}");
            members.Children.Add(member);
        }
        var disclosure = new OutputLayoutDisclosure(OutputLayoutVisuals.Text(Text.PinCluster(rows.Length), "bodyEmphasisText"),
            members, accessible, $"OutputLayout.PinCluster.{label}", true);
        disclosure.Root.IsVisible = false;
        clusterRows.Children.Add(disclosure.Root);
        _pinClusters.Add(disclosure, pin);
        void OpenCluster()
        {
            disclosure.Root.IsVisible = true;
            disclosure.SetExpanded(true);
            disclosure.Focus();
        }
        pin.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(pin).Properties.IsLeftButtonPressed) { OpenCluster(); e.Handled = true; }
        };
        pin.KeyDown += (_, e) =>
        {
            if (e.Key is Key.Enter or Key.Space) { OpenCluster(); e.Handled = true; }
        };
    }

    private static string ClusterLabel(OutputLayoutPanelModel model, IReadOnlyList<int> indices)
    {
        if (model.MarksMappings) { return model.MappingLabel(indices.SelectMany(index => model.Rows[index].Members))!; }
        OutputLayoutPanelRow first = model.Rows[indices[0]];
        OutputLayoutPanelRow last = model.Rows[indices[^1]];
        return first.FirstPin == last.LastPin ? first.PinLabel :
            FormattableString.Invariant($"{first.FirstPin}–{last.LastPin}");
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Handled) { return; }
        Control? focused = Focused;
        if (e.Key == Key.Escape)
        {
            foreach (KeyValuePair<OutputLayoutDisclosure, Border> cluster in _pinClusters)
            {
                if (cluster.Key.Owns(focused))
                {
                    cluster.Key.Root.IsVisible = false;
                    _ = cluster.Value.Focus(NavigationMethod.Directional);
                    e.Handled = true;
                    return;
                }
            }
        }
        Entry? entry = _entries.Values.FirstOrDefault(item => item.Disclosure.Owns(focused));
        OutputLayoutDisclosure? disclosure = entry?.Technical?.Owns(focused) == true ? entry.Technical : entry?.Disclosure;
        disclosure ??= _groups.Values.FirstOrDefault(group => ReferenceEquals(group.Header, focused));
        if ((e.Key is Key.Enter or Key.Space) && disclosure is not null)
        {
            disclosure.Toggle.Execute(null); e.Handled = true;
        }
        else if ((e.Key is Key.Right or Key.Left or Key.Escape) && disclosure is not null)
        {
            if (e.Key == Key.Escape && !ReferenceEquals(focused, disclosure.Header) && disclosure.IsExpanded)
            {
                disclosure.SetExpanded(false);
                disclosure.Focus();
                e.Handled = true;
                return;
            }
            bool expand = e.Key == Key.Right;
            if (disclosure.IsExpanded != expand)
            {
                disclosure.SetExpanded(expand);
                // Collapsing from inside the body would otherwise leave focus on a hidden control.
                if (!expand) { disclosure.Focus(); }
                e.Handled = true;
            }
            else if (expand && disclosure.Body.GetVisualDescendants().OfType<Button>()
                .FirstOrDefault(static target => target.IsEffectivelyVisible) is { } child)
            {
                _ = child.Focus(NavigationMethod.Directional); e.Handled = true;
            }
            else if (e.Key == Key.Left && entry is not null)
            {
                OutputLayoutDisclosure? parent = ReferenceEquals(disclosure, entry.Technical) ? entry.Disclosure
                    : _entries.Values.FirstOrDefault(item => !ReferenceEquals(item, entry) &&
                        item.Disclosure.Owns(entry.Disclosure.Header))?.Disclosure;
                (parent ?? _groups[entry.Row.Group]).Focus();
                e.Handled = true;
            }
        }
        else if (e.Key is Key.Up or Key.Down or Key.Home or Key.End)
        {
            Control[] targets = [.. _owner.GetVisualDescendants().OfType<Button>()
                .Where(static target => target.IsEffectivelyVisible && target.Tag is FocusAnchor { Role: not "bank" })];
            int current = Array.IndexOf(targets, focused);
            if (targets.Length == 0) { return; }
            int next = OutputLayoutVisuals.NavigationIndex(e.Key, current, targets.Length);
            _ = targets[next].Focus(NavigationMethod.Directional);
            e.Handled = true;
        }
    }

    private static EntryKey RowKey(OutputLayoutPanelRow row)
    {
        return new(OutputLayoutRowIdentity.For(row.Members[0]), OutputLayoutRowIdentity.For(row.Members[^1]), row.Members.Count);
    }

    internal sealed record EntryKey(OutputLayoutRowIdentity First, OutputLayoutRowIdentity Last, int Count);
    internal sealed record FocusAnchor(EntryKey? Key, OutputLayoutGroupKind? Group, string Role);
    private sealed record Entry(EntryKey Key, OutputLayoutPanelRow Row, OutputLayoutDisclosure Disclosure,
        OutputLayoutDisclosure? Technical, Border Highlight);
}
