// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

public sealed partial class MergeWorkspace
{
    private MergePresentationViewModel? Merge => DataContext as MergePresentationViewModel;

    private void SyncIssueTooltips()
    {
        // Every layout pass reaches here; a hidden Merge page has no tooltip to configure.
        if (!IsEffectivelyVisible || Merge is not { } merge) { return; }
        foreach (ToggleButton state in this.GetVisualDescendants().OfType<ToggleButton>()
            .Where(static button => button.Classes.Contains("slotStateAction")))
        {
            bool linked = state.DataContext is FirmwareSlotViewModel slot &&
                merge.Issues.Projection.SlotKey(slot.InspectedSlotId ?? slot.SlotId) is not null;
            ConfigureIssueTooltip(state, linked);
        }
        Border target = this.FindControl<Border>("MergeBuildBlockerTarget")!;
        bool buildLinked = merge.Issues.Projection.BlockerKey(merge.PrimaryBuildBlocker) is not null;
        ConfigureIssueTooltip(target, buildLinked);
    }

    private void ConfigureIssueTooltip(Control target, bool linked)
    {
        // FocusToolTipBehavior restores pointer tooltips on entry; the current central link takes precedence.
        target.PointerEntered -= IssueTargetEntered;
        if (linked) { target.PointerEntered += IssueTargetEntered; }
        ToolTip.SetServiceEnabled(target, !linked);
        if (linked) { ToolTip.SetIsOpen(target, false); }
    }

    private void IssueTargetEntered(object? sender, PointerEventArgs e)
    {
        SyncIssueTooltips();
    }

    private void IssueButtonClicked(object? sender, RoutedEventArgs e)
    {
        if (e.Source is ToggleButton state && state.Classes.Contains("slotStateAction") &&
            state.DataContext is FirmwareSlotViewModel slot &&
            Merge?.Issues.Projection.SelectSlot(slot.InspectedSlotId ?? slot.SlotId) == true)
        {
            slot.IsSemanticStateDetailExpanded = false;
            RevealIssue(state.Classes.Contains(":focus-visible")
                ? NavigationMethod.Directional : NavigationMethod.Pointer);
            e.Handled = true;
        }
    }

    private void IssuePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && IsBuildTarget(e.Source) &&
            SelectBuildIssue(NavigationMethod.Pointer))
        {
            e.Handled = true;
        }
    }

    private void IssueKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Space && IsBuildTarget(e.Source) && SelectBuildIssue(NavigationMethod.Directional))
        {
            e.Handled = true;
        }
    }

    private static bool IsBuildTarget(object? source)
    {
        return source is Control control && (control.Name == "MergeBuildBlockerTarget" ||
            control.GetVisualAncestors().OfType<Control>().Any(static ancestor => ancestor.Name == "MergeBuildBlockerTarget"));
    }

    private bool SelectBuildIssue(NavigationMethod method)
    {
        if (Merge is not { } merge || !merge.Issues.Projection.SelectBlocker(merge.PrimaryBuildBlocker)) { return false; }
        RevealIssue(method);
        return true;
    }

    private void RevealIssue(NavigationMethod method)
    {
        OpenIssueListWhenNarrow();
        IssueList list = this.FindControl<IssueList>("MergeIssues")!;
        // Selection binding expands the same grouped row; focus makes its details reachable by keyboard.
        Button? row = list.GetVisualDescendants().OfType<Button>().FirstOrDefault(button =>
            (button.CommandParameter as string) == list.SelectedKey);
        if (row is not null)
        {
            _ = row.Focus(method);
            row.BringIntoView();
        }
    }
}
