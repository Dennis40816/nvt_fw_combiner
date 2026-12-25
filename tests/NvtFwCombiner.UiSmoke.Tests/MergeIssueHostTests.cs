// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Protects the production workspace bindings, owner scope and issue entry points.</summary>
public sealed partial class MergeIssueHostTests
{
    /// <summary>Accepted warnings keep Build enabled and the slot state selects the corresponding central row.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WarningSlotSelectsItsCurrentOccurrenceWithoutBlockingBuild(bool keyboard)
    {
        using var workspace = TempWorkspace.Create("merge-issue-warning");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 1280, 800);
        await host.LoadAbAsync("NT51950", "nt51950-ab-osd-d03t02-20260924");
        MergeIssueProjection projection = host.Shell.Merge.Issues.Projection;
        IssueList list = Assert.Single(host.Window.GetVisualDescendants().OfType<IssueList>());
        Assert.Same(projection.Model, list.Model);
        AssertSessionIdentity(host);
        Assert.True(projection.Model!.WarningCount > 0);
        Assert.Empty(list.EmptyMessage);
        Assert.Equal(0L, projection.Model!.ErrorCount);
        Button build = host.Window.BuildPart<Button>("Merge", "BuildButton");
        Assert.True(build.IsEnabled);
        FirmwareSlotViewModel slot = host.Shell.Merge.MergeSlots.First(static slot => slot.IsInputInspectionWarning);
        ToggleButton badge = Assert.Single(host.Window.GetVisualDescendants().OfType<ToggleButton>(), button =>
            button.Classes.Contains("slotStateAction") && ReferenceEquals(button.DataContext, slot));
        badge.BringIntoView();
        host.Render();
        Assert.False(ToolTip.GetServiceEnabled(badge));
        if (keyboard)
        {
            Assert.True(badge.Focus(NavigationMethod.Tab));
            host.Window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
            host.Window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
        }
        else
        {
            Point point = badge.TranslatePoint(new(badge.Bounds.Width / 2, badge.Bounds.Height / 2), host.Window)!.Value;
            host.Window.MouseDown(point, MouseButton.Left);
            host.Window.MouseUp(point, MouseButton.Left);
        }
        host.Render();
        Assert.False(ToolTip.GetIsOpen(badge));
        Assert.True(slot.IsIssueListed);
        Assert.False(slot.IsSemanticStateDetailVisible);
        Assert.Equal(slot.SemanticStateAutomationText, AutomationProperties.GetName(badge));
        Assert.Equal(projection.SlotKey(slot.InspectedSlotId!), list.SelectedKey);
        Assert.NotNull(list.SelectedKey);
        string? selected = list.SelectedKey;
        IssueListItem row = Assert.Single(projection.Model!.Issues, item => item.Key == selected);
        Assert.Equal([slot.Title], row.LocationChips);
        Assert.Equal(keyboard, SelectedRow(list).Classes.Contains(":focus-visible"));
        Assert.True(Named<TextBlock>(host, "MergeOutputFileName").IsEffectivelyVisible);
        host.Capture($"merge-issue-ab-warning-{(keyboard ? "keyboard" : "pointer")}");
        host.Panel.BringIntoView();
        host.Render();
        host.Capture($"merge-issue-ab-warning-map-{(keyboard ? "keyboard" : "pointer")}");
        host.Shell.Merge.Issues.Refresh();
        host.Render();
        Assert.Equal(selected, list.SelectedKey);
        string sentence = projection.Model!.Issues[0].Sentence;
        host.Shell.SelectedLanguage = "Traditional Chinese";
        host.Render();
        Assert.Equal(selected, list.SelectedKey);
        Assert.NotEqual(sentence, projection.Model!.Issues[0].Sentence);
        host.Shell.Merge.SelectedMergeMode = ExperienceIds.StandardMerge;
        host.Render();
        Assert.Null(list.SelectedKey);
    }

    /// <summary>An input error disables the real Build; its badge and slot state resolve to one occurrence.</summary>
    [AvaloniaTheory]
    [InlineData(1280)]
    [InlineData(960)]
    public async Task StandardInputErrorAndBuildBadgeSelectSameOccurrence(int width)
    {
        using var workspace = TempWorkspace.Create("merge-issue-error");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, width, 800);
        await host.LoadStandardAsync();
        CompositionIssueSnapshotIdentity previous = host.Shell.Merge.Issues.Projection.Snapshot!.Identity;
        await host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.MergeTp,
            workspace.Write("short-tp.bin", [0x10, 0x11]), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        MergeIssueProjection projection = host.Shell.Merge.Issues.Projection;
        Assert.NotEqual(previous, projection.Snapshot!.Identity);
        AssertSessionIdentity(host);
        Assert.All(projection.Snapshot.Occurrences, occurrence => Assert.Equal(projection.Snapshot.Identity,
            occurrence.OccurrenceId.SnapshotIdentity));
        Assert.True(projection.Model!.ErrorCount > 0);
        Assert.False(host.Window.BuildPart<Button>("Merge", "BuildButton").IsEnabled);
        FirmwareSlotViewModel slot = host.Shell.Merge.MergeTpSlot;
        ToggleButton state = Assert.Single(host.Window.GetVisualDescendants().OfType<ToggleButton>(), button =>
            button.Classes.Contains("slotStateAction") && ReferenceEquals(button.DataContext, slot));
        state.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        host.Render();
        string? slotKey = projection.SelectedKey;
        Assert.NotNull(slotKey);
        Border blocker = host.Window.BuildPart<Border>("Merge", "BuildBlockerTarget");
        Assert.True(blocker.IsEffectivelyVisible);
        Assert.True(slot.IsIssueListed);
        Assert.False(slot.IsSemanticStateDetailVisible);
        Assert.Contains("error", state.Classes);
        Assert.Equal(slot.SemanticStateAutomationText, AutomationProperties.GetName(state));
        Assert.DoesNotContain(state.GetVisualAncestors().OfType<FirmwareSlotCard>().Single()
            .GetVisualDescendants().OfType<TextBlock>(), text =>
                text.IsEffectivelyVisible && text.Text == slot.SemanticStateText);
        Assert.Empty(host.Panel.FindControl<StackPanel>("LayoutInputErrors")!.Children);
        Assert.False(ToolTip.GetServiceEnabled(blocker));
        MergeWorkspace view = Assert.Single(host.Window.GetVisualDescendants().OfType<MergeWorkspace>());
        ScrollViewer main = view.FindControl<ScrollViewer>("MergeMainScroll")!;
        main.Offset = default;
        host.Render();
        Assert.True(blocker.Focus(NavigationMethod.Tab));
        host.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        host.Window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        host.Render();
        Assert.Equal(slotKey, projection.SelectedKey);
        Assert.Equal(slotKey, Named<IssueList>(host, "MergeIssues").SelectedKey);
        IssueListItem error = Assert.Single(projection.Model!.Issues, item => item.Key == slotKey);
        Assert.Equal([$"{slot.Title} · Source [0x0, 0x40000)"], error.LocationChips);
        Button selectedRow = SelectedRow(Named<IssueList>(host, "MergeIssues"));
        Assert.Contains(":focus-visible", selectedRow.Classes);
        Rect rowBounds = host.Bounds(selectedRow);
        Control viewport = width < MergeWorkspace.NarrowBelowWidth
            ? Named<IssueList>(host, "MergeIssues") : main;
        Rect visible = host.Bounds(viewport);
        Assert.True(rowBounds.Top >= visible.Top - 0.5 && rowBounds.Bottom <= visible.Bottom + 0.5,
            $"Selected row {rowBounds} must fit viewport {visible}.");
        // A blocked draft only has the naming template, which is not a file name.
        Assert.Contains('{', host.Shell.Merge.MergeOutputFileName);
        Assert.DoesNotContain(host.Window.GetVisualDescendants().OfType<TextBlock>(),
            static text => text.Name == "MergeOutputFileName" && text.IsEffectivelyVisible);
        host.Capture("merge-issue-standard-error");
    }

    /// <summary>The Build badge follows the current files in a grouped issue across a language change.</summary>
    [AvaloniaFact]
    public async Task GroupedIssueOpensReplacementFileFromBuildBadge()
    {
        using var workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadStandardAsync();
        WorkflowSessionPresentationViewModel session = host.Shell.WorkflowSession;
        await session.SetSlotFileAsync(CompositionSlotIds.MergeDp, workspace.Write("first.bin", [1]), TestContext.Current.CancellationToken);
        await session.SetSlotFileAsync(CompositionSlotIds.MergeTp, workspace.Write("second.bin", [2]), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        IssueList list = Named<IssueList>(host, "MergeIssues");
        IssueListItem group = Assert.Single(list.Model!.Issues, item => item.OccurrenceCount == 2);
        list.SelectedKey = group.Key;
        host.Shell.SelectedLanguage = "Traditional Chinese";
        host.Render();
        Assert.Equal(group.Key, list.SelectedKey);
        Assert.NotEqual(group.Sentence, Assert.Single(list.Model.Issues, item => item.Key == group.Key).Sentence);

        await session.SetSlotFileAsync(CompositionSlotIds.MergeDp, workspace.Write("replacement.bin", [3, 4]), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        Border badge = host.Window.BuildPart<Border>("Merge", "BuildBlockerTarget");
        host.Window.MouseDown(host.Bounds(badge).Center, MouseButton.Left);
        host.Window.MouseUp(host.Bounds(badge).Center, MouseButton.Left);
        host.Render();

        Assert.Equal(2, list.Model.ErrorCount);
        Button selected = SelectedRow(list);
        Assert.True(selected.IsFocused);
        Assert.Contains(selected.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "×2");
        Button[] eyes = [.. selected.GetVisualDescendants().OfType<Button>().Where(button =>
            button.IsEffectivelyVisible && AutomationProperties.GetAutomationId(button) == "IssueList.ViewInHex")];
        Assert.Equal(2, eyes.Length);
        Button replacement = Assert.Single(eyes, eye => AutomationProperties.GetName(eye)!.Contains("replacement.bin", StringComparison.Ordinal));
        Assert.Contains(eyes, eye => AutomationProperties.GetName(eye)!.Contains("second.bin", StringComparison.Ordinal));
        host.Window.MouseDown(host.Bounds(replacement).Center, MouseButton.Left);
        host.Window.MouseUp(host.Bounds(replacement).Center, MouseButton.Left);
        host.Render();
        IssueHexRangeViewModel dialog = Assert.IsType<IssueHexRangeViewModel>(host.Shell.Merge.Issues.Projection.HexDialog);
        Assert.Equal("replacement.bin", dialog.FileName);
        Assert.Equal(new byte[] { 3, 4 }, dialog.Capture.Bytes.ToArray());
    }

    /// <summary>A refused General initializer withdraws the old scope and retains the existing blocker tooltip.</summary>
    [AvaloniaFact]
    public async Task GeneralRequiresItsEstablishedCurrentDraft()
    {
        using var workspace = TempWorkspace.Create("merge-issue-general");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 1280, 800);
        await host.LoadGeneralAsync(workspace);
        MergeIssueProjection projection = host.Shell.Merge.Issues.Projection;
        Assert.Equal(ExperienceIds.GeneralMerge, projection.Snapshot!.Identity.WorkflowId);
        AssertSessionIdentity(host);
        host.Shell.Merge.GeneralMergeOutputLength = "invalid";
        await host.SettleAsync();
        Assert.Null(projection.Snapshot);
        Assert.Null(projection.Model);
        Assert.NotNull(host.Model.Notice);
        Assert.Contains(host.Panel.GetVisualDescendants().OfType<TextBlock>(), text =>
            text.IsEffectivelyVisible && text.Text == host.Model.Notice.Reason);
        IssueList list = Named<IssueList>(host, "MergeIssues");
        Assert.False(list.FindControl<Border>("IssueListCard")!.IsEffectivelyVisible);
        Assert.True(ToolTip.GetServiceEnabled(host.Window.BuildPart<Border>("Merge", "BuildBlockerTarget")));
    }

    /// <summary>A finished General run replaces the page draft, and Build must still open its confirmation.</summary>
    [AvaloniaFact]
    public async Task GeneralBuildAfterAFinishedRunStillOpensTheConfirmation()
    {
        using var workspace = TempWorkspace.Create("merge-issue-general-again");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 1280, 800);
        await host.LoadGeneralAsync(workspace);
        await host.Shell.Merge.PreviewMergeCommand.ExecuteAsync(null);
        await host.SettleAsync();
        // The finished run left the page without an issue publication.
        Assert.Null(host.Shell.Merge.Issues.Projection.Snapshot);
        await host.Shell.Merge.RequestBuildOutputDeliveryAsync();
        host.Render();
        Assert.True(host.Shell.OutputDelivery.IsOpen);
        host.Shell.OutputDelivery.CancelCommand.Execute(null);
    }

    private static void AssertSessionIdentity(MergeOutputLayoutTestHost host)
    {
        ActiveSessionSnapshot session = Assert.IsType<ActiveSessionSnapshot>(host.Shell.Merge.CurrentIssueSession);
        CompositionIssueSnapshotIdentity identity = host.Shell.Merge.Issues.Projection.Snapshot!.Identity;
        Assert.Equal(session.WorkflowId, identity.WorkflowId);
        Assert.Equal(session.SelectedRouteId, identity.RouteId);
        Assert.Equal(session.AuthoringRevision, identity.Revision);
        Assert.Equal(session.ResolutionToken, identity.Publication);
        Assert.Equal(CompositionIssueStage.Authoring, identity.Stage);
        Assert.Null(identity.RunId);
    }

    private static Button SelectedRow(IssueList list)
    {
        return Assert.Single(list.GetVisualDescendants().OfType<Button>(),
            button => (button.CommandParameter as string) == list.SelectedKey);
    }

    private static T Named<T>(MergeOutputLayoutTestHost host, string name) where T : Control
    {
        return Assert.Single(host.Window.GetVisualDescendants().OfType<T>(), control => control.Name == name);
    }
}
