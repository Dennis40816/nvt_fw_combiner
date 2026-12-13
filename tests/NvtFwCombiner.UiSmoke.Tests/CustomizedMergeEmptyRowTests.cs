using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Empty source slots collapse their range editors without losing authored values.</summary>
public sealed class CustomizedMergeEmptyRowTests
{
    /// <summary>File selection alone controls editor visibility through add, remove and reselection.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SourceFieldsFollowFileSelectionAndRetainTypedRanges(bool dark)
    {
        using var workspace = TempWorkspace.Create("empty-source-row");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, dark: dark);
        string theme = dark ? "dark" : "light";
        host.Shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        await host.SettleAsync();
        FirmwareSlotCard card = Card(host, 0);
        AssertFields(card, visible: false);
        double emptyHeight = card.Bounds.Height;
        host.Capture($"empty-row-single-{theme}");

        await host.LoadGeneralAsync(workspace);
        AssertFields(card, visible: true);
        GeneralMergeMappingViewModel mapping = Assert.IsType<GeneralMergeMappingViewModel>(card.DataContext);
        string selectedFile = mapping.FilePath!;
        TextBox[] editors = Editors(card);
        string[] typed = ["0x1", "0x7100", "0x2"];
        for (int index = 0; index < editors.Length; index++)
        {
            Assert.True(editors[index].Focus());
            editors[index].Text = typed[index];
        }
        Assert.True(card.FindControl<Button>("BrowseButton")!.Focus());
        await host.SettleAsync();
        string[] ranges = [.. editors.Select(static editor => editor.Text!)];
        Assert.Equal(["0x00001", "0x07100", "0x00002"], ranges);
        Assert.True(host.Shell.Merge.CanBuildMerge);

        GeneralMergeSources sources = Assert.Single(host.Window.GetVisualDescendants().OfType<GeneralMergeSources>());
        Press(host.Window, sources.FindControl<Button>("AddSourceButton")!);
        await host.SettleAsync();
        Assert.Equal(2, host.Shell.Merge.GeneralMergeMappings.Count);
        FirmwareSlotCard empty = Card(host, 1);
        AssertFields(card, visible: true);
        AssertFields(empty, visible: false);
        Assert.Equal(emptyHeight, empty.Bounds.Height, 3);
        host.Capture($"empty-row-mixed-{theme}");

        Press(host.Window, empty.FindControl<Button>("ClearButton")!);
        await host.SettleAsync();
        Press(host.Window, card.FindControl<Button>("ClearButton")!);
        await host.SettleAsync();
        Assert.Same(mapping, Assert.Single(host.Shell.Merge.GeneralMergeMappings));
        AssertFields(card, visible: false);
        Assert.Equal(emptyHeight, card.Bounds.Height, 3);
        Assert.Equal(ranges, Editors(card).Select(static editor => editor.Text).ToArray());
        Assert.True(card.FindControl<Button>("BrowseButton")!.IsFocused);
        Assert.False(host.Shell.Merge.CanBuildMerge);
        host.Capture($"empty-row-removed-{theme}");

        await host.Shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId, selectedFile, TestContext.Current.CancellationToken);
        await host.SettleAsync();
        AssertFields(card, visible: true);
        Assert.Equal(ranges, Editors(card).Select(static editor => editor.Text).ToArray());
        Assert.True(host.Shell.Merge.CanBuildMerge);
        host.Capture($"empty-row-reselected-{theme}");

        // Inspection failure still leaves a selected file and its editable ranges visible.
        await host.Shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId,
            workspace.PathFor("missing.bin"), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        Assert.Equal(GeneralSelectedFileInspectionIssueCodes.InspectionFailed, mapping.InspectionIssue?.Code);
        Assert.Null(mapping.AcceptedFileStamp);
        host.Capture($"empty-row-unreadable-{theme}");
        ToggleButton badge = Assert.Single(card.GetVisualDescendants().OfType<ToggleButton>(),
            button => button.Classes.Contains("slotStateAction"));
        Assert.True(badge.IsEffectivelyVisible);
        Assert.Contains("error", badge.Classes);
        Assert.DoesNotContain("verified", badge.Classes);
        Assert.Equal(host.Shell.Text.FirmwareSlotErrorLabel, AutomationProperties.GetName(badge));
        Assert.Equal(host.Shell.Text.FirmwareSlotErrorLabel, Assert.Single(badge.GetVisualDescendants().OfType<TextBlock>(),
            text => text.Classes.Contains("firmwareSlotStatus")).Text);
        AssertFields(card, visible: true);
        Assert.Contains(card.GetVisualDescendants().OfType<TextBlock>(), text =>
            text.IsEffectivelyVisible && text.Text == mapping.IssueMessage);
    }

    private static void AssertFields(FirmwareSlotCard card, bool visible)
    {
        GeneralMergeSourceFields fields = Assert.Single(card.GetVisualDescendants().OfType<GeneralMergeSourceFields>());
        TextBox[] editors = Editors(card);
        Assert.Equal(3, editors.Length);
        Assert.All(editors, editor => Assert.Equal(visible, editor.IsEffectivelyVisible));
        TextBlock[] labels = [.. fields.GetVisualDescendants().OfType<TextBlock>()
            .Where(static text => text.Classes.Contains("fieldLabel"))];
        Assert.Equal(3, labels.Length);
        Assert.All(labels, label => Assert.Equal(visible, label.IsEffectivelyVisible));
        if (!visible)
        {
            Assert.Equal(0, fields.DesiredSize.Height);
            Assert.All(editors, static editor => Assert.False(editor.Focus()));
        }
    }

    private static TextBox[] Editors(FirmwareSlotCard card)
    {
        return [.. card.GetVisualDescendants().OfType<GeneralMergeSourceFields>()
            .SelectMany(static fields => fields.GetVisualDescendants().OfType<TextBox>())];
    }

    private static FirmwareSlotCard Card(MergeOutputLayoutTestHost host, int index)
    {
        return host.Window.GetVisualDescendants().OfType<FirmwareSlotCard>()
            .Where(static card => card.IsEffectivelyVisible && card.DataContext is GeneralMergeMappingViewModel).ElementAt(index);
    }

    private static void Press(Window window, Button button)
    {
        Assert.True(button.Focus());
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
    }
}
