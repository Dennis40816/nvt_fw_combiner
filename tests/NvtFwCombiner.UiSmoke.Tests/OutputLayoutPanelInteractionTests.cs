// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Pointer, keyboard and publication replacement operate on the actual standalone control.</summary>
public sealed class OutputLayoutPanelInteractionTests
{
    /// <summary>Hover creates one inline and replaces only its content on a switch.</summary>
    [AvaloniaFact]
    public void HoverOpensOneHostAndKeepsTheSameChildAcrossTheSeam()
    {
        using var host = new OutputLayoutPanelTestHost();
        Assert.Null(host.Inline.Child);
        Assert.True(host.Lines[1].Focus(NavigationMethod.Tab));
        host.Window.MouseMove(host.Bounds(host.Lines[0]).Center, RawInputModifiers.None);
        host.Layout();
        Control? first = host.Inline.Child;
        Assert.NotNull(first);
        CtrlRamZoomBar previous = Assert.Single(first.GetVisualDescendants().OfType<CtrlRamZoomBar>());
        Assert.True(host.Lines[1].IsFocused);
        Assert.Contains("active", host.Mapping(0).Classes);
        host.Window.MouseMove(host.Bounds(host.Lines[0]).Center + new Vector(1, 0), RawInputModifiers.None);
        host.Layout();
        Assert.Same(first, host.Inline.Child);
        host.Window.MouseMove(host.Bounds(host.Inline).Center, RawInputModifiers.None);
        host.Layout();
        Assert.Same(first, host.Inline.Child);
        host.Window.MouseMove(host.Bounds(host.Lines[1]).Center, RawInputModifiers.None);
        host.Layout();
        Assert.NotSame(first, host.Inline.Child);
        Assert.Equal(-1, previous.SelectedIndex);
        Assert.Equal(-1, previous.HoveredIndex);
        _ = Assert.Single(host.Panel.GetVisualDescendants().OfType<CtrlRamZoomBar>());
        Assert.DoesNotContain("active", host.Mapping(0).Classes);
        Assert.Contains("active", host.Mapping(2).Classes);
        Assert.DoesNotContain(host.Panel.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.Popup>(), p => p.IsOpen);
    }

    /// <summary>A mouse click never locks the inline. Re-entering the host cancels a pending close.</summary>
    [AvaloniaFact]
    public async Task LeavingTheMapClosesOnlyMouseDetails()
    {
        using var host = new OutputLayoutPanelTestHost();
        host.Click(host.Lines[0]);
        host.Window.MouseMove(new Point(1, 1), RawInputModifiers.None);
        host.Window.MouseMove(host.Bounds(host.Inline).Center, RawInputModifiers.None);
        await Task.Delay(160, TestContext.Current.CancellationToken);
        host.Layout();
        Assert.True(host.Inline.IsVisible);
        host.Window.MouseMove(new Point(1, 1), RawInputModifiers.None);
        await Task.Delay(160, TestContext.Current.CancellationToken);
        host.Layout();
        Assert.False(host.Inline.IsVisible);
        Assert.Null(host.Inline.Child);
        Assert.DoesNotContain("active", host.Mapping(0).Classes);
        Assert.True(host.Lines[0].Focus(NavigationMethod.Tab));
        host.Key(Key.Enter, PhysicalKey.Enter);
        Assert.True(host.Technical.Focus(NavigationMethod.Tab));
        host.Window.MouseMove(host.Bounds(host.Inline).Center, RawInputModifiers.None);
        host.Window.MouseMove(new Point(1, 1), RawInputModifiers.None);
        await Task.Delay(160, TestContext.Current.CancellationToken);
        Assert.True(host.Inline.IsVisible);
        Assert.True(host.Technical.IsFocused);
        host.Key(Key.Tab, PhysicalKey.Tab);
        Assert.True(host.Panel.FindControl<Expander>("LayoutContext")!.IsKeyboardFocusWithin);
        await Task.Delay(160, TestContext.Current.CancellationToken);
        host.Layout();
        Assert.False(host.Inline.IsVisible);
        Assert.DoesNotContain("active", host.Mapping(0).Classes);
    }

    /// <summary>A stationary pointer over NF cannot override a keyboard selection of VN.</summary>
    [AvaloniaFact]
    public void KeyboardSelectionReplacesHoverInDetailsAndMapping()
    {
        MemoryFocusLaneViewModel lane = OutputLayoutPartsTestHost.Lane();
        using var host = new OutputLayoutPanelTestHost(new(lane.Ranges, focusLanes: [lane]));
        host.Click(Assert.Single(host.Lines));
        Button nf = host.Find<Button>("CtrlRamZoom.Slice.0");
        host.Window.MouseMove(host.Bounds(nf).Center, RawInputModifiers.None);
        Assert.Contains("highlighted", nf.Classes);
        Assert.True(nf.Focus(NavigationMethod.Tab));
        host.Key(Key.End, PhysicalKey.End);
        host.Key(Key.Enter, PhysicalKey.Enter);
        Assert.DoesNotContain("highlighted", nf.Classes);
        Assert.DoesNotContain("active", host.Mapping(0).Classes);
        Assert.Contains("active", host.Mapping(2).Classes);
        Assert.Contains(host.Inline.GetVisualDescendants().OfType<TextBlock>(),
            text => text.Text == lane.Ranges[2].AddressRangeLabel);
    }

