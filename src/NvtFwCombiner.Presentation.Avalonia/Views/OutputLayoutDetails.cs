// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Controls;
using Avalonia.LogicalTree;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Renders only the children and facts already published to the panel.</summary>
internal sealed class OutputLayoutDetails
{
    private readonly OutputLayoutPanel _owner;
    private readonly OutputLayoutPanelModel _model;
    private readonly OutputLayoutPanelText _text;
    private readonly Action _changed;
    private readonly Action<Control, Control> _position;
    private readonly StackPanel _content = OutputLayoutVisuals.Stack();
    private readonly StackPanel _summary = OutputLayoutVisuals.Stack("NfcSpace4");
    private readonly StackPanel _technical = OutputLayoutVisuals.Stack();
    private readonly List<Node> _nodes = [];
    private readonly List<Node> _open = [];
    private readonly List<(CtrlRamZoomBar Bar, Node[] Nodes)> _bars = [];
    private OutputLayoutPanelRow _row = null!;

    internal OutputLayoutDetails(OutputLayoutPanel owner, OutputLayoutPanelText text,
        Action changed, Action<Control, Control> position)
    {
        _owner = owner;
        _model = owner.Model!;
        _text = text;
        _summary.Classes.Add("outputLayoutFacts");
        _changed = changed;
        _position = position;
        Technical = new(OutputLayoutVisuals.Text(text.Shell.MemoryProcessingDetailsLabel, "bodyEmphasisText"),
            _technical, text.Shell.MemoryProcessingDetailsLabel, "OutputLayout.Technical");
        Technical.Header.Classes.Add("outputLayoutTechnical");
        Technical.Root.Classes.Add("outputLayoutTechnicalBody");
        Root = _content;
    }

    internal Control Root { get; }
    internal OutputLayoutDisclosure Technical { get; }
    internal IReadOnlyList<OutputLayoutRowIdentity> Path => [.. _open.Select(static node => OutputLayoutRowIdentity.For(node.Segment))];
    internal bool HasOpenChild => _open.Count > 0;
    internal Control FirstContent => _nodes.FirstOrDefault()?.Header ?? _content.Children[0];

    internal void Show(OutputLayoutPanelRow row, IReadOnlyList<OutputLayoutRowIdentity>? path, bool expanded)
    {
        _content.Children.Clear();
        _ = _content.Classes.Remove("outputLayoutChildren");
        _nodes.Clear();
        _open.Clear();
        _bars.Clear();
        _row = row;
        Technical.SetExpanded(expanded);
        IReadOnlyList<MemoryCoverageSegmentViewModel> children = row.Children;
        if (children.Count == 0) { ShowFacts(_content, row.Primary); }
        else
        {
            if (row.Area is null)
            {
                StackPanel facts = OutputLayoutVisuals.Stack("NfcSpace4");
                facts.Classes.Add("outputLayoutFacts");
                AddSummary(facts, row.Primary, _text.Shell);
                _content.Children.Add(facts);
            }
            BuildLevel(_content, row.Area is not null ? row.Bands : [new(children, _text.Shell, row.Title)], 0);
            if (row.Area is null) { ShowFacts(_content, row.Primary); }
        }
        if (path is not null)
        {
            foreach (OutputLayoutRowIdentity key in path)
            {
                Node? node = _nodes.FirstOrDefault(item => item.Depth == _open.Count && OutputLayoutRowIdentity.For(item.Segment) == key);
                if (node is null) { break; }
                SetOpen(node, true, position: false);
            }
        }
        Refresh();
    }

