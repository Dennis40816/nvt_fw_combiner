using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Reviews the existing Standard LDC card with synthetic selection states.</summary>
public sealed class LdcSlotCardTests
{
    /// <summary>Neutral Optional chrome is localized; terminal and required card chrome stays unchanged.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task LdcStatesKeepOptionalGuidanceAndExistingSemanticCards(bool dark, bool chinese)
    {
        using var workspace = TempWorkspace.Create("ldc-card-states");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, width: 1280, height: 800, dark: dark, chinese: chinese);
        host.Shell.WorkflowSession.SelectedIc = "NT51928";
        FirmwareSlotViewModel ldc = Assert.Single(host.Shell.Merge.MergeSlots, slot => slot.IsOptional);
        ldc.ClearSelectionReadiness();
        ldc.ClearInputInspection();
        host.Render();
        FirmwareSlotCard card = CardFor(host, ldc);
        Label badge = Assert.Single(card.GetVisualDescendants().OfType<Label>(),
            label => label.Classes.Contains("firmwareSlotRequirement"));
        TextBlock description = Assert.Single(card.GetVisualDescendants().OfType<TextBlock>(),
            text => text.Classes.Contains("mutedText") && text.Text == ldc.Description);
        ToggleButton semantic = Assert.Single(card.GetVisualDescendants().OfType<ToggleButton>(),
            button => button.Classes.Contains("slotStateAction"));
        Button clear = card.FindControl<Button>("ClearButton")!;
        Button filename = card.FindControl<Button>("SlotFileName")!;
        Border surface = Assert.Single(card.GetVisualDescendants().OfType<Border>(),
            border => border.Classes.Contains("fileDropZone"));
        Assert.Equal(chinese ? "選填" : "Optional", badge.Content);
        Assert.True(badge.IsEffectivelyVisible);
        Assert.True(description.IsEffectivelyVisible);
        Assert.False(semantic.IsEffectivelyVisible);
        Assert.False(clear.IsEnabled);
        Assert.Equal(BrushColor(host, "NfcSurfaceBrush"), Assert.IsType<ISolidColorBrush>(surface.Background, exactMatch: false).Color);
        Assert.Equal(BrushColor(host, "NfcTextSecondaryBrush"), Assert.IsType<ISolidColorBrush>(badge.Foreground, exactMatch: false).Color);
        Assert.Equal(BrushColor(host, "NfcTextDisabledBrush"), Assert.IsType<ISolidColorBrush>(clear.Foreground, exactMatch: false).Color);
        Assert.Contains(card.GetVisualDescendants().OfType<TextBlock>(),
            text => text.IsEffectivelyVisible && text.Text == (chinese ? "尚未選擇 BIN" : "No BIN selected"));

        ldc.FilePath = workspace.Write("ldc.bin", [0x10, 0x20, 0x30, 0x40]);
        host.Render();
        Assert.True(badge.IsEffectivelyVisible);
        Assert.True(description.IsEffectivelyVisible);
        Assert.True(filename.IsEffectivelyVisible);
        Assert.True(host.Bounds(description).Bottom <= host.Bounds(filename).Top);
        Assert.False(semantic.IsEffectivelyVisible);
        Assert.False(ldc.IsSemanticStateVerified);
        Assert.True(clear.IsEnabled);
        Assert.Equal(BrushColor(host, "NfcDangerTextBrush"), Assert.IsType<ISolidColorBrush>(clear.Foreground, exactMatch: false).Color);
        Assert.Equal(BrushColor(host, "NfcAccentSurfaceSubtleBrush"), Assert.IsType<ISolidColorBrush>(surface.Background, exactMatch: false).Color);