    /// <summary>Enter and Space each reveal the entry once. Escape inside details returns to the entry.</summary>
    [AvaloniaTheory]
    [InlineData(Key.Enter, PhysicalKey.Enter)]
    [InlineData(Key.Space, PhysicalKey.Space)]
    public void KeyboardUsesOneActiveEntry(Key key, PhysicalKey physical)
    {
        using var host = new OutputLayoutPanelTestHost();
        Assert.True(host.Lines[0].Focus(NavigationMethod.Tab));
        host.Key(key, physical);
        Assert.True(host.Inline.IsVisible);
        Control? content = host.Inline.Child;
        host.Key(key, physical);
        Assert.Same(content, host.Inline.Child);
        Assert.True(host.Technical.Focus(NavigationMethod.Tab));
        host.Key(Key.Escape, PhysicalKey.Escape);
        Assert.False(host.Inline.IsVisible);
        Assert.True(host.Lines[0].IsFocused);
    }

    /// <summary>Directional navigation visits only active line targets and skips unwritten context.</summary>
    [AvaloniaFact]
    public void ArrowAndBoundaryKeysNavigateEntries()
    {
        using var host = new OutputLayoutPanelTestHost();
        Assert.True(host.Lines[0].Focus(NavigationMethod.Tab));
        foreach ((Key key, PhysicalKey physical, int index) in new[] {
            (Key.Right, PhysicalKey.ArrowRight, 1), (Key.Left, PhysicalKey.ArrowLeft, 0),
            (Key.Down, PhysicalKey.ArrowDown, 1), (Key.Up, PhysicalKey.ArrowUp, 0),
            (Key.End, PhysicalKey.End, 1), (Key.Home, PhysicalKey.Home, 0) })
        {
            host.Key(key, physical);
            Assert.True(host.Lines[index].IsFocused);
        }
        Assert.False(host.Inline.IsVisible);
    }