    private void BuildLevel(StackPanel target, IReadOnlyList<MemoryFocusLaneViewModel> bands, int depth)
    {
        target.Classes.Add("outputLayoutChildren");
        foreach (MemoryFocusLaneViewModel band in bands)
        {
            var bar = new CtrlRamZoomBar(_owner) { Labels = _text.Shell, Lane = band };
            target.Children.Add(bar);
            var nodes = new List<Node>();
            foreach (MemoryCoverageSegmentViewModel segment in band.Ranges)
            {
                if (segment.ContentRole == MemoryContentRole.Unmapped) { continue; }
                StackPanel body = OutputLayoutVisuals.Stack();
                Node? node = null;
                var header = new OutputLayoutDisclosureButton(() => _open.Contains(node!), value => SetOpen(node!, value))
                {
                    Classes = { "hexChangedBlockRow", "outputLayoutMappingButton" },
                    DataContext = segment,
                    Content = OutputLayoutVisuals.Row(_owner, segment.DisplayTitle, segment.AddressRangeLabel, segment.SizeValue, segment),
                    Tag = new OutputLayoutPanelPresenter.FocusAnchor(OutputLayoutRowIdentity.For(segment), "row"),
                    Command = new RelayCommand(() => SetOpen(node!, !_open.Contains(node!))),
                };
                OutputLayoutVisuals.Name(header, segment.AccessibleDetail, $"OutputLayout.Child.{_nodes.Count}");
                StackPanel stack = OutputLayoutVisuals.Stack("NfcSpace2");
                stack.Children.Add(header);
                body.IsVisible = false;
                stack.Children.Add(body);
                Border frame = OutputLayoutVisuals.RowFrame(stack, segment);
                node = new(segment, depth, header, body, frame);
                _nodes.Add(node);
                nodes.Add(node);
                target.Children.Add(frame);
                if (segment.ExpandableParts.Count > 0)
                {
                    BuildLevel(body, [new(segment.ExpandableParts, _text.Shell, segment.DisplayTitle)], depth + 1);
                }
            }
            Node[] members = [.. nodes];
            _bars.Add((bar, members));
            bar.PropertyChanged += (_, change) =>
            {
                if (change.Property != CtrlRamZoomBar.SelectedIndexProperty) { return; }
                MemoryCoverageSegmentViewModel? selected = bar.SelectedIndex >= 0 ? band.Ranges[bar.SelectedIndex] : null;
                Node? node = members.FirstOrDefault(item => ReferenceEquals(item.Segment, selected));
                if (node is not null) { SetOpen(node, true); }
                else if (_open.FirstOrDefault(item => members.Contains(item)) is { } active) { SetOpen(active, false); }
            };
        }
    }

    private void SetOpen(Node node, bool value, bool position = true)
    {
        if (value == _open.Contains(node)) { return; }
        while (_open.Count > node.Depth)
        {
            Node old = _open[^1];
            _open.RemoveAt(_open.Count - 1);
            old.Body.IsVisible = false;
            old.Header.NotifyExpansion(false);
        }
        if (value)
        {
            _open.Add(node);
            node.Body.IsVisible = true;
            node.Header.NotifyExpansion(true);
        }
        Node? current = _open.LastOrDefault();
        if (current is not null) { ShowFacts(current.Body, current.Segment); }
        else if (_row.Area is null) { ShowFacts(_content, _row.Primary); }
        Refresh();
        _changed();
        if (position) { _position(node.Header, value ? FirstRow(node.Body) : node.Header); }
    }

    private static Control FirstRow(StackPanel body)
    {
        return body.GetLogicalDescendants().OfType<OutputLayoutDisclosureButton>()
            .FirstOrDefault(static header => header.Classes.Contains("outputLayoutMappingButton")) ?? body.Children[0];
    }

    private void Refresh()
    {
        foreach (Node node in _nodes)
        {
            bool active = _open.Contains(node);
            node.Frame.Classes.Set("active", active);
            node.Frame.Classes.Set("inner", active && node == _open.LastOrDefault());
            bool sibling = _open.Any(item => item.Depth == node.Depth && item != node);
            OutputLayoutVisuals.Mask(node.Frame, sibling && !_model.HasProblem(node.Segment));
        }
        foreach ((CtrlRamZoomBar bar, Node[] nodes) in _bars)
        {
            Node? active = nodes.FirstOrDefault(_open.Contains);
            int index = active is null ? -1 : bar.Lane!.Ranges.ToList().IndexOf(active.Segment);
            if (bar.SelectedIndex != index) { bar.SelectedIndex = index; }
        }
    }

