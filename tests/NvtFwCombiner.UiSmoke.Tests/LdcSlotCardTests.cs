using Avalonia;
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

/// <summary>Checks Standard and AB Merge cards with an optional LDC input.</summary>
public sealed class LdcSlotCardTests
{
    /// <summary>Only required files count toward completion, but an optional file can warn or block.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AbReadinessCountsRequiredSelectionsAndIncludesLdcIssues(bool chinese)
    {
        MainWindowViewModel shell = OpenNt51951Merge(ExperienceIds.AbMerge);
        if (chinese) { shell.SelectedLanguage = "Traditional Chinese"; }
        ShellTextResources text = shell.Text;
        IReadOnlyDictionary<string, FirmwareSlotViewModel> slots = shell.Merge.AbMergeSlotsByAddressSpace;
        FirmwareSlotViewModel ldc = slots[CompositionAddressSpaceIds.LdcInput];
        FirmwareSlotViewModel tpB = slots[CompositionAddressSpaceIds.TpBInput];
        slots[CompositionAddressSpaceIds.DpAbInput].FilePath = "dp-ab.bin";
        slots[CompositionAddressSpaceIds.TpAInput].FilePath = "tp-a.bin";
        tpB.FilePath = "tp-b.bin";

        Assert.False(ldc.HasFile);
        Assert.Equal(text.Get("AbReady"), shell.Merge.MergeReadinessStatus);

        ldc.FilePath = "ldc.bin";
        tpB.FilePath = null;
        Assert.Equal(text.Get("AbInputsMissing") + Environment.NewLine +
            text.Format("AbSelectionCount", 2, 3) + " · DP_AB, TPA, TPB", shell.Merge.MergeReadinessStatus);

        tpB.FilePath = "tp-b.bin";
        ldc.SetInputInspection(FirmwareInputInspectionSeverity.Warning, "LDC warning");
        Assert.Equal(text.Format("AbInputWarnings", text.Format("WarningCount", 1) + " · ldc.bin"),
            shell.Merge.MergeReadinessStatus);
        ldc.SetInputInspection(FirmwareInputInspectionSeverity.Blocking, "LDC error");
        Assert.Equal(text.Format("AbInputBlocked",
            text.Format("AbErrorCount", 1) + text.Format("AbSelectionCount", 3, 3) + " · ldc.bin"), shell.Merge.MergeReadinessStatus);
    }

    /// <summary>Dummy readiness lists only the two required TP cards in display order.</summary>
    [Fact]
    public async Task DummyReadinessListsOnlyRequiredTpCards()
    {
        MainWindowViewModel shell = OpenNt51951Merge(ExperienceIds.AbMerge);
        await shell.WorkflowSession.SetAbDummyDpModeAsync(true, TestContext.Current.CancellationToken);
        Assert.Equal(shell.Text.Get("AbInputsMissing") + Environment.NewLine +
            shell.Text.Format("AbSelectionCount", 0, 2) + " · TPA, TPB", shell.Merge.MergeReadinessStatus);
    }

    /// <summary>The LDC card names its own input while retaining the display icon.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LdcIconNamesLdcAndKeepsTheDpPicture(bool ab)
    {
        MainWindowViewModel shell = OpenNt51951Merge(ab ? ExperienceIds.AbMerge : ExperienceIds.StandardMerge);
        FirmwareSlotViewModel ldc = Assert.Single(shell.Merge.MergeSlots,
            static slot => slot.AddressSpaceId == CompositionAddressSpaceIds.LdcInput);
        FirmwareSlotViewModel dp = Assert.Single(shell.Merge.MergeSlots,
            static slot => slot.AddressSpaceId is CompositionAddressSpaceIds.DpInput or CompositionAddressSpaceIds.DpAbInput);
        Assert.Equal("LDC BIN", ldc.SlotIconTooltip);
        Assert.Equal("DP BIN", dp.SlotIconTooltip);
        Assert.Equal(dp.SlotIconPathData, ldc.SlotIconPathData);
    }

    /// <summary>Language changes refresh each AB description and preserve card identity and requirements.</summary>
    [Fact]
    public void AbCardsKeepTitlesAndRequirementsAcrossLanguageChanges()
    {
        MainWindowViewModel shell = OpenNt51951Merge(ExperienceIds.AbMerge);
        AssertCards(ShellLanguage.English);
        shell.SelectedLanguage = "Traditional Chinese";
        AssertCards(ShellLanguage.ChineseTraditional);
        shell.SelectedLanguage = "English";
        AssertCards(ShellLanguage.English);

        void AssertCards(ShellLanguage language)
        {
            ShellTextResources text = ShellTextResources.For(language);
            Assert.Equal(
                [
                    ("DP_AB BIN", text.Get("AbDpSlot"), false),
                    ("TPA BIN", text.Get("AbTpASlot"), false),
                    ("TPB BIN", text.Get("AbTpBSlot"), false),
                    ("LDC BIN", text.MergeLdcSlotDescription, true),
                ],
                shell.Merge.MergeSlots.Select(static slot => (slot.Title, slot.Description, slot.IsOptional)));
        }
    }

