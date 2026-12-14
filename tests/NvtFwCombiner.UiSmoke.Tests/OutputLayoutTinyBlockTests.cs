using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Checks the physical ranges behind small targets when the output panel is republished.</summary>
public sealed class OutputLayoutTinyBlockTests
{
    // The NT51929 fixture writes 1,624 bytes at the start of NF and keeps the rest of the region.
    private const long NfStart = 0x1FC00;
    private const long NfEndExclusive = 0x20258;
    private const long ImageLength = 0x40000;
    private const int WindowWidth = 576; // A 484 px rail draws the written fragment at 3 px.

    /// <summary>Returning to A restores the written fragment in its zoom slice and the same hit target.</summary>
    [AvaloniaFact]
    public async Task BankRoundTripKeepsTinyCtrlRamWriteSelectableAtItsOriginalRange()
    {
        MainWindowViewModel shell = await LoadBankAAsync();
        using var host = new OutputLayoutPanelTestHost(shell.Replace.OutputLayout.Current.Panel, width: WindowWidth);
        using IDisposable binding = BindLayout(host, shell.Replace.OutputLayout);
        OutputLayoutDisplayRange original = SelectTinyWrite(host);

        Assert.True(host.Find<RadioButton>("OutputLayout.Bank.A").Focus());
        host.Key(Key.Right, PhysicalKey.ArrowRight);
        Assert.True(host.Panel.Model!.Bank!.IsViewingBankB);
        Assert.Equal("0x40000", host.Panel.Model.StartAddress);
        Assert.DoesNotContain(host.Bar.Children, static block =>
            block.DataContext is MemoryCoverageSegmentViewModel { RangeStart: NfStart });

        host.Key(Key.Left, PhysicalKey.ArrowLeft);
        Assert.False(host.Panel.Model.Bank!.IsViewingBankB);
        Assert.True(host.Find<RadioButton>("OutputLayout.Bank.A").IsFocused);
        // Bank navigation owns focus. Check the rebuilt selection before clicking the bar again.
        Control restored = TinyWrite(host);
        _ = AssertZoomSelection(host, restored);
        host.Window.MouseMove(host.Bounds(restored).Center, RawInputModifiers.None);
        host.Layout();
        Assert.Contains("active", restored.Classes);
        Assert.Equal(original, SelectTinyWrite(host));
    }

    /// <summary>Relocalizing an expanded row preserves its focus, bar emphasis and selected zoom fill.</summary>
    [AvaloniaFact]
    public async Task LanguageChangeKeepsTinyCtrlRamWriteFocusedAndHighlighted()
    {
        MainWindowViewModel shell = await LoadBankAAsync();
        using var host = new OutputLayoutPanelTestHost(shell.Replace.OutputLayout.Current.Panel, width: WindowWidth);
        using IDisposable binding = BindLayout(host, shell.Replace.OutputLayout);
        OutputLayoutDisplayRange original = SelectTinyWrite(host);

        shell.SelectedLanguage = "Traditional Chinese";
        host.Layout();

        Assert.Equal("輸出配置", host.Panel.FindControl<TextBlock>("LayoutTitle")!.Text);
        Assert.Equal(original, AssertFocusedWrite(host));
    }

    /// <summary>Reselecting the Standard inputs redraws the pins and a selected one-byte issue on the same scale.</summary>
    [AvaloniaFact]
    public async Task StandardMergeReselectionKeepsPinRangesAndSelectedIssueMarker()
    {
        using var workspace = TempWorkspace.Create("standard-layout-reselection");
        await using MergeOutputLayoutTestHost merge = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await merge.LoadStandardAsync();
        OutputLayoutPanelModel original = merge.Model;
        using var host = new OutputLayoutPanelTestHost(original);
        using IDisposable binding = BindLayout(host, merge.Shell.Merge.OutputLayout);
        // Supply the panel's selection once, independently of the issue list's revision lifetime.
        MemoryCoverageSegmentViewModel write = original.Rows.First(static row => row.Group == OutputLayoutGroupKind.Write).Members[0];
        OutputLayoutDisplayRange range = Assert.IsType<OutputLayoutDisplayRange>(original.RangeFor(write));
        long middle = range.Start + ((range.EndExclusive - range.Start) / 2);
        var issue = new OutputLayoutDisplayRange(range.Space, middle, middle + 1);
        host.Panel.SelectedIssueRanges = [issue];
        host.Layout();
        (string? Pin, double Left, OutputLayoutDisplayRange Range)[] pins = PinRanges(host);
        Assert.Contains(pins, pin => pin.Range == range);
        AssertIssueMarker(host, issue);

        await merge.LoadStandardAsync();
        host.Layout();

        Assert.NotSame(original, host.Panel.Model);
        Assert.Same(merge.Model, host.Panel.Model);
        Assert.Equal(pins, PinRanges(host));
        AssertIssueMarker(host, issue);
    }