    private void ShowFacts(StackPanel target, MemoryCoverageSegmentViewModel segment)
    {
        if (_summary.Parent is StackPanel previous) { _ = previous.Children.Remove(_summary); }
        if (Technical.Root.Parent is StackPanel old) { _ = old.Children.Remove(Technical.Root); }
        _summary.Children.Clear();
        _technical.Children.Clear();
        if (_model.CanRequestIssue && segment.DiagnosticSeverity == MemoryDiagnosticSeverity.Warning)
        {
            var action = new Button
            {
                Classes = { "semanticAction", "command" },
                Content = _text.ShowWarning,
                Command = new RelayCommand(() => _owner.RequestIssue(segment)),
                Tag = new OutputLayoutPanelPresenter.FocusAnchor(OutputLayoutRowIdentity.For(segment), "issue"),
            };
            OutputLayoutVisuals.Name(action, _text.ShowWarning, "OutputLayout.ShowIssue");
            _summary.Children.Add(action);
        }
        bool summary = target != _content || _row.Children.Count == 0;
        if (summary) { AddSummary(_summary, segment, _text.Shell); }
        AddTechnical(_technical, segment, _text.Shell);
        string[] groups = [.. segment.Parts.Append(segment).Select(static part => part.LogicalCoverageGroupId).OfType<string>()];
        foreach (MemoryCoverageSegmentViewModel supporting in _model.CoverageRows.Where(row =>
            !row.IsPrimaryContent && row != segment && row.LogicalCoverageGroupId is { } group && groups.Contains(group, StringComparer.Ordinal)))
        {
            AddSummary(_technical, supporting, _text.Shell);
            AddTechnical(_technical, supporting, _text.Shell);
        }
        if (_summary.Children.Count > 0) { target.Children.Insert(0, _summary); }
        if (summary) { target.Children.Insert(1, Technical.Root); }
        else { target.Children.Add(Technical.Root); }
        Technical.Header.Tag = new OutputLayoutPanelPresenter.FocusAnchor(OutputLayoutRowIdentity.For(segment), "technical");
    }

    private sealed record Node(MemoryCoverageSegmentViewModel Segment, int Depth,
        OutputLayoutDisclosureButton Header, StackPanel Body, Border Frame);

    internal static void AddContext(StackPanel target, OutputLayoutPanelModel model, ShellTextResources text)
    {
        foreach (MemoryCoverageSegmentViewModel segment in model.ContextRows.Concat(model.Segments.Where(static segment => segment.ContentRole == MemoryContentRole.Unmapped)).Concat(model.Rows.Where(static row => row.Bands.Count == 0)
            .SelectMany(static row => row.Members)).Distinct())
        {
            AddSummary(target, segment, text);
            AddTechnical(target, segment, text);
        }
    }

    private static void AddSummary(StackPanel target, MemoryCoverageSegmentViewModel segment, ShellTextResources text)
    {
        if (!target.Classes.Contains("outputLayoutFacts")) { target.Children.Add(OutputLayoutVisuals.Text(segment.DisplayTitle, "bodyEmphasisText")); }
        target.Children.Add(OutputLayoutVisuals.Fact(text.MemoryTargetAddressLabel, segment.AddressRangeLabel));
        target.Children.Add(OutputLayoutVisuals.Fact(target.Classes.Contains("outputLayoutFacts") ? text.OutputLayoutBytesLabel : text.SizeLabel, segment.SizeValue));
        target.Children.Add(OutputLayoutVisuals.Fact(target.Classes.Contains("outputLayoutFacts") && segment.SourceFieldLabel == text.MemorySourceLabel
            ? text.OutputLayoutFromLabel : segment.SourceFieldLabel, segment.SourceLabel));
        if (segment.HasChangeState) { target.Children.Add(OutputLayoutVisuals.Text(segment.ChangeLabel, "captionText")); }
        if (segment.PreservationSummary != segment.SourceLabel) { target.Children.Add(OutputLayoutVisuals.Text(segment.PreservationSummary, "captionText")); }
    }

    private static void AddTechnical(StackPanel target, MemoryCoverageSegmentViewModel segment, ShellTextResources text)
    {
        target.Children.Add(OutputLayoutVisuals.Fact(text.MemoryAddressSpaceLabel, segment.AddressSpaceId));
        foreach (MemoryRegionFact fact in segment.ProcessingFacts.Concat(segment.DisplayParts.SelectMany(static part => part.ProcessingFacts)).Distinct())
        {
            target.Children.Add(OutputLayoutVisuals.Fact(fact.Label, fact.Value));
        }
        if (segment.HasAdditionalDetail) { target.Children.Add(OutputLayoutVisuals.Text(segment.Detail, "captionText")); }
        foreach (DiffDlmPreservationDetailViewModel detail in segment.PreservationDetails)
        {
            StackPanel part = OutputLayoutVisuals.Stack("NfcSpace2");
            part.Children.Add(OutputLayoutVisuals.Text(detail.IcLabel, "bodyEmphasisText"));
            part.Children.Add(OutputLayoutVisuals.Text(detail.BlockLabel, "technicalValue"));
            part.Children.Add(OutputLayoutVisuals.Text(detail.ArtifactRangeLabel, "technicalValue"));
            part.Children.Add(OutputLayoutVisuals.Text(detail.FlashRangeLabel, "technicalValue"));
            part.Children.Add(OutputLayoutVisuals.Text(detail.DispositionLabel, "captionText"));
            target.Children.Add(part);
        }
    }
}
