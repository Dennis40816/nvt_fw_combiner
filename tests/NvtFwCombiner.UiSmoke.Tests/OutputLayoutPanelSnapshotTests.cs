// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Snapshot and input regressions carried from the retired control to the active output layout panel.</summary>
public sealed class OutputLayoutPanelSnapshotTests
{
    /// <summary>The shared panel counts listed errors once and hides retained geometry and scale text while blocked.</summary>
    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(2)]
    public void ListedInputIssuesReplaceRepeatedReasonsAndBlockedNotice(int count)
    {
        IssueListModel issues = new(Enumerable.Range(1, count).Select(index =>
            new IssueListItem($"error-{index}", IssueListSeverity.Error, "Repeated reason", [], 1, []))
            .Append(new("warning", IssueListSeverity.Warning, "Warning reason", [], 1, [])));
        MemoryCoverageSegmentViewModel segment = OutputLayoutPanelTestHost.Slice(0, 100, "Input", slot: "input");
        OutputLayoutPanelModel model = new([segment], "100 B", "Input needs attention", "0x0", "0x63",
            errorCount: 3, notice: new(OutputLayoutNoticeKind.Blocked, "Input needs attention", "Repeated reason"),
            inputErrors: ["Repeated reason", "Repeated reason", "Repeated reason"], issues: issues);
        using OutputLayoutPanelTestHost host = new(new([segment]));
        host.Panel.Model = model;
        foreach (ShellLanguage language in new[] { ShellLanguage.English, ShellLanguage.ChineseTraditional, ShellLanguage.English })
        {
            host.Panel.Labels = ShellTextResources.For(language);
            host.Layout();
            Assert.Equal(count, model.ErrorCount);
            Assert.Same(segment, Assert.Single(model.Segments));
            Assert.Equal("100 B", host.Panel.FindControl<TextBlock>("LayoutCapacity")!.Text);
            Assert.Equal("0x0", host.Panel.FindControl<TextBlock>("LayoutStart")!.Text);
            Assert.Equal("0x63", host.Panel.FindControl<TextBlock>("LayoutEnd")!.Text);
            Assert.Empty(host.Bar.Children);
            Assert.False(host.Panel.FindControl<StackPanel>("LayoutMap")!.IsVisible);
            Assert.False(host.Panel.FindControl<TextBlock>("LayoutScaleUnavailable")!.IsVisible);
            Assert.Null(model.Notice);
            Assert.Empty(host.Panel.FindControl<StackPanel>("LayoutInputErrors")!.Children);
            Assert.False(host.Panel.FindControl<StackPanel>("LayoutNotice")!.IsVisible);
            Assert.Equal(language == ShellLanguage.ChineseTraditional ? $"有 {count} 個輸入問題阻擋 Build"
                : count == 1 ? "Blocked by 1 input issue" : "Blocked by 2 input issues",
                host.Panel.FindControl<TextBlock>("LayoutIssues")!.Text);
            Assert.DoesNotContain(host.Panel.GetVisualDescendants().OfType<TextBlock>(), text =>
                text.IsEffectivelyVisible && text.Text is "Repeated reason" or "Input needs attention");
        }
        host.Panel.Model = new([segment]);
        host.Layout();
        Assert.True(host.Panel.FindControl<StackPanel>("LayoutMap")!.IsVisible);
    }

    /// <summary>Supplied outlying ranges extend the physical scale without overwriting the host's output endpoints.</summary>
    [AvaloniaFact]
    public void PublishedRangesKeepTheirScaleAndHostEndpoints()
    {
        using OutputLayoutPanelTestHost host = new(new([
            OutputLayoutPanelTestHost.Slice(0, 1000, "Main input", slot: "main"),
            OutputLayoutPanelTestHost.Slice(1500, 1600, "Outlying input", slot: "outlier")],
            startAddress: "0x00000", endAddress: "0x003E7"));
        Assert.InRange(Math.Abs(host.Bar.Children[0].Bounds.Width - (host.Bar.Bounds.Width * 1000 / 1600)), 0, 1);
        Assert.InRange(Math.Abs(host.Bar.Children[1].Bounds.Left - (host.Bar.Bounds.Width * 1500 / 1600)), 0, 1);
        Assert.InRange(Math.Abs(host.Bar.Children[1].Bounds.Width - (host.Bar.Bounds.Width * 100 / 1600)), 0, 1);
        Assert.Equal("0x00000", host.Panel.FindControl<TextBlock>("LayoutStart")!.Text);
        Assert.Equal("0x003E7", host.Panel.FindControl<TextBlock>("LayoutEnd")!.Text);
        host.Click(host.Bar.Children[1]);
        Assert.True(OutputLayoutPanelTestHost.Body(host.Row("2")).IsVisible);
    }

    /// <summary>An empty snapshot cannot fabricate ranges, targets or annotations.</summary>
    [AvaloniaFact]
    public void EmptySnapshotKeepsEmptyGeometry()
    {
        using OutputLayoutPanelTestHost host = new(new([], startAddress: "0x00000", endAddress: "0x00000"));
        Assert.Empty(host.Panel.Model!.Rows);
        Assert.Empty(host.Bar.Children);
        Assert.Empty(host.Pins.Children);
        Assert.False(host.Panel.FindControl<StackPanel>("LayoutMap")!.IsVisible);
        Assert.Equal("0x00000", host.Panel.Model.StartAddress);
        Assert.Equal("0x00000", host.Panel.Model.EndAddress);
    }

    /// <summary>Caller mutation cannot alter published geometry, details, context or input diagnostics.</summary>
    [Fact]
    public void SnapshotOwnsItsCollections()
    {
        MemoryCoverageSegmentViewModel segment = OutputLayoutPanelTestHost.Slice(100, 200, "input.bin", slot: "input");
        List<MemoryCoverageSegmentViewModel> segments = [segment];
        List<string> errors = ["Original input error"];
        OutputLayoutPanelModel model = new(segments, coverageRows: segments, rowSegments: segments,
            contextRows: segments, inputErrors: errors);

        segments.Clear();
        errors.Clear();

        Assert.Same(segment, Assert.Single(model.Segments));
        Assert.Same(segment, Assert.Single(model.RowSegments));
        Assert.Same(segment, Assert.Single(model.CoverageRows));
        Assert.Same(segment, Assert.Single(model.ContextRows));
        Assert.Same(segment, Assert.Single(Assert.Single(model.Rows).Members));
        Assert.Equal("Original input error", Assert.Single(model.InputErrors));
    }

    /// <summary>Row option identities are unique while source slot identities remain case sensitive.</summary>
    [Fact]
    public void SnapshotRejectsDuplicateOptionsAndKeepsDistinctSourceIdentities()
    {
        MemoryCoverageSegmentViewModel first = OutputLayoutPanelTestHost.Slice(0, 100, "First", slot: "input");
        MemoryCoverageSegmentViewModel second = OutputLayoutPanelTestHost.Slice(0, 100, "Second", slot: "Input");
        OutputLayoutRowOptions option = new(OutputLayoutRowIdentity.For(first));
        _ = Assert.Throws<ArgumentException>(() => new OutputLayoutPanelModel([first], rowOptions: [option, option]));

        OutputLayoutPanelModel model = new([first, second]);

        Assert.NotEqual(OutputLayoutRowIdentity.For(first), OutputLayoutRowIdentity.For(second));
        Assert.Equal([first, second], model.Rows.SelectMany(static row => row.Members));
    }

    /// <summary>A touch contact opens the same original row as a mouse or keyboard activation.</summary>
    [AvaloniaFact]
    public void TouchContactOpensOriginalRow()
    {
        using OutputLayoutPanelTestHost host = new();
        Control block = host.Bar.Children[0];
        using Pointer pointer = new(42, PointerType.Touch, true);
        PointerPressedEventArgs press = new(block, pointer, host.Window, host.Bounds(block).Center, 0,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed), KeyModifiers.None, 1);

        block.RaiseEvent(press);
        host.Layout();

        Assert.True(press.Handled);
        Assert.True(OutputLayoutPanelTestHost.Body(host.Row("1")).IsVisible);
        Assert.True(host.Row("1").IsFocused);
    }

    /// <summary>Replacement labels are measured with attached styles after reattachment at the same width.</summary>
    [AvaloniaFact]
    public void DetachedReplacementRemeasuresTheCurrentLabels()
    {
        using OutputLayoutPanelTestHost host = new();
        Border parent = Assert.IsType<Border>(host.Window.Content);
        double previousWidth = host.Bar.Bounds.Width;
        parent.Child = null;
        host.Layout();
        string title = "A readable replacement input label";
        host.Panel.Model = new([OutputLayoutPanelTestHost.Slice(0, 100, title)]);

        parent.Child = host.Panel;
        host.Layout();

        Assert.Equal(previousWidth, host.Bar.Bounds.Width);
        TextBlock label = Assert.Single(host.Row("1").GetVisualDescendants().OfType<TextBlock>(), text => text.Text == title);
        Assert.True(label.Bounds.Width > 0);
        Assert.True(label.Bounds.Height > 0);
        Assert.InRange(host.Bounds(label).Right, host.Bounds(host.Row("1")).Left, host.Bounds(host.Row("1")).Right);
        Assert.DoesNotContain(host.Row("1").GetVisualDescendants().OfType<TextBlock>(), static text => text.Text == "DP BIN");
    }

    /// <summary>Bar, pin and detail targets expose the supplied title and exact target range to automation.</summary>
    [AvaloniaFact]
    public void AutomationTargetsRetainOriginalNamesAndRanges()
    {
        MemoryCoverageSegmentViewModel segment = OutputLayoutPanelTestHost.Slice(400, 500, "input.bin", slot: "input");
        using OutputLayoutPanelTestHost host = new(new([segment]));
        foreach (Control target in new Control[] { host.Bar.Children[0], host.Pins.Children[0], host.Row("1") })
        {
            string? name = AutomationProperties.GetName(target);
            Assert.Contains("input.bin", name, StringComparison.Ordinal);
            Assert.Contains(segment.AddressRangeLabel, name, StringComparison.Ordinal);
            Assert.Equal(name, ControlAutomationPeer.CreatePeerForElement(target).GetName());
        }
    }

    /// <summary>Only supplied technical facts appear; storage, version and source coordinates remain verbatim.</summary>
    [AvaloniaTheory]
    [InlineData("CRC storage", "flash [0x002BC,0x002C0)")]
    [InlineData("Version field", "flash [0x001F4,0x001F7)")]
    [InlineData("Source read", "input [0x000C8,0x0012C)")]
    public void TechnicalDisclosureKeepsOnlyDeclaredFacts(string label, string value)
    {
        MemoryCoverageSegmentViewModel segment = new("0x00190–0x001F3", "input.bin", "Supplied detail",
            MemoryCoverageFillRole.Source, 100, disposition: MemoryWorkflowDisposition.WillWrite,
            rangeStart: 400, rangeEndExclusive: 500, addressSpaceId: "flash", processingFacts: [new(label, value)]);
        using OutputLayoutPanelTestHost host = new(new([segment]));
        host.Click(host.Row("1"));
        host.Click(host.Technical("1"));

        string[] visible = [.. OutputLayoutPanelTestHost.Body(host.Technical("1")).GetVisualDescendants().OfType<TextBlock>()
            .Where(static text => text.IsEffectivelyVisible).Select(static text => text.Text ?? string.Empty)];
        Assert.Equal(["Address space", "flash", label, value], visible);
        Assert.All(host.Panel.GetVisualDescendants().OfType<Control>(), static control => Assert.Null(ToolTip.GetTip(control)));
    }
}
