using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>CtrlRAM Replace renders declared, unavailable layout slots using the shared file card.</summary>
public sealed class ReplaceSlotLayoutTests
{
    /// <summary>Each selectable IC shows its declared Initial Code and only the five declared LDC regions.</summary>
    [AvaloniaTheory]
    [InlineData("NT51917", 0x3C000, 0x4000, 0x40000, 0x22000)]
    [InlineData("NT51919", 0, 0x6000, 0, 0)]
    [InlineData("NT51923", 0x3E000, 0x2000, 0, 0)]
    [InlineData("NT51926", 0x3E000, 0x2000, 0, 0)]
    [InlineData("NT51927", 0x3C000, 0x4000, 0x40000, 0x22000)]
    [InlineData("NT51928", 0x3C000, 0x4000, 0x40000, 0x22000)]
    [InlineData("NT51929", 0, 0x6000, 0, 0)]
    [InlineData("NT51932", 0, 0x6000, 0, 0)]
    [InlineData("NT51950", 0, 0xA000, 0x41000, 0x1C000)]
    [InlineData("NT51951", 0, 0xA000, 0x41000, 0x1C000)]
    public async Task CardsFollowSelectedIcAndDeclaredGeometry(string ic, long start, long length, long ldcStart, long ldcLength)
    {
        using TempWorkspace workspace = TempWorkspace.Create("replace-slot-geometry");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace);
        host.Shell.WorkflowSession.SelectedIc = ic;
        host.Render();
        FirmwareSlotViewModel[] slots = [.. host.Shell.Replace.ReplaceLayoutSlots];
        Assert.Equal(ldcLength == 0 ? 1 : 2, slots.Length);
        Assert.Equal("Initial Code", slots[0].Title);
        Assert.Equal(start, slots[0].LayoutRegion!.Range.Start);
        Assert.Equal(length, slots[0].LayoutRegion!.Range.Length);
        if (ldcLength != 0)
        {
            Assert.Equal("LDC", slots[1].Title);
            Assert.Equal(ldcStart, slots[1].LayoutRegion!.Range.Start);
            Assert.Equal(ldcLength, slots[1].LayoutRegion!.Range.Length);
        }
        FirmwareSlotCard[] cards = [.. host.Window.GetVisualDescendants().OfType<FirmwareSlotCard>()
            .Where(static card => card.IsEffectivelyVisible)];
        Assert.Same(host.Shell.Replace.ReplaceBaseSlot, cards[0].DataContext);
        Assert.Equal(slots, cards.Skip(1).Take(slots.Length).Select(static card => card.DataContext));
        Assert.All(slots, slot =>
        {
            Assert.DoesNotContain(slot, host.Shell.Replace.ReplaceSlots);
            Assert.Equal(3, slot.InputGuidanceFacts.Count);
            Assert.Equal(["Max Size", "Target Addr", "Range"], slot.InputGuidanceFacts.Select(static fact => fact.Label));
            Assert.Equal(FormattableString.Invariant($"{slot.LayoutRegion!.Range.Length:N0}\u00a0B"), slot.InputGuidanceFacts[0].Value);
            Assert.Equal(FormattableString.Invariant($"0x{slot.LayoutRegion.Range.Start:X}"), slot.InputGuidanceFacts[1].Value);
            Assert.Equal(FormattableString.Invariant($"0x{slot.LayoutRegion.Range.Start:X}\u20130x{slot.LayoutRegion.Range.EndExclusive - 1:X}"), slot.InputGuidanceFacts[2].Value);
        });
        host.Shell.SelectedLanguage = "Traditional Chinese";
        host.Render();
        Assert.Equal("大小上限", slots[0].InputGuidanceFacts[0].Label);
        host.Capture("replace-slots-" + ic);
    }

    /// <summary>Unavailable cards reject Browse, Drop and slot selection without affecting an accepted build or report.</summary>
    [AvaloniaFact]
    public async Task LayoutCardsRefuseFilesAndPreserveBuildState()
    {
        using TempWorkspace workspace = TempWorkspace.Create("replace-slot-disabled");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadCtrlRamAsync();
        Assert.True(host.Shell.Replace.CanBuildReplace);
        string outputName = host.Shell.Replace.ReplaceOutputFileName;
        string report = host.Shell.Reports.ReportToastText;
        object revision = host.Shell.Replace.ReplaceInputAuthoringRevision;
        string path = workspace.Write("unused.bin", [0xA5]);
        foreach (FirmwareSlotViewModel slot in host.Shell.Replace.ReplaceLayoutSlots)
        {
            FirmwareSlotCard card = Assert.Single(host.Window.GetVisualDescendants().OfType<FirmwareSlotCard>(),
                candidate => ReferenceEquals(candidate.DataContext, slot));
            Assert.False(card.IsEffectivelyEnabled);
            Assert.False(slot.CanSelectFile);
            Button browse = card.FindControl<Button>("BrowseButton")!;
            Button clear = card.FindControl<Button>("ClearButton")!;
            Assert.False(browse.IsEffectivelyEnabled);
            Assert.False(clear.IsEffectivelyEnabled);
            browse.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Border zone = Assert.Single(card.GetVisualDescendants().OfType<Border>(),
                static border => border.Classes.Contains("fileDropZone"));
            Assert.False(DragDrop.GetAllowDrop(zone));
            using DataTransfer transfer = new();
            zone.RaiseEvent(await FirmwareDropProcessSmokeTests.CreateDropEventAsync(
                host.Window.StorageProvider, zone, [path], transfer));
            await host.Shell.WorkflowSession.SetSlotFileAsync(slot.SlotId, path, TestContext.Current.CancellationToken);
            Assert.False(slot.HasFile);
        }
        Assert.True(host.Shell.Replace.CanBuildReplace);
        Assert.Equal(outputName, host.Shell.Replace.ReplaceOutputFileName);
        Assert.Equal(report, host.Shell.Reports.ReportToastText);
        Assert.Equal(revision, host.Shell.Replace.ReplaceInputAuthoringRevision);
    }

    /// <summary>Only Replace optional cards use the shared muted dashed frame, switching to solid after selection.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OptionalFramesTrackSelectionWithoutChangingOtherPages(bool dark)
    {
        using TempWorkspace workspace = TempWorkspace.Create("replace-slot-frames");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace, dark: dark);
        host.Shell.WorkflowSession.SelectedIc = "NT51928";
        host.Render();
        FirmwareSlotCard[] cards = [.. host.Window.GetVisualDescendants().OfType<FirmwareSlotCard>()
            .Where(static card => card.IsEffectivelyVisible)];
        foreach (FirmwareSlotCard card in cards)
        {
            FirmwareSlotViewModel slot = Assert.IsType<FirmwareSlotViewModel>(card.DataContext);
            Rectangle frame = Assert.Single(card.GetVisualDescendants().OfType<Rectangle>());
            Assert.Equal(slot.IsOptional, frame.IsVisible);
            if (!slot.IsOptional) { continue; }
            Assert.Equal([4d, 3d], frame.StrokeDashArray);
            Assert.True(card.TryFindResource("NfcTextMutedBrush", card.ActualThemeVariant, out object? muted));
            Assert.Equal(Assert.IsType<ISolidColorBrush>(muted, exactMatch: false).Color,
                Assert.IsType<ISolidColorBrush>(frame.Stroke, exactMatch: false).Color);
            Assert.DoesNotContain(card.GetVisualDescendants().OfType<Label>(),
                static label => label.Classes.Contains("firmwareSlotRequirement") && label.IsEffectivelyVisible);
        }
        FirmwareSlotCard ctrlRam = cards.First(static card => card.DataContext is FirmwareSlotViewModel { SlotKind: FirmwareSlotKind.CtrlRam });
        FirmwareSlotViewModel ctrlRamSlot = Assert.IsType<FirmwareSlotViewModel>(ctrlRam.DataContext);
        ctrlRamSlot.FilePath = "selected.bin";
        host.Render();
        Assert.False(Assert.Single(ctrlRam.GetVisualDescendants().OfType<Rectangle>()).IsVisible);
        Border solid = Assert.Single(ctrlRam.GetVisualDescendants().OfType<Border>(),
            static border => border.Classes.Contains("fileDropZone"));
        Assert.Equal(new Thickness(1.5), solid.BorderThickness);
        ctrlRamSlot.FilePath = null;
        host.Render();
        Assert.True(Assert.Single(ctrlRam.GetVisualDescendants().OfType<Rectangle>()).IsVisible);
        host.Capture("replace-slot-frames-" + dark);
        host.Shell.ShowMergeCommand.Execute(null);
        host.Render();
        Assert.All(host.Window.GetVisualDescendants().OfType<FirmwareSlotCard>()
            .Where(static card => card.IsEffectivelyVisible), card =>
                Assert.False(Assert.Single(card.GetVisualDescendants().OfType<Rectangle>()).IsVisible));
    }
}