    /// <summary>Escape is consumed only when it collapses the current row or technical disclosure.</summary>
    [AvaloniaFact]
    public void EscapeBubblesWhenItDidNotCollapseAnything()
    {
        using var host = new OutputLayoutPanelTestHost();
        host.Click(host.Lines[0]);
        Assert.True(host.Lines[0].Focus());
        var first = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape };
        host.Lines[0].RaiseEvent(first);
        Assert.True(first.Handled);
        Assert.False(host.Inline.IsVisible);
        var second = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape };
        host.Lines[0].RaiseEvent(second);
        Assert.False(second.Handled);
    }

    /// <summary>Tab and Shift+Tab skip blocks and mapping, visiting each reachable target once.</summary>
    [AvaloniaFact]
    public void TabTraversesOnlyEntriesChildrenAndTechnicalDetails()
    {
        using var host = new OutputLayoutPanelTestHost();
        Assert.True(host.Lines[0].Focus(NavigationMethod.Tab));
        host.Key(Key.Enter, PhysicalKey.Enter);
        host.Key(Key.Tab, PhysicalKey.Tab);
        Assert.True(host.Lines[1].IsFocused);
        host.Key(Key.Tab, PhysicalKey.Tab);
        Button slice = host.Find<Button>("CtrlRamZoom.Slice.0");
        Assert.True(slice.IsFocused);
        host.Key(Key.Tab, PhysicalKey.Tab);
        Assert.True(host.Technical.IsFocused);
        host.Window.KeyPress(Key.Tab, RawInputModifiers.Shift, PhysicalKey.Tab, null);
        host.Window.KeyRelease(Key.Tab, RawInputModifiers.Shift, PhysicalKey.Tab, null);
        host.Layout();
        Assert.True(slice.IsFocused);
    }

    /// <summary>Identity survives localized titles and changed observations, retaining both disclosures and actual focus.</summary>
    [AvaloniaFact]
    public void ReplacementRetainsExpansionAndFocusForExistingIdentity()
    {
        using var host = new OutputLayoutPanelTestHost();
        host.Click(host.Lines[0]);
        host.Click(host.Technical);
        Assert.True(host.Technical.Focus(NavigationMethod.Tab));
        host.Panel.Model = new([
            OutputLayoutPanelTestHost.Slice(0, 0x6000, "Renamed input", disposition: MemoryWorkflowDisposition.WillWrite,
                observed: MemoryObservedChange.Changed, slot: "dp"),
            OutputLayoutPanelTestHost.Slice(0x7000, 0x40000, "TP BIN", slot: "tp")]);
        host.Layout();
        Assert.True(host.Inline.IsVisible);
        Assert.True(OutputLayoutPanelTestHost.Body(host.Technical).IsVisible);
        Assert.True(host.Technical.IsFocused);
    }

    /// <summary>Removed identities discard expansion and focus, including when a later publication adds the range again.</summary>
    [AvaloniaFact]
    public void RemovedIdentityDropsItsExpansionAndFocus()
    {
        using var host = new OutputLayoutPanelTestHost();
        host.Click(host.Lines[0]);
        Button removed = host.Lines[0];
        Assert.True(removed.Focus());
        host.Panel.Model = new([OutputLayoutPanelTestHost.Slice(0x7000, 0x40000, "TP BIN", slot: "tp")]);
        host.Layout();
        Assert.False(removed.IsFocused);
        Assert.False(host.Inline.IsVisible);
        host.Panel.Model = OutputLayoutPanelTestHost.Example();
        host.Layout();
        Assert.False(host.Inline.IsVisible);
    }

    /// <summary>The Issues action forwards the supplied segment identity without classifying its message.</summary>
    [AvaloniaFact]
    public void WarningActionRaisesHostNavigationWithTheOriginalSegment()
    {
        MemoryCoverageSegmentViewModel segment = OutputLayoutPanelTestHost.Slice(0, 100, "DP", severity: MemoryDiagnosticSeverity.Warning, slot: "dp");
        using var host = new OutputLayoutPanelTestHost(new([segment], warningCount: 1, canRequestIssue: true));
        OutputLayoutIssueRequestedEventArgs? received = null;
        host.Panel.IssueRequested += (_, args) => received = args;
        host.Click(host.Lines[0]);
        host.Click(host.Find<Button>("OutputLayout.ShowIssue"));
        Assert.NotNull(received);
        Assert.Same(segment, received.Segment);
        Assert.Equal("dp", received.SourceSlotId);
    }

    /// <summary>A removed warning action returns focus to its surviving row rather than discarding the row's focus.</summary>
    [AvaloniaFact]
    public void ClearingAWarningKeepsFocusOnItsSurvivingRow()
    {
        using var host = new OutputLayoutPanelTestHost(new([
            OutputLayoutPanelTestHost.Slice(0, 100, "DP", severity: MemoryDiagnosticSeverity.Warning, slot: "dp")], warningCount: 1, canRequestIssue: true));
        host.Click(host.Lines[0]);
        Assert.True(host.Find<Button>("OutputLayout.ShowIssue").Focus(NavigationMethod.Tab));
        host.Panel.Model = new([OutputLayoutPanelTestHost.Slice(0, 100, "DP", slot: "dp")]);
        host.Layout();
        Assert.True(host.Lines[0].IsFocused);
        Assert.True(host.Inline.IsVisible);
    }

    /// <summary>Changing reduced motion leaves current expansion intact and propagates to generated controls.</summary>
    [AvaloniaFact]
    public void ReducedMotionDoesNotResetDisclosures()
    {
        using var host = new OutputLayoutPanelTestHost();
        host.Click(host.Lines[0]);
        host.Panel.ReducedMotion = false;
        host.Panel.ReducedMotion = true;
        host.Layout();
        Assert.True(host.Inline.IsVisible);
        Assert.Contains("reducedMotion", host.Lines[0].Classes);
        Assert.Null(host.Bar.Children[0].Transitions);
    }

    /// <summary>Keyboard focus uses the shared visible-focus theme, and every disclosure uses right/down geometry.</summary>
    [AvaloniaFact]
    public void SharedFocusAndChevronGeometryRemainVisible()
    {
        using var host = new OutputLayoutPanelTestHost();
        Assert.True(host.Lines[0].Focus(NavigationMethod.Tab));
        host.Layout();
        ContentPresenter presenter = Assert.Single(host.Lines[0].GetVisualDescendants().OfType<ContentPresenter>(),
            static control => control.Name == "PART_ContentPresenter");
        Assert.Equal(new Thickness(0, 0, 0, 1), presenter.BorderThickness);
        Avalonia.Controls.Shapes.Rectangle outline = Assert.Single(host.Lines[0].GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Rectangle>(),
            static shape => shape.Name == "OutputLayoutFocusOutline");
        Assert.True(outline.IsVisible);
        host.Key(Key.Enter, PhysicalKey.Enter);
        Avalonia.Controls.Shapes.Path chevron = Assert.Single(host.Technical.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>());
        Assert.True(chevron.Data!.Bounds.Height > chevron.Data.Bounds.Width);
        host.Click(host.Technical);
        Assert.True(chevron.Data.Bounds.Width > chevron.Data.Bounds.Height);
    }
}
