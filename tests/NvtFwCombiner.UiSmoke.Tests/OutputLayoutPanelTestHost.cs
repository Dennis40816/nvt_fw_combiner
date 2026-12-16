// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Shared synthetic host for the standalone layered panel; no workflow page is involved.</summary>
internal sealed class OutputLayoutPanelTestHost : IDisposable
{
    internal OutputLayoutPanelTestHost(OutputLayoutPanelModel? model = null, int width = 1280, bool dark = false,
        ShellLanguage language = ShellLanguage.English, TimeProvider? clock = null)
    {
        Panel = new OutputLayoutPanel(clock ?? TimeProvider.System)
        {
            Model = model ?? Example(language),
            Labels = ShellTextResources.For(language),
            ReducedMotion = true,
        };
        Window = new Window
        {
            Width = width,
            Height = 1000,
            RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light,
            Content = new Border { Padding = new Thickness(28), Child = Panel, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top },
        };
        Window.Show();
        Layout();
    }

    internal OutputLayoutPanel Panel { get; }
    internal Window Window { get; }
    internal Canvas Bar => Panel.FindControl<Canvas>("LayoutBar")!;
    internal Button[] Lines => LinesOf(Panel);
    internal Border Inline => Panel.FindControl<Border>("LayoutInline")!;
    internal Border Mapping(int index)
    {
        return (Border)Panel.FindControl<StackPanel>("LayoutMapping")!.Children[index];
    }

    internal Button Technical => Find<Button>("OutputLayout.Technical");

    internal static Button[] LinesOf(OutputLayoutPanel panel)
    {
        return [.. panel.FindControl<Canvas>("LayoutLines")!.Children.OfType<Button>()];
    }

    internal static Border MappingFor(OutputLayoutPanel panel, MemoryCoverageSegmentViewModel segment)
    {
        return Assert.Single(panel.FindControl<StackPanel>("LayoutMapping")!.Children.Cast<Border>(),
            control => ((OutputLayoutPanelRow)control.DataContext!).Members.Any(member => Matches(member, segment)));
    }

    private static bool Matches(MemoryCoverageSegmentViewModel member, MemoryCoverageSegmentViewModel segment)
    {
        var identity = OutputLayoutRowIdentity.For(segment);
        return OutputLayoutRowIdentity.For(member) == identity ||
            member.DisplayParts.Any(part => Matches(part, segment));
    }

    internal static Button LineFor(OutputLayoutPanel panel, MemoryCoverageSegmentViewModel segment)
    {
        return Assert.Single(LinesOf(panel), button => ((OutputLayoutPanelRow)button.DataContext!).Bands
            .SelectMany(static band => band.Ranges).Any(member => Matches(member, segment)));
    }

    internal static void Open(Window window, OutputLayoutPanel panel, MemoryCoverageSegmentViewModel segment)
    {
        Button entry = LineFor(panel, segment);
        Assert.True(entry.Focus(NavigationMethod.Tab));
        Border mapping = MappingFor(panel, segment);
        Button row = mapping.GetVisualDescendants().OfType<Button>().First(static button => button.Classes.Contains("outputLayoutMappingButton"));
        ControlAutomationPeer.CreatePeerForElement(row).GetProvider<IExpandCollapseProvider>()!.Expand();
        window.UpdateLayout();
        Border inline = panel.FindControl<Border>("LayoutInline")!;
        Assert.True(inline.IsEffectivelyVisible);
        MemoryCoverageSegmentViewModel requested = Leaves(segment).First();
        Button? target = inline.GetVisualDescendants().OfType<Button>().FirstOrDefault(button =>
            button.IsEffectivelyVisible && button.Classes.Contains("outputLayoutMappingButton") &&
            button.DataContext is MemoryCoverageSegmentViewModel member && Matches(member, requested));
        while (target is not null)
        {
            ControlAutomationPeer.CreatePeerForElement(target).GetProvider<IExpandCollapseProvider>()!.Expand();
            window.UpdateLayout();
            MemoryCoverageSegmentViewModel selected = (MemoryCoverageSegmentViewModel)target.DataContext!;
            if (OutputLayoutRowIdentity.For(selected) == OutputLayoutRowIdentity.For(requested)) { break; }
            target = inline.GetVisualDescendants().OfType<Button>().FirstOrDefault(button =>
                button.IsEffectivelyVisible && button.Classes.Contains("outputLayoutMappingButton") &&
                button.DataContext is MemoryCoverageSegmentViewModel member && member != selected && Matches(member, requested));
        }
        window.UpdateLayout();
    }