    private static MainWindowViewModel OpenNt51951Merge(string mode)
    {
        MainWindowViewModel shell = PresentationTestHost.CreateProductViewModel();
        shell.ShowMergeCommand.Execute(null);
        shell.WorkflowSession.SelectedIc = "NT51951";
        shell.Merge.SelectedMergeMode = mode;
        return shell;
    }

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
        host.Window.Classes.Add("reducedMotion");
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
        StackPanel identity = card.FindControl<StackPanel>("SlotIdentity")!;
        Grid header = card.FindControl<Grid>("SlotHeaderContent")!;
        Border surface = Assert.Single(card.GetVisualDescendants().OfType<Border>(),
            border => border.Classes.Contains("fileDropZone"));
        ShellTextResources labels = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        Assert.Equal(labels.OptionalLabel, badge.Content);
        Assert.True(badge.IsEffectivelyVisible);
        Assert.True(description.IsEffectivelyVisible);
        Assert.False(semantic.IsEffectivelyVisible);
        Assert.False(clear.IsEnabled);
        Assert.Equal(BrushColor(host, "NfcSurfaceBrush"), Assert.IsType<ISolidColorBrush>(surface.Background, exactMatch: false).Color);
        Assert.Equal(BrushColor(host, "NfcTextSecondaryBrush"), Assert.IsType<ISolidColorBrush>(badge.Foreground, exactMatch: false).Color);
        Assert.Equal(BrushColor(host, "NfcTextDisabledBrush"), Assert.IsType<ISolidColorBrush>(clear.Foreground, exactMatch: false).Color);
        Assert.Contains(card.GetVisualDescendants().OfType<TextBlock>(),
            text => text.IsEffectivelyVisible && text.Text == labels.NoBinSelectedLabel);

        ldc.FilePath = workspace.Write("ldc.bin", [0x10, 0x20, 0x30, 0x40]);
        host.Render();
        Assert.True(badge.IsEffectivelyVisible);
        Assert.True(description.IsEffectivelyVisible);
        Assert.True(filename.IsEffectivelyVisible);
        Assert.True(host.Bounds(description).Bottom <= host.Bounds(filename).Top);
        AssertReadingOrderFollowsLayout(identity);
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
            Assert.Same(header, identity.Children[identity.Children.IndexOf(filename) - 1]);
            AssertReadingOrderFollowsLayout(identity);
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
        Assert.True(host.Bounds(description).Bottom <= host.Bounds(filename).Top);
        AssertReadingOrderFollowsLayout(identity);

        ldc.FilePath = null;
        host.Render();
        Assert.False(clear.IsEnabled);
        Assert.True(badge.IsEffectivelyVisible);
        Assert.True(description.IsEffectivelyVisible);
        Assert.False(filename.IsEffectivelyVisible);
        Assert.Same(header, identity.Children[identity.Children.IndexOf(filename) - 1]);
        AssertReadingOrderFollowsLayout(identity);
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
                    Assert.True(mode == ExperienceIds.StandardMerge || (ic == "NT51951" && mode == ExperienceIds.AbMerge),
                        $"{ic} | {mode} | {slot.SlotId}");
                    _ = optionalIds.Add(slot.SlotId);
                }
            }
        }
        Assert.Equal(new[] { CompositionSlotIds.MergeLdc, CompositionAddressSpaceIds.LdcInput }.Order(StringComparer.Ordinal),
            optionalIds.Order(StringComparer.Ordinal));
        Assert.True(shell.Merge.DummyDpDisplaySlot.IsOptional);
        Assert.False(shell.Merge.DummyDpDisplaySlot.HasFile);
    }

    private static FirmwareSlotCard CardFor(MergeOutputLayoutTestHost host, FirmwareSlotViewModel slot)
    {
        return Assert.Single(host.Window.GetVisualDescendants().OfType<FirmwareSlotCard>(),
            card => ReferenceEquals(card.DataContext, slot));
    }

    /// <summary>Keyboard and screen-reader order follow visual children, so they must match the arranged order.</summary>
    private static void AssertReadingOrderFollowsLayout(StackPanel identity)
    {
        Assert.Equal(identity.Children.Cast<Visual>(), identity.GetVisualChildren());
    }

    private static Color BrushColor(MergeOutputLayoutTestHost host, string key)
    {
        Assert.True(host.Window.TryFindResource(key, host.Window.ActualThemeVariant, out object? value));
        return Assert.IsType<ISolidColorBrush>(value, exactMatch: false).Color;
    }

    /// <summary>Captures identical production pages before and after the card correction.</summary>
    [AvaloniaTheory]
    [InlineData("empty", false, false)]
    [InlineData("selected", false, false)]
    [InlineData("error", false, false)]
    [InlineData("selected", true, false)]
    [InlineData("selected", false, true)]
    public async Task CaptureStandardLdcCard(string state, bool dark, bool chinese)
    {
        using var workspace = TempWorkspace.Create("ldc-card-capture");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, width: 1280, height: 800, dark: dark, chinese: chinese);
        host.Shell.WorkflowSession.SelectedIc = "NT51928";
        host.Shell.Merge.SelectedMergeMode = ExperienceIds.StandardMerge;
        FirmwareSlotViewModel ldc = Assert.Single(host.Shell.Merge.MergeSlots, slot => slot.IsOptional);
        Assert.Equal(CompositionSlotIds.MergeLdc, ldc.SlotId);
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
        host.Capture($"ldc-{state}-{(dark ? "dark" : "light")}-{(chinese ? "zh" : "en")}");
    }
}
