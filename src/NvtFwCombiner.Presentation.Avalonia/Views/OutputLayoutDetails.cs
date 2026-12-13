// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Controls;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Renders the existing segment's details without interpreting their text or firmware meaning.</summary>
internal sealed class OutputLayoutDetails
{
    private readonly List<CtrlRamZoomBar> _bars = [];
    private readonly StackPanel _summary = OutputLayoutVisuals.Stack("NfcSpace4");
    private readonly StackPanel _technical = OutputLayoutVisuals.Stack();
    private readonly OutputLayoutPanel _owner;
    private readonly OutputLayoutPanelModel _model;
    private readonly OutputLayoutRowIdentity _key;
    private readonly OutputLayoutPanelText _text;
    private readonly Action<MemoryCoverageSegmentViewModel> _highlight;
    private MemoryCoverageSegmentViewModel? _current;

    internal OutputLayoutDetails(OutputLayoutPanel owner, OutputLayoutPanelText text, OutputLayoutRowIdentity key,
        string title, IReadOnlyList<MemoryFocusLaneViewModel> bands, OutputLayoutRowIdentity? selected, bool expanded,
        Action<MemoryCoverageSegmentViewModel> highlight)
    {
        _owner = owner;
        _model = owner.Model!;
        _key = key;
        _text = text;
        _highlight = highlight;
        StackPanel content = OutputLayoutVisuals.Stack();
        long length = bands.Sum(static band => band.EndExclusive - band.Start);
        content.Children.Add(OutputLayoutVisuals.Text($"{title} · {OutputLayoutPanelText.KiB(length)}", "bodyEmphasisText"));
        foreach (MemoryFocusLaneViewModel lane in bands)
        {
            var bar = new CtrlRamZoomBar(owner) { Lane = lane, Labels = text.Shell };
            _bars.Add(bar);
            content.Children.Add(bar);
            bar.PropertyChanged += OnChildChanged;
        }
        content.Children.Add(_summary);
        Technical = new(OutputLayoutVisuals.Text(text.Shell.MemoryProcessingDetailsLabel, "bodyEmphasisText"),
            _technical, text.Shell.MemoryProcessingDetailsLabel, "OutputLayout.Technical", expanded);
        Technical.Header.Tag = new OutputLayoutPanelPresenter.FocusAnchor(key, "technical");
        Technical.Header.Classes.Add("outputLayoutTechnical");
        content.Children.Add(new Border { Classes = { "outputLayoutDivider" } });
        content.Children.Add(Technical.Root);
        Root = OutputLayoutVisuals.Inset(content, "NfcSpace8");
        foreach (CtrlRamZoomBar bar in _bars)
        {
            for (int index = 0; index < bar.Lane!.Ranges.Count; index++)
            {
                if (OutputLayoutRowIdentity.For(bar.Lane.Ranges[index]) == selected)
                {
                    bar.SelectedIndex = index;
                    return;
                }
            }
        }
        _bars[0].SelectedIndex = 0;
    }

    internal Control Root { get; }
    internal OutputLayoutDisclosure Technical { get; }
    internal OutputLayoutRowIdentity? Selected { get; private set; }

    internal void Close()
    {
        foreach (CtrlRamZoomBar bar in _bars)
        {
            bar.PropertyChanged -= OnChildChanged;
            bar.IsVisible = false;
        }
    }

    internal void ClearHover()
    {
        foreach (CtrlRamZoomBar bar in _bars) { bar.HoveredIndex = -1; }
    }

    private void OnChildChanged(object? sender, global::Avalonia.AvaloniaPropertyChangedEventArgs change)
    {
        if (sender is not CtrlRamZoomBar bar) { return; }
        if (change.Property == CtrlRamZoomBar.SelectedIndexProperty && bar.SelectedIndex >= 0)
        {
            foreach (CtrlRamZoomBar other in _bars)
            {
                if (other != bar) { other.SelectedIndex = -1; }
            }
            Selected = OutputLayoutRowIdentity.For(bar.Lane!.Ranges[bar.SelectedIndex]);
        }
        else if (change.Property != CtrlRamZoomBar.HoveredIndexProperty) { return; }
        CtrlRamZoomBar? hovered = _bars.FirstOrDefault(static item => item.HoveredIndex >= 0);
        CtrlRamZoomBar? active = hovered ?? _bars.FirstOrDefault(static item => item.SelectedIndex >= 0);
        if (active is null) { return; }
        MemoryCoverageSegmentViewModel segment = active.Lane!.Ranges[hovered?.HoveredIndex ?? active.SelectedIndex];
        if (ReferenceEquals(segment, _current)) { return; }
        _current = segment;
        _highlight(segment);
        _summary.Children.Clear();
        _technical.Children.Clear();
        if (_model.CanRequestIssue && segment.DiagnosticSeverity == MemoryDiagnosticSeverity.Warning)
        {
            var action = new Button
            {
                Classes = { "semanticAction", "command" },
                Content = _text.ShowWarning,
                Command = new RelayCommand(() => _owner.RequestIssue(segment)),
                Tag = new OutputLayoutPanelPresenter.FocusAnchor(_key, "issue"),
            };
            OutputLayoutVisuals.Name(action, _text.ShowWarning, "OutputLayout.ShowIssue");
            _summary.Children.Add(action);
        }
        AddSummary(_summary, segment, _text.Shell);
        AddTechnical(_technical, segment, _text.Shell);
        string[] groups = [.. segment.Parts.Append(segment).Select(static part => part.LogicalCoverageGroupId).OfType<string>()];
        foreach (MemoryCoverageSegmentViewModel supporting in _model.CoverageRows.Where(row =>
            !row.IsPrimaryContent && row != segment && row.LogicalCoverageGroupId is { } group && groups.Contains(group, StringComparer.Ordinal)))
        {
            AddSummary(_technical, supporting, _text.Shell);
            AddTechnical(_technical, supporting, _text.Shell);
        }
    }

    internal static void AddContext(StackPanel target, OutputLayoutPanelModel model, ShellTextResources text)
    {
        foreach (MemoryCoverageSegmentViewModel segment in model.ContextRows.Concat(model.Rows.Where(static row => row.Bands.Count == 0)
            .SelectMany(static row => row.Members)).Distinct())
        {
            AddSummary(target, segment, text);
            AddTechnical(target, segment, text);
        }
    }

    private static void AddSummary(StackPanel target, MemoryCoverageSegmentViewModel segment, ShellTextResources text)
    {
        target.Children.Add(OutputLayoutVisuals.Text(segment.DisplayTitle, "bodyEmphasisText"));
        target.Children.Add(OutputLayoutVisuals.Fact(text.MemoryTargetAddressLabel, segment.AddressRangeLabel));
        target.Children.Add(OutputLayoutVisuals.Fact(text.SizeLabel, segment.SizeValue));
        target.Children.Add(OutputLayoutVisuals.Fact(segment.SourceFieldLabel, segment.SourceLabel));
        if (segment.HasChangeState) { target.Children.Add(OutputLayoutVisuals.Text(segment.ChangeLabel, "captionText")); }
        target.Children.Add(OutputLayoutVisuals.Text(segment.PreservationSummary, "captionText"));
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