    private static async Task<MainWindowViewModel> LoadBankAAsync()
    {
        MainWindowViewModel shell = await PresentationTestHost.CreateViewModelAsync(TestContext.Current.CancellationToken);
        shell.ShowReplaceCommand.Execute(null);
        await ReplaceOutputLayoutScenarios.LoadAbAsync(shell, AbCtrlRamBankSelection.A);
        Assert.False(shell.Replace.OutputLayout.Current.Panel!.Bank!.IsViewingBankB);
        return shell;
    }

    private static BindingExpressionBase BindLayout(OutputLayoutPanelTestHost host, OutputLayoutPresentationViewModel layout)
    {
        host.Panel.Labels = null; // Use the language of each publication, as on the Replace page.
        return host.Panel.Bind(OutputLayoutPanel.ModelProperty, new Binding("Current.Panel") { Source = layout });
    }

    private static Control TinyWrite(OutputLayoutPanelTestHost host)
    {
        Control block = Assert.Single(host.Bar.Children, static target =>
            target.DataContext is MemoryCoverageSegmentViewModel
            {
                SourceSlotId: "replace-ctrlram-nf", IsSelectedForWrite: true, RangeStart: NfStart, RangeEndExclusive: NfEndExclusive
            });
        Assert.True(block.Width < host.Bar.Bounds.Width * 0.02);
        OutputLayoutPanelAlignmentTests.Near(3, block.Bounds.Width);
        OutputLayoutPanelAlignmentTests.Near(host.Bar.Bounds.Width * NfStart / ImageLength, Canvas.GetLeft(block));
        return block;
    }

    private static OutputLayoutDisplayRange SelectTinyWrite(OutputLayoutPanelTestHost host)
    {
        host.Layout();
        host.Click(TinyWrite(host));
        host.Window.MouseMove(new Point(2, 2), RawInputModifiers.None);
        host.Layout();
        return AssertFocusedWrite(host);
    }

    private static OutputLayoutDisplayRange AssertFocusedWrite(OutputLayoutPanelTestHost host)
    {
        Control block = TinyWrite(host);
        Assert.Contains("active", block.Classes);
        Button row = AssertZoomSelection(host, block);
        Assert.True(row.IsFocused);
        Assert.True(OutputLayoutPanelTestHost.Body(row).IsEffectivelyVisible);
        return Assert.IsType<OutputLayoutDisplayRange>(host.Panel.Model!.RangeFor((MemoryCoverageSegmentViewModel)block.DataContext!));
    }

    private static Button AssertZoomSelection(OutputLayoutPanelTestHost host, Control block)
    {
        MemoryCoverageSegmentViewModel segment = Assert.IsType<MemoryCoverageSegmentViewModel>(block.DataContext);
        Button row = MergeOutputLayoutTestHost.RowFor(host.Panel, segment);
        CtrlRamZoomBar zoom = Assert.Single(OutputLayoutPanelTestHost.Body(row).GetLogicalDescendants().OfType<CtrlRamZoomBar>());
        CtrlRamZoomData data = Assert.IsType<CtrlRamZoomData>(zoom.Data);
        Assert.InRange(zoom.SelectedIndex, 0, data.Slices.Count - 1);
        CtrlRamZoomSlice slice = data.Slices[zoom.SelectedIndex];
        Assert.Equal(segment.AddressSpaceId, data.AddressSpace);
        Assert.Contains(slice.Fills, static fill => !fill.IsKept && fill.Start == NfStart && fill.EndExclusive == NfEndExclusive);
        Button selected = Assert.Single(zoom.GetLogicalDescendants().OfType<Button>(),
            static button => button.Classes.Contains("layoutPartSlice") && button.Classes.Contains("selected"));
        Assert.Equal(slice.AccessibleName, AutomationProperties.GetName(selected));
        return row;
    }

    private static (string? Pin, double Left, OutputLayoutDisplayRange Range)[] PinRanges(OutputLayoutPanelTestHost host)
    {
        return [.. host.Pins.Children.SelectMany(pin => Assert.IsType<OutputLayoutPanelRow[]>(pin.DataContext)
            .SelectMany(static row => row.Members)
            .Select(member => (AutomationProperties.GetAutomationId(pin), Canvas.GetLeft(pin),
                Assert.IsType<OutputLayoutDisplayRange>(host.Panel.Model!.RangeFor(member)))))];
    }

    private static void AssertIssueMarker(OutputLayoutPanelTestHost host, OutputLayoutDisplayRange issue)
    {
        Canvas highlights = host.Panel.FindControl<Canvas>("LayoutIssueHighlights")!;
        Control marker = Assert.Single(highlights.Children);
        Assert.Equal(issue, Assert.IsType<OutputLayoutDisplayRange>(marker.DataContext));
        Assert.Contains("active", marker.Classes);
        Assert.True(marker.IsEffectivelyVisible);
        Assert.Equal(3, marker.Bounds.Width);
        OutputLayoutPanelAlignmentTests.Near(highlights.Bounds.Width * issue.Start / ImageLength, Canvas.GetLeft(marker));
    }
}