    internal static Button TargetFor(Border inline, MemoryCoverageSegmentViewModel segment)
    {
        return Assert.Single(inline.GetVisualDescendants().OfType<Button>(), button =>
            button.IsEffectivelyVisible && button.Focusable && button.Classes.Contains("outputLayoutMappingButton") && button.DataContext is MemoryCoverageSegmentViewModel member &&
            Matches(member, segment));
    }

    internal static void AssertDetails(Window window, OutputLayoutPanel panel, MemoryCoverageSegmentViewModel segment)
    {
        foreach (MemoryCoverageSegmentViewModel leaf in Leaves(segment))
        {
            Open(window, panel, leaf);
            Control body = panel.FindControl<Border>("LayoutInline")!;
            MemoryCoverageSegmentViewModel displayed = leaf;
            Assert.Contains(body.GetVisualDescendants().OfType<TextBlock>(),
                text => text.IsEffectivelyVisible && text.Text == displayed.AddressRangeLabel);
            Assert.Contains(body.GetVisualDescendants().OfType<TextBlock>(),
                text => text.IsEffectivelyVisible && text.Text == displayed.SourceLabel);
            Assert.Contains(body.GetVisualDescendants().OfType<TextBlock>(),
                text => text.IsEffectivelyVisible && text.Text == displayed.SizeValue);
            Assert.Contains(body.GetVisualDescendants().OfType<TextBlock>(),
                text => text.IsEffectivelyVisible && text.Text == displayed.PreservationSummary);
            Button technical = Assert.Single(body.GetVisualDescendants().OfType<Button>(),
                static button => AutomationProperties.GetAutomationId(button) == "OutputLayout.Technical");
            if (!Body(technical).IsVisible) { technical.Command!.Execute(null); }
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.Contains(Body(technical).GetVisualDescendants().OfType<TextBlock>(),
                text => text.IsEffectivelyVisible && text.Text == displayed.AddressSpaceId);
            string?[] facts = [.. Body(technical).GetVisualDescendants().OfType<TextBlock>()
                .Where(static text => text.IsEffectivelyVisible).Select(static text => text.Text)];
            foreach (MemoryRegionFact fact in displayed.ProcessingFacts.Concat(displayed.DisplayParts.SelectMany(static part => part.ProcessingFacts)))
            {
                Assert.Contains(fact.Label, facts);
                Assert.Contains(fact.Value, facts);
            }
            if (displayed.HasAdditionalDetail) { Assert.Contains(displayed.Detail, facts); }
            foreach (DiffDlmPreservationDetailViewModel detail in displayed.PreservationDetails)
            {
                Assert.Contains(detail.IcLabel, facts);
                Assert.Contains(detail.BlockLabel, facts);
                Assert.Contains(detail.ArtifactRangeLabel, facts);
                Assert.Contains(detail.FlashRangeLabel, facts);
                Assert.Contains(detail.DispositionLabel, facts);
            }
            Assert.All(body.GetVisualDescendants().OfType<TextBlock>().Where(static text => text.IsEffectivelyVisible),
                text => Assert.True(text.TranslatePoint(new Point(text.Bounds.Width, 0), panel)!.Value.X <= panel.Bounds.Width + 0.5));
            Button header = MappingFor(panel, leaf).GetVisualDescendants().OfType<Button>()
                .First(static button => button.Classes.Contains("outputLayoutMappingButton"));
            _ = header.Focus(NavigationMethod.Tab);
            window.KeyPress(Avalonia.Input.Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            window.KeyRelease(Avalonia.Input.Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.False(body.IsVisible);
            Assert.True(header.IsFocused);
            Assert.DoesNotContain(window.GetVisualDescendants(), static control => control.Name is "MemorySliceCard" or "MemoryLocalView");
        }
    }

    private static IEnumerable<MemoryCoverageSegmentViewModel> Leaves(MemoryCoverageSegmentViewModel segment)
    {
        return segment.DisplayParts.Count == 0 ? [segment] : segment.DisplayParts.SelectMany(Leaves);
    }

    internal T Find<T>(string id) where T : Control
    {
        return Assert.Single(Panel.GetVisualDescendants().OfType<T>(),
            control => string.Equals(AutomationProperties.GetAutomationId(control), id, StringComparison.Ordinal));
    }

    internal static Control Body(Button header)
    {
        return ((StackPanel)header.Parent!).Children[1];
    }

    /// <summary>Transforms the complete control bounds into the host window's coordinate space.</summary>
    internal Rect Bounds(Control control)
    {
        return new Rect(control.Bounds.Size).TransformToAABB(control.TransformToVisual(Window)!.Value);
    }

    internal void Click(Control target)
    {
        Point point = Bounds(target).Center;
        Window.MouseMove(point, RawInputModifiers.None);
        Window.MouseDown(point, MouseButton.Left);
        Window.MouseUp(point, MouseButton.Left);
        Layout();
    }

    internal void Key(Key key, PhysicalKey physicalKey, string? symbol = null)
    {
        Window.KeyPress(key, RawInputModifiers.None, physicalKey, symbol);
        Window.KeyRelease(key, RawInputModifiers.None, physicalKey, symbol);
        Layout();
    }

    internal void Layout()
    {
        Dispatcher.UIThread.RunJobs();
        Window.UpdateLayout();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    public void Dispose()
    {
        Window.Close();
    }

    internal static MemoryCoverageSegmentViewModel Parent(params MemoryCoverageSegmentViewModel[] children)
    {
        long start = children.Min(static item => item.RangeStart!.Value);
        long end = children.Max(static item => item.RangeEndExclusive!.Value);
        return new("Parent", "Input BIN", "Published input", MemoryCoverageFillRole.Tp, end - start,
            disposition: MemoryWorkflowDisposition.WillWrite, rangeStart: start, rangeEndExclusive: end,
            addressSpaceId: "flash", displayTitle: "Input BIN", displayParts: children, sourceSlotId: "parent");
    }

    internal static OutputLayoutPanelModel Example(ShellLanguage language = ShellLanguage.English)
    {
        return new(
        [Slice(0, 0x6000, "DP BIN", role: MemoryCoverageFillRole.Dp, slot: "dp", language: language),
            Slice(0x6000, 0x7000, language == ShellLanguage.English ? "Unmapped" : "未對應",
                MemoryWorkflowDisposition.Blank, language: language),
            Slice(0x7000, 0x40000, "TP BIN", role: MemoryCoverageFillRole.Tp, slot: "tp", language: language)],
        "256 KiB", "0x00000–0x3FFFF", "0x00000", "0x3FFFF", text: ShellTextResources.For(language));
    }

    internal static MemoryCoverageSegmentViewModel Slice(long start, long end, string title,
        MemoryWorkflowDisposition disposition = MemoryWorkflowDisposition.WillWrite,
        MemoryObservedChange observed = MemoryObservedChange.NotObserved,
        MemoryDiagnosticSeverity severity = MemoryDiagnosticSeverity.None,
        MemoryCoverageFillRole role = MemoryCoverageFillRole.Neutral, string? artifact = null, string? slot = null,
        ShellLanguage language = ShellLanguage.English, double? weight = null,
        string space = "flash", MemoryContentRole contentRole = MemoryContentRole.General)
    {
        var text = ShellTextResources.For(language);
        string address = FormattableString.Invariant($"0x{start:X5}–0x{end - 1:X5}");
        return new(address, disposition == MemoryWorkflowDisposition.Blank ? text.MemorySourceNotAssignedLabel : title,
            disposition == MemoryWorkflowDisposition.Blank ? text.MemorySourceNotAssignedDetail : text.FormatOutputLayoutSourceDetail(title, disposition),
            role, weight ?? (end - start), disposition, observed, severity,
            usesBaseFirmwarePattern: disposition == MemoryWorkflowDisposition.Kept, regionId: "region", sourceSlotId: slot,
            text: text, rangeStart: start, rangeEndExclusive: end, addressRangeLabel: address,
            displayTitle: title, addressSpaceId: space, contentRole: contentRole,
            contentArtifactIdentity: artifact);
    }
}