        foreach (FirmwareInputInspectionSeverity severity in Enum.GetValues<FirmwareInputInspectionSeverity>())
        {
            ldc.SetInputInspection(severity, "Synthetic LDC inspection");
            host.Render();
            Assert.False(badge.IsEffectivelyVisible);
            Assert.False(description.IsEffectivelyVisible);
            Assert.True(semantic.IsEffectivelyVisible);
            Assert.Equal(severity == FirmwareInputInspectionSeverity.Valid, ldc.IsSemanticStateVerified);
            Assert.Equal(severity == FirmwareInputInspectionSeverity.Warning, ldc.IsSemanticStateWarning);
            Assert.Equal(severity == FirmwareInputInspectionSeverity.Blocking, ldc.IsSemanticStateError);
            Assert.Equal(severity == FirmwareInputInspectionSeverity.Blocking,
                card.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Classes.Contains("slotStateDetail")).IsEffectivelyVisible);
        }
        ldc.SetInputInspectionPending("Synthetic pending inspection");
        host.Render();
        Assert.True(ldc.IsSemanticStateChecking);
        Assert.True(semantic.IsEffectivelyVisible);
        Assert.False(badge.IsEffectivelyVisible);
        ldc.ClearInputInspection();
        host.Render();
        Assert.True(badge.IsEffectivelyVisible);
        Assert.True(description.IsEffectivelyVisible);

        ldc.FilePath = null;
        host.Render();
        Assert.False(clear.IsEnabled);
        Assert.True(badge.IsEffectivelyVisible);
        Assert.True(description.IsEffectivelyVisible);
        Assert.False(filename.IsEffectivelyVisible);
        Assert.Equal(BrushColor(host, "NfcTextDisabledBrush"), Assert.IsType<ISolidColorBrush>(clear.Foreground, exactMatch: false).Color);

        foreach (FirmwareSlotViewModel required in host.Shell.Merge.MergeSlots.Where(slot => slot != ldc))
        {
            Assert.False(required.IsOptional);
            required.ClearSelectionReadiness();
            required.ClearInputInspection();
            FirmwareSlotCard requiredCard = CardFor(host, required);
            required.FilePath = workspace.PathFor(required.SlotId + ".bin");
            host.Render();
            Assert.True(required.IsSemanticStateChecking);
            Assert.False(required.IsRequirementLabelVisible);
            Assert.False(requiredCard.Display.IsStandardGuidanceVisible);
            foreach (FirmwareInputInspectionSeverity severity in Enum.GetValues<FirmwareInputInspectionSeverity>())
            {
                required.SetInputInspection(severity, "Synthetic required inspection");
                host.Render();
                Assert.False(required.IsRequirementLabelVisible);
                Assert.False(requiredCard.Display.IsStandardGuidanceVisible);
                Assert.True(required.HasSemanticState);
            }
            required.FilePath = null;
            required.ClearInputInspection();
            host.Render();
            Assert.True(required.IsRequirementLabelVisible);
            Assert.True(requiredCard.Display.IsStandardGuidanceVisible);
        }
    }

    /// <summary>Changing the requirement refreshes neutral chrome without suppressing typed readiness.</summary>
    [Fact]
    public void OptionalSelectionRetainsExplicitCheckingAndReadinessStates()
    {
        var slot = new FirmwareSlotViewModel("synthetic", "BIN", "Synthetic guidance", FirmwareSlotKind.Dp)
        {
            FilePath = "synthetic.bin",
        };
        var notifications = new List<string?>();
        slot.PropertyChanged += (_, args) => notifications.Add(args.PropertyName);
        slot.IsOptional = true;
        Assert.True(slot.IsRequirementLabelVisible);
        Assert.Contains(nameof(slot.IsRequirementLabelVisible), notifications);
        slot.SetSelectionReadiness(ResolvedChildReadiness.Ready, "Ready", "Synthetic ready", "Synthetic ready");
        Assert.True(slot.IsRequirementLabelVisible);
        foreach (ResolvedChildReadiness readiness in new[] { ResolvedChildReadiness.PendingInput, ResolvedChildReadiness.NotApplicable, ResolvedChildReadiness.Blocked })
        {
            slot.SetSelectionReadiness(readiness, "Synthetic state", "Synthetic detail", "Synthetic automation");
            Assert.True(slot.HasSemanticState);
            Assert.False(slot.IsRequirementLabelVisible);
        }
        slot.ClearSelectionReadiness();
        slot.SetInputInspectionPending("Synthetic checking");
        Assert.True(slot.IsSemanticStateChecking);
        Assert.False(slot.IsRequirementLabelVisible);
        slot.ClearInputInspection();
        Assert.True(slot.IsRequirementLabelVisible);
        slot.IsOptional = false;
        Assert.True(slot.IsSemanticStateChecking);
        Assert.False(slot.IsRequirementLabelVisible);
    }

    /// <summary>Checks all published Merge modes rather than assuming DP and TP are always required.</summary>
    [Fact]
    public void PublishedMergeOptionalInputsAreLdcAndTheSeparateDummyDisplay()
    {
        MainWindowViewModel shell = PresentationTestHost.CreateProductViewModel();
        shell.ShowMergeCommand.Execute(null);
        string[] ics = [.. shell.WorkflowSession.IcChoices];
        var optionalIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (string ic in ics)
        {
            shell.WorkflowSession.SelectedIc = ic;
            foreach (string mode in shell.Merge.MergeModeChoices.ToArray())
            {
                shell.Merge.SelectedMergeMode = mode;
                foreach (FirmwareSlotViewModel slot in shell.Merge.MergeSlots.Where(static slot => slot.IsOptional))
                {
                    Assert.Equal(ExperienceIds.StandardMerge, mode);
                    _ = optionalIds.Add(slot.SlotId);
                }
            }
        }
        Assert.Equal([CompositionSlotIds.MergeLdc], optionalIds.Order(StringComparer.Ordinal));
        Assert.True(shell.Merge.DummyDpDisplaySlot.IsOptional);
        Assert.False(shell.Merge.DummyDpDisplaySlot.HasFile);
    }

    private static FirmwareSlotCard CardFor(MergeOutputLayoutTestHost host, FirmwareSlotViewModel slot)
    {
        return Assert.Single(host.Window.GetVisualDescendants().OfType<FirmwareSlotCard>(),
            card => ReferenceEquals(card.DataContext, slot));
    }

    private static Color BrushColor(MergeOutputLayoutTestHost host, string key)
    {
        Assert.True(host.Window.TryFindResource(key, host.Window.ActualThemeVariant, out object? value));
        return Assert.IsType<ISolidColorBrush>(value, exactMatch: false).Color;
    }

    /// <summary>Captures identical production pages before and after the card correction.</summary>
    [AvaloniaTheory]
    [InlineData("empty", false)]
    [InlineData("selected", false)]
    [InlineData("error", false)]
    [InlineData("selected", true)]
    public async Task CaptureStandardLdcCard(string state, bool dark)
    {
        using var workspace = TempWorkspace.Create("ldc-card-capture");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, width: 1280, height: 800, dark: dark);
        host.Shell.WorkflowSession.SelectedIc = "NT51928";
        host.Shell.Merge.SelectedMergeMode = ExperienceIds.StandardMerge;
        FirmwareSlotViewModel ldc = Assert.Single(host.Shell.Merge.MergeSlots, slot => slot.IsOptional);
        Assert.Equal("merge-ldc", ldc.SlotId);
        ldc.ClearSelectionReadiness();
        ldc.ClearInputInspection();
        if (state != "empty") { ldc.FilePath = workspace.Write("ldc.bin", [0x10, 0x20, 0x30, 0x40]); }
        if (state == "error")
        {
            ldc.SetInputInspection(FirmwareInputInspectionSeverity.Blocking, "Synthetic LDC input error");
        }
        host.Render();
        FirmwareSlotCard card = Assert.Single(host.Window.GetVisualDescendants().OfType<FirmwareSlotCard>(),
            card => ReferenceEquals(card.DataContext, ldc));
        Assert.True(card.IsEffectivelyVisible);
        Assert.InRange(host.Bounds(card).Bottom, 1, 800);
        Assert.Equal(state != "empty", card.FindControl<Button>("ClearButton")!.IsEnabled);
        host.Capture($"ldc-{state}-{(dark ? "dark" : "light")}");
    }
}
