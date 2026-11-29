using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.Behaviors;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class XamlControlStyleContractTests
{
    /// <summary>The panel shares theme-aware active colors and visible keyboard focus without moving its geometry.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void OutputLayoutUsesSharedThemeMotionAndFocusContracts(bool useDarkTheme)
    {
        string styles = ReadPresentationFile("Styles/OutputLayoutPanelStyles.axaml");
        Assert.Contains("NfcMemoryInteractionSurfaceBrush",
            ExtractStyle(styles, "Border.outputLayoutRow.active"), StringComparison.Ordinal);
        Assert.Contains("NfcAccentStrongBrush",
            ExtractStyle(styles, "Border.outputLayoutBlock.active"), StringComparison.Ordinal);
        Assert.Contains("NfcMemoryInteractionSurfaceBrush",
            ExtractStyle(styles, "Border.outputLayoutPin.active"), StringComparison.Ordinal);

        string themeTokens = ReadPresentationFile("Styles/ThemeTokens.axaml");
        Assert.Contains("x:Key=\"NfcMemoryInteractionSurfaceBrush\" Color=\"#EEF5FF\"", themeTokens, StringComparison.Ordinal);
        Assert.Contains("x:Key=\"NfcMemoryInteractionSurfaceBrush\" Color=\"#1B3150\"", themeTokens, StringComparison.Ordinal);

        using OutputLayoutPanelTestHost host = new(dark: useDarkTheme);
        Button row = host.Row("1");
        Assert.True(row.Focus(NavigationMethod.Tab));
        host.Layout();
        ContentPresenter presenter = Assert.Single(row.GetVisualDescendants().OfType<ContentPresenter>(),
            static control => control.Name == "PART_ContentPresenter");
        Assert.Equal(new Thickness(0, 0, 0, 1), presenter.BorderThickness);
        Avalonia.Controls.Shapes.Rectangle outline = Assert.Single(row.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Rectangle>(),
            static shape => shape.Name == "OutputLayoutFocusOutline");
        Assert.True(outline.IsVisible);
        Assert.Equal(2, outline.StrokeThickness);
        AssertOutputLayoutBrush(outline.Stroke, "NfcAccentBorderStrongBrush", useDarkTheme);
        host.Key(Key.Enter, PhysicalKey.Enter);
        Assert.True(OutputLayoutPanelTestHost.Body(row).IsVisible);

        foreach (bool reducedMotion in new[] { false, true })
        {
            host.Panel.ReducedMotion = reducedMotion;
            host.Layout();
            Assert.Equal(reducedMotion, row.Classes.Contains("reducedMotion"));
            Assert.True(OutputLayoutPanelTestHost.Body(row).IsVisible);
            Assert.True(row.IsFocused);
            Assert.All(host.Bar.Children.Concat(host.Pins.Children), static control =>
            {
                Assert.Null(control.Transitions);
                Assert.True(control.RenderTransform is null || control.RenderTransform.Value.IsIdentity);
            });
        }
    }

    /// <summary>Hover and focus emphasize every panel block in both themes without changing address bounds.</summary>
    [AvaloniaTheory]
    [InlineData(false, 0)]
    [InlineData(false, 1)]
    [InlineData(false, 2)]
    [InlineData(true, 0)]
    [InlineData(true, 1)]
    [InlineData(true, 2)]
    public void OutputLayoutHighlightPreservesAddressGeometry(bool useDarkTheme, int activeSegmentIndex)
    {
        using OutputLayoutPanelTestHost host = new(dark: useDarkTheme);
        Border block = Assert.IsType<Border>(host.Bar.Children[activeSegmentIndex]);
        Border pin = Assert.IsType<Border>(host.Pins.Children[activeSegmentIndex]);
        string pinLabel = (activeSegmentIndex + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        Button row = host.Row(pinLabel);
        if (activeSegmentIndex == 1)
        {
            host.Click(host.Group(OutputLayoutGroupKind.NotWritten));
        }
        Rect[] restingBounds = [.. host.Bar.Children.Select(static control => control.Bounds)];
        host.Window.MouseMove(host.Bounds(block).Center, RawInputModifiers.None);
        host.Layout();
        Assert.Contains("active", block.Classes);
        Assert.Contains("active", pin.Classes);
        Border rowSurface = Assert.Single(row.GetVisualDescendants().OfType<Border>(),
            static border => border.Classes.Contains("outputLayoutRow"));
        AssertOutputLayoutBrush(rowSurface.Background, "NfcMemoryInteractionSurfaceBrush", useDarkTheme);
        AssertOutputLayoutBrush(pin.Background, "NfcMemoryInteractionSurfaceBrush", useDarkTheme);
        AssertOutputLayoutBrush(block.BorderBrush, "NfcAccentStrongBrush", useDarkTheme);
        Assert.Equal(new Thickness(2), block.BorderThickness);
        Assert.False(OutputLayoutPanelTestHost.Body(row).IsVisible);

        host.Window.MouseMove(new Point(1, 1), RawInputModifiers.None);
        Assert.True(block.Focus(NavigationMethod.Tab));
        host.Layout();
        Assert.Contains("active", block.Classes);
        Assert.Contains("active", rowSurface.Classes);
        AssertOutputLayoutBrush(block.BorderBrush, "NfcAccentStrongBrush", useDarkTheme);
        Assert.Equal(restingBounds, host.Bar.Children.Select(static control => control.Bounds).ToArray());
        Assert.True(block.RenderTransform is null || block.RenderTransform.Value.IsIdentity);
        Assert.True(block.Focusable);
        Assert.False(FocusToolTipBehavior.GetIsEnabled(block));
        Assert.Null(ToolTip.GetTip(block));
        Rect rowBounds = row.Bounds;
        Rect[] textBounds = [.. row.GetVisualDescendants().OfType<TextBlock>().Select(static text => text.Bounds)];
        host.Window.Resources["NfcMemoryInteractionSurfaceBrush"] = Brushes.Magenta;
        host.Layout();
        Assert.Equal(Colors.Magenta, Assert.IsType<ISolidColorBrush>(rowSurface.Background, exactMatch: false).Color);
        Assert.Equal(Colors.Magenta, Assert.IsType<ISolidColorBrush>(pin.Background, exactMatch: false).Color);
        Assert.Equal(rowBounds, row.Bounds);
        Assert.Equal(textBounds, row.GetVisualDescendants().OfType<TextBlock>().Select(static text => text.Bounds).ToArray());
        Assert.Equal(restingBounds, host.Bar.Children.Select(static control => control.Bounds).ToArray());
        using Avalonia.Media.Imaging.Bitmap? frame = host.Window.GetLastRenderedFrame();
        Assert.NotNull(frame);
    }

    /// <summary>Real pointer and keyboard selection disclose details in place while keeping physical address proportions.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void OutputLayoutSelectionKeepsExactTrackGeometry(bool useDarkTheme)
    {
        OutputLayoutPanelModel model = new(
        [
            OutputLayoutPanelTestHost.Slice(1000, 1100, "A", weight: 1),
            OutputLayoutPanelTestHost.Slice(1100, 1300, "B", weight: 1),
            OutputLayoutPanelTestHost.Slice(1300, 2000, "C", weight: 1),
        ]);
        using OutputLayoutPanelTestHost host = new(model, dark: useDarkTheme);
        Rect[] restingBounds = [.. host.Bar.Children.Select(static control => control.Bounds)];
        Rect trackBounds = host.Bounds(host.Bar);
        Assert.InRange(Math.Abs(restingBounds[0].Width - (host.Bar.Bounds.Width * 0.1)), 0, 0.5);
        Assert.InRange(Math.Abs(restingBounds[1].Left - (host.Bar.Bounds.Width * 0.1)), 0, 0.5);
        Assert.InRange(Math.Abs(restingBounds[1].Width - (host.Bar.Bounds.Width * 0.2)), 0, 0.5);
        Assert.InRange(Math.Abs(restingBounds[2].Width - (host.Bar.Bounds.Width * 0.7)), 0, 0.5);

        host.Click(host.Bar.Children[0]);
        Button first = host.Row("1");
        Assert.True(first.IsFocused);
        Assert.True(OutputLayoutPanelTestHost.Body(first).IsVisible);
        Assert.True(host.Bounds(OutputLayoutPanelTestHost.Body(first)).Top >= host.Bounds(first).Bottom);
        Assert.False(OutputLayoutPanelTestHost.Body(host.Technical("1")).IsVisible);
        host.Key(Key.Escape, PhysicalKey.Escape);
        Assert.False(OutputLayoutPanelTestHost.Body(first).IsVisible);
        Assert.True(first.IsFocused);

        Assert.True(host.Pins.Children[1].Focus(NavigationMethod.Tab));
        host.Key(Key.Enter, PhysicalKey.Enter);
        Assert.True(host.Row("2").IsFocused);
        Assert.True(OutputLayoutPanelTestHost.Body(host.Row("2")).IsVisible);
        host.Key(Key.Escape, PhysicalKey.Escape);
        Assert.False(OutputLayoutPanelTestHost.Body(host.Row("2")).IsVisible);
        host.Key(Key.Space, PhysicalKey.Space, " ");
        Assert.True(OutputLayoutPanelTestHost.Body(host.Row("2")).IsVisible);
        Assert.True(host.Row("2").IsFocused);
        Assert.Equal(trackBounds, host.Bounds(host.Bar));
        Assert.Equal(restingBounds, host.Bar.Children.Select(static control => control.Bounds).ToArray());
        Assert.All(host.Panel.GetVisualDescendants().OfType<Control>(),
            static control => Assert.Null(ToolTip.GetTip(control)));
    }

    /// <summary>The shared fill remains passive when the panel owns pointer and keyboard selection.</summary>
    [AvaloniaFact]
    public void MemoryCoverageBaseTemplateAndPanelFillsDoNotPinSelection()
    {
        string template = ExtractDataTemplate(
            ReadPresentationFile("Resources/MainWindowSharedTemplates.axaml"),
            "MemoryCoverageSegmentBarTemplate");
        Assert.Contains("Focusable=\"False\"", template, StringComparison.Ordinal);
        Assert.Contains("MemoryCoverageInteractionBehavior.IsEnabled=\"True\"", template, StringComparison.Ordinal);
        Assert.DoesNotContain("FocusToolTipBehavior.IsEnabled", template, StringComparison.Ordinal);
        Assert.DoesNotContain(" Command=", template, StringComparison.Ordinal);
        Assert.DoesNotContain(" Click=", template, StringComparison.Ordinal);
        Assert.DoesNotContain("Tapped=", template, StringComparison.Ordinal);
        Assert.DoesNotContain("PointerPressed=", template, StringComparison.Ordinal);

        using OutputLayoutPanelTestHost host = new();
        Border[] fills = [.. host.Panel.GetVisualDescendants().OfType<Border>()
            .Where(static border => border.Classes.Contains("memoryCoverageFill"))];
        Assert.NotEmpty(fills);
        Assert.All(fills, static fill =>
        {
            Assert.False(fill.Focusable);
            Assert.False(fill.IsHitTestVisible);
            Assert.False(MemoryCoverageInteractionBehavior.GetIsEnabled(fill));
            Assert.False(FocusToolTipBehavior.GetIsEnabled(fill));
            Assert.DoesNotContain("memoryCoverageBarSegment", fill.Classes);
            Assert.Null(ToolTip.GetTip(fill));
        });
        host.Click(host.Bar.Children[0]);
        Assert.True(host.Row("1").IsFocused);
        Assert.True(OutputLayoutPanelTestHost.Body(host.Row("1")).IsVisible);
    }

    private static void AssertOutputLayoutBrush(IBrush? actual, string key, bool useDarkTheme)
    {
        ThemeVariant theme = useDarkTheme ? ThemeVariant.Dark : ThemeVariant.Light;
        Assert.True(Avalonia.Application.Current!.TryGetResource(key, theme, out object? expected));
        Assert.Equal(
            Assert.IsType<ISolidColorBrush>(expected, exactMatch: false).Color,
            Assert.IsType<ISolidColorBrush>(actual, exactMatch: false).Color);
    }

    /// <summary>Pointer and focus owners keep every linked row/segment state synchronized.</summary>
    [AvaloniaFact]
    public void MemoryCoverageInteractionLinksLogicalRowsAndEverySegment()
    {
        MemoryCoverageSegmentViewModel first = new(
            "0x00000-0x0000F",
            "NF CtrlRAM",
            "Selected bytes",
            MemoryCoverageFillRole.CtrlRamNf,
            10,
            disposition: Application.MemoryLayout.MemoryWorkflowDisposition.WillReplace,
            sourceSlotId: "replace-ctrlram-nf",
            rangeStart: 0,
            rangeEndExclusive: 0x10,
            logicalCoverageGroupId: "slot:replace-ctrlram-nf",
            addressSpaceId: "output");
        MemoryCoverageSegmentViewModel second = new(
            "0x00010-0x0001F",
            "NF CtrlRAM",
            "Retained bytes",
            MemoryCoverageFillRole.CtrlRamNf,
            10,
            disposition: Application.MemoryLayout.MemoryWorkflowDisposition.Kept,
            usesBaseFirmwarePattern: true,
            sourceSlotId: "reference-base",
            rangeStart: 0x10,
            rangeEndExclusive: 0x20,
            logicalCoverageGroupId: "slot:replace-ctrlram-nf",
            addressSpaceId: "output");
        MemoryCoverageLogicalItemViewModel item = new(
            "slot:replace-ctrlram-nf",
            [first, second],
            ShellTextResources.For(ShellLanguage.English));
        MemoryCoverageSegmentViewModel projectedRange = Assert.Single(item.Ranges);
        Assert.Equal("Partially replaced", projectedRange.ChangeLabel);
        Assert.Same(item.Interaction, projectedRange.Interaction);
        var pointerOwner = new object();
        var focusOwner = new object();

        item.Interaction.SetPointerActive(pointerOwner, true);
        Assert.All(item.Segments, segment => Assert.True(segment.Interaction.IsActive));

        second.Interaction.SetFocusActive(focusOwner, true);
        item.Interaction.SetPointerActive(pointerOwner, false);
        Assert.All(item.Segments, segment => Assert.True(segment.Interaction.IsActive));

        second.Interaction.SetFocusActive(focusOwner, false);
        Assert.All(item.Segments, segment => Assert.False(segment.Interaction.IsActive));

        var row = new Border { DataContext = item };
        MemoryCoverageInteractionBehavior.SetIsEnabled(row, true);
        row.RaiseEvent(new FocusChangedEventArgs(InputElement.GotFocusEvent));
        Assert.All(item.Segments, segment => Assert.True(segment.Interaction.IsActive));
        row.RaiseEvent(new FocusChangedEventArgs(InputElement.LostFocusEvent));
        Assert.All(item.Segments, segment => Assert.False(segment.Interaction.IsActive));
    }

    /// <summary>Pointer ownership migrates across recycled DataContexts and clears on exit.</summary>
    [AvaloniaFact]
    public void MemoryCoveragePointerLeaseClearsRecycledDataContext()
    {
        MemoryCoverageLogicalItemViewModel first = CreateInteractionItem("first");
        MemoryCoverageLogicalItemViewModel second = CreateInteractionItem("second");
        var row = new Border
        {
            Width = 80,
            Height = 32,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
            Background = Brushes.Transparent,
            DataContext = first,
        };
        MemoryCoverageInteractionBehavior.SetIsEnabled(row, true);
        var host = new Window
        {
            Width = 200,
            Height = 100,
            Content = row,
        };

        host.Show();
        try
        {
            host.MouseMove(new Point(10, 10), RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            Assert.True(first.Interaction.IsActive);
            Assert.False(row.IsFocused);

            row.DataContext = second;
            Dispatcher.UIThread.RunJobs();
            Assert.False(first.Interaction.IsActive);
            Assert.True(second.Interaction.IsActive);

            host.MouseMove(new Point(180, 80), RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            Assert.False(first.Interaction.IsActive);
            Assert.False(second.Interaction.IsActive);
        }
        finally
        {
            host.Close();
        }
    }

    /// <summary>Focus leases clear on recycle, disable and detach without cancelling another owner.</summary>
    [AvaloniaFact]
    public void MemoryCoverageFocusLeaseCleansLifecycleAndPreservesOtherOwners()
    {
        MemoryCoverageLogicalItemViewModel first = CreateInteractionItem("first");
        MemoryCoverageLogicalItemViewModel second = CreateInteractionItem("second");
        var firstOwner = new Border { Focusable = true, DataContext = first };
        var secondOwner = new Border { Focusable = true, DataContext = first };
        MemoryCoverageInteractionBehavior.SetIsEnabled(firstOwner, true);
        MemoryCoverageInteractionBehavior.SetIsEnabled(secondOwner, true);
        var panel = new StackPanel { Children = { firstOwner, secondOwner } };
        var host = new Window { Content = panel };

        host.Show();
        try
        {
            firstOwner.RaiseEvent(new FocusChangedEventArgs(InputElement.GotFocusEvent));
            secondOwner.RaiseEvent(new FocusChangedEventArgs(InputElement.GotFocusEvent));
            Assert.True(first.Interaction.IsActive);

            firstOwner.DataContext = second;
            Assert.True(first.Interaction.IsActive);
            Assert.True(second.Interaction.IsActive);
            firstOwner.RaiseEvent(new FocusChangedEventArgs(InputElement.LostFocusEvent));
            Assert.False(second.Interaction.IsActive);
            Assert.True(first.Interaction.IsActive);

            secondOwner.IsEnabled = false;
            Assert.False(first.Interaction.IsActive);

            firstOwner.IsEnabled = true;
            firstOwner.RaiseEvent(new FocusChangedEventArgs(InputElement.GotFocusEvent));
            Assert.True(second.Interaction.IsActive);
            _ = panel.Children.Remove(firstOwner);
            Dispatcher.UIThread.RunJobs();
            Assert.False(second.Interaction.IsActive);
        }
        finally
        {
            host.Close();
        }
    }

    private static MemoryCoverageLogicalItemViewModel CreateInteractionItem(string id)
    {
        var segment = new MemoryCoverageSegmentViewModel(
            "0x00000-0x0000F",
            id,
            "Selected bytes",
            MemoryCoverageFillRole.CtrlRamNf,
            10,
            rangeStart: 0,
            rangeEndExclusive: 0x10);
        return new MemoryCoverageLogicalItemViewModel(
            $"slot:{id}",
            [segment],
            ShellTextResources.For(ShellLanguage.English));
    }
}
