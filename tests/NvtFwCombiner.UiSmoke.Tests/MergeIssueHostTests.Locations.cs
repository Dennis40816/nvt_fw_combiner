// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Controls;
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

public sealed partial class MergeIssueHostTests
{
    /// <summary>The actual row selects only published output placements, including across the narrow threshold.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SelectedWarningMarksPublishedOutputRangesAndSurvivesResize(bool darkChinese)
    {
        using var workspace = TempWorkspace.Create("merge-issue-output-location");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, 1280, 800, darkChinese, darkChinese);
        host.Window.WindowState = WindowState.Normal;
        await host.LoadGeneralAsync(workspace);
        MergeIssueProjection projection = host.Shell.Merge.Issues.Projection;
        CompositionIssueSnapshotIdentity identity = projection.Snapshot!.Identity;
        CompositionIssue first = new("synthetic.output-warning", "First occurrence.", severity: CompositionIssueSeverity.Warning);
        CompositionIssue second = new("synthetic.output-warning", "Second occurrence.", severity: CompositionIssueSeverity.Warning);
        CompositionIssueLocation firstLocation = new("output-image", outputRange: new ByteRange(0x7001, 1));
        CompositionIssueLocation secondLocation = new(outputWriteKey: new("published-write",
            new("output-image", new ByteRange(0x7003, 1))));
        CompositionOutputNamePreview naming = new("fixture.bin", null, [first, second],
            [new(first, new(CompositionIssueSource.OutputNaming, first.Code, "first"), "first", firstLocation),
             new(second, new(CompositionIssueSource.OutputNaming, second.Code, "second"), "second", secondLocation)]);
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity,
            new(identity, host.Shell.Merge.BuildAvailability), [], naming: new(identity, naming));
        projection.Present(snapshot, host.Shell.Text);
        host.Render();
        OutputLayoutDisplayRange[] expected = [new("output-image", 0x7001, 0x7002), new("output-image", 0x7003, 0x7004)];
        IssueList list = Named<IssueList>(host, "MergeIssues");
        Button row = Assert.Single(list.GetVisualDescendants().OfType<Button>(), static button => button.CommandParameter is string);
        Assert.True(row.Focus(NavigationMethod.Directional));
        host.Window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
        host.Window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
        host.Render();
        Assert.All(row.GetVisualDescendants().OfType<TextBlock>().Where(static text => text.IsEffectivelyVisible),
            text => Assert.DoesNotContain("output-image", text.Text ?? string.Empty, StringComparison.Ordinal));
        string? key = list.SelectedKey;
        Assert.NotNull(key);
        AssertPublishedMarkers(host, expected);
        host.Window.Width = 999;
        host.Render();
        Assert.Equal(key, list.SelectedKey);
        AssertPublishedMarkers(host, expected);
        Named<MergeIssueToggleButton>(host, "MergeIssueToggle").IsChecked = true;
        host.Render();
        Assert.True(SelectedRow(list).Focus(NavigationMethod.Directional));
        list.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
        host.Render();
        Assert.Null(list.SelectedKey);
        Assert.Empty(IssueMarkers(host));
        Assert.True(list.IsVisible);
        list.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
        host.Render();
        Assert.False(list.IsVisible);
        host.Window.Width = 1280;
        host.Render();
        Assert.Null(list.SelectedKey);
    }

    /// <summary>Source-only findings stay navigable without borrowing output coordinates from the slot.</summary>
    [AvaloniaFact]
    public async Task SourceOnlyFindingRevealsTheInputWithoutMarkingOutput()
    {
        using var workspace = TempWorkspace.Create("merge-issue-source-only");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadAbAsync("NT51950", "nt51950-ab-osd-d03t02-20260924");
        MergeIssueProjection projection = host.Shell.Merge.Issues.Projection;
        ActiveSessionSnapshot session = host.Shell.Merge.CurrentIssueSession!;
        CompositionIssueSnapshotIdentity identity = projection.Snapshot!.Identity;
        CompositionIssueSnapshot sourceOnly = CompositionIssueSnapshotProjector.Project(identity,
            new(identity, host.Shell.Merge.BuildAvailability), session.InputSlotStatuses);
        Assert.All(sourceOnly.Occurrences.SelectMany(static occurrence => occurrence.Locations), location =>
        {
            Assert.Null(location.OutputRange);
            Assert.Null(location.OutputWriteKey);
        });
        projection.Present(sourceOnly, host.Shell.Text);
        host.Render();
        IssueList list = Named<IssueList>(host, "MergeIssues");
        Button row = Assert.Single(list.GetVisualDescendants().OfType<Button>(), static button => button.CommandParameter is string);
        row.Command!.Execute(row.CommandParameter);
        host.Render();
        Assert.NotNull(list.SelectedKey);
        Assert.Empty(IssueMarkers(host));
        string slotId = Assert.IsType<CompositionIssueSlotTarget>(Assert.Single(sourceOnly.Occurrences).NavigationTarget).SlotId;
        FirmwareSlotCard card = Assert.Single(host.Window.GetVisualDescendants().OfType<FirmwareSlotCard>(),
            control => control.DataContext is FirmwareSlotViewModel slot && slot.InspectedSlotId == slotId);
        ScrollViewer scroll = Named<ScrollViewer>(host, "MergeMainScroll");
        Assert.True(host.Bounds(card).Intersects(host.Bounds(scroll)));
    }

    /// <summary>Merge confirmation consumes the exact publication used by the list and presents its warning count.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConfirmationWarningCountMatchesThePublishedList(bool chinese)
    {
        using var workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, chinese: chinese);
        await host.LoadAbAsync("NT51950", "nt51950-ab-osd-d03t02-20260924");
        await host.Shell.Merge.RequestBuildOutputDeliveryAsync();
        host.Render();
        OutputDeliveryConfirmationViewModel confirmation = host.Shell.OutputDelivery;
        Assert.True(confirmation.IsOpen);
        Assert.True(confirmation.UsesIssueSnapshot);
        Assert.Same(host.Shell.Merge.Issues.Projection.Snapshot, confirmation.IssueSnapshot);
        AssertConfirmationWarningRows(host);
        Assert.Equal(host.Shell.Merge.Issues.Projection.Model!.WarningCount, confirmation.WarningCount);
        Assert.Equal(host.Shell.Merge.Issues.Projection.Snapshot!.WarningOccurrenceCount, confirmation.WarningCount);
        Assert.Equal(host.Shell.Text.FormatOutputWarningsTitle(confirmation.WarningCount), confirmation.BuildWarningsTitle);
        OutputDeliveryConfirmationModal modal = Assert.Single(host.Window.GetVisualDescendants().OfType<OutputDeliveryConfirmationModal>());
        Assert.Contains(modal.GetVisualDescendants().OfType<TextBlock>(), text =>
            text.IsEffectivelyVisible && text.Text == confirmation.BuildWarningsTitle);
        Assert.DoesNotContain(modal.FindControl<Border>("BuildWarningsPanel")!.GetVisualDescendants().OfType<TextBlock>(),
            text => confirmation.InputRows.Any(input => input.HasWarning && input.Warning == text.Text));
        string[] previousDetails = [.. confirmation.WarningRows.Select(static row => row.Detail)];
        List<string?> notifications = [];
        confirmation.PropertyChanged += (_, args) => notifications.Add(args.PropertyName);
        host.Shell.SelectedLanguage = chinese ? "English" : "Traditional Chinese";
        host.Render();
        Assert.Contains(nameof(OutputDeliveryConfirmationViewModel.WarningRows), notifications);
        Assert.Contains(nameof(OutputDeliveryConfirmationViewModel.WarningCount), notifications);
        Assert.Contains(nameof(OutputDeliveryConfirmationViewModel.BuildWarningsTitle), notifications);
        Assert.False(previousDetails.SequenceEqual(confirmation.WarningRows.Select(static row => row.Detail)));
        AssertConfirmationWarningRows(host);
        Assert.Equal(host.Shell.Text.FormatOutputWarningsTitle(confirmation.WarningCount), confirmation.BuildWarningsTitle);
        Assert.Contains(modal.GetVisualDescendants().OfType<TextBlock>(), text =>
            text.IsEffectivelyVisible && text.Text == confirmation.BuildWarningsTitle);
        confirmation.CancelCommand.Execute(null);
    }

    /// <summary>A rejected General draft has no current Issues list, so its existing notice retains the reason.</summary>
    [AvaloniaFact]
    public async Task UnpublishedGeneralDraftKeepsItsExistingNotice()
    {
        using var workspace = TempWorkspace.Create("merge-issue-listed-notice");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        Assert.Single(host.Shell.Merge.GeneralMergeMappings).TargetStartAddress = "0x50000";
        await host.SettleAsync();
        foreach (string language in new[] { "English", "Traditional Chinese", "English" })
        {
            host.Shell.SelectedLanguage = language;
            host.Render();
            Assert.Null(host.Shell.Merge.Issues.Projection.Model);
            Assert.False(Named<IssueList>(host, "MergeIssues").FindControl<Border>("IssueListCard")!.IsEffectivelyVisible);
            OutputLayoutNotice notice = Assert.IsType<OutputLayoutNotice>(host.Model.Notice);
            Assert.Equal(OutputLayoutNoticeKind.Blocked, notice.Kind);
            Assert.Contains(host.Panel.FindControl<StackPanel>("LayoutNotice")!.GetVisualDescendants().OfType<TextBlock>(),
                text => text.IsEffectivelyVisible && text.Text == notice.Reason);
        }
        Assert.Single(host.Shell.Merge.GeneralMergeMappings).TargetStartAddress = "0x0";
        await host.SettleAsync();
        Assert.Equal(0, host.Model.ErrorCount);
        Assert.Equal(host.Shell.Text.Format("OutputLayoutProblemsCount", 0), host.Panel.FindControl<TextBlock>("LayoutIssues")!.Text);
    }

    private static void AssertConfirmationWarningRows(MergeOutputLayoutTestHost host)
    {
        OutputDeliveryConfirmationViewModel confirmation = host.Shell.OutputDelivery;
        IReadOnlyList<OutputConfirmationWarningRow> rows = confirmation.WarningRows;
        Assert.NotEmpty(rows);
        Assert.Equal(confirmation.WarningCount, rows.Count);
        IssueListItem[] warnings = [.. host.Shell.Merge.Issues.Projection.Model!.Issues
            .Where(static item => item.Severity == IssueListSeverity.Warning)];
        Assert.Equal(warnings.SelectMany(static item => Enumerable.Repeat(item.Sentence, item.OccurrenceCount)),
            rows.Select(static row => row.Role));
        CompositionIssueSnapshot snapshot = confirmation.IssueSnapshot!;
        CompositionIssueOccurrenceId[] occurrences = [.. snapshot.ListedGroups
            .Where(group => group.Key.Severity == CompositionIssueSeverity.Warning).SelectMany(group => group.Members)];
        Assert.All(rows, (row, index) =>
        {
            Assert.Contains(warnings, item => item.Sentence == row.Role && item.Message!.Code == row.Code &&
                row.Detail.EndsWith(item.Message.Action, StringComparison.Ordinal));
            CompositionIssueOccurrence occurrence = Assert.Single(snapshot.Occurrences, item => item.OccurrenceId == occurrences[index]);
            string slotId = Assert.Single(occurrence.Locations.Select(location => location.SlotId).OfType<string>().Distinct());
            FirmwareSlotViewModel slot = Assert.Single(host.Shell.Merge.MergeSlots, input => input.InspectedSlotId == slotId);
            Assert.Equal(slot.FileName, row.Detail.Split(" · ", 2, StringSplitOptions.None)[0]);
            Assert.DoesNotContain(row.Code!, row.Detail, StringComparison.Ordinal);
        });
        OutputDeliveryConfirmationModal modal = Assert.Single(host.Window.GetVisualDescendants().OfType<OutputDeliveryConfirmationModal>());
        Border panel = modal.FindControl<Border>("BuildWarningsPanel")!;
        Assert.True(panel.IsEffectivelyVisible);
        TextBlock[] details = [.. panel.GetVisualDescendants().OfType<TextBlock>().Where(static block =>
            block.DataContext is OutputConfirmationWarningRow row && block.Text == row.Detail)];
        Assert.Equal(rows.Select(static row => row.Detail), details.Select(static block => block.Text));
        Assert.All(details, block =>
        {
            Assert.True(block.IsEffectivelyVisible);
            Assert.Equal(Avalonia.Media.TextWrapping.Wrap, block.TextWrapping);
            Assert.Equal(((OutputConfirmationWarningRow)block.DataContext!).Code, ToolTip.GetTip(block));
        });
        TextBlock[] roles = [.. panel.GetVisualDescendants().OfType<TextBlock>().Where(static block =>
            block.DataContext is OutputConfirmationWarningRow row && block.Text == row.Role)];
        Assert.Equal(rows.Select(static row => row.Role), roles.Select(static block => block.Text));
        Assert.All(roles, block =>
        {
            Assert.True(block.IsEffectivelyVisible);
            Assert.Equal(Avalonia.Media.FontWeight.Medium, block.FontWeight);
        });
    }

    private static Border[] IssueMarkers(MergeOutputLayoutTestHost host)
    {
        // The first bar is the whole output; deeper bars repeat the marks for the open file.
        OutputLayoutBar bar = host.Panel.FindControl<OutputLayoutRowList>("LayoutTree")!
            .GetVisualDescendants().OfType<OutputLayoutBar>().First();
        return [.. bar.GetVisualDescendants().OfType<Border>()
            .Where(static border => border.Classes.Contains("layoutIssueMarker"))];
    }

    private static void AssertPublishedMarkers(MergeOutputLayoutTestHost host, OutputLayoutDisplayRange[] expected)
    {
        Border[] markers = IssueMarkers(host);
        Assert.Equal(expected, markers.Select(marker => Assert.IsType<OutputLayoutDisplayRange>(marker.DataContext))
            .OrderBy(static range => range.Start));
        foreach (Border marker in markers)
        {
            OutputLayoutDisplayRange range = Assert.IsType<OutputLayoutDisplayRange>(marker.DataContext);
            Control segment = marker.FindAncestorOfType<Button>()!;
            OutputLayoutNodeViewModel node = Assert.IsType<OutputLayoutNodeViewModel>(segment.DataContext);
            double available = ((Control)marker.GetVisualParent()!).Bounds.Width;
            double start = node.Node.Ranges.Sum(part => Math.Clamp(range.Start - part.Start, 0, part.Length));
            double end = node.Node.Ranges.Sum(part => Math.Clamp(range.EndExclusive - part.Start, 0, part.Length));
            // A range narrower than 3 px is widened to 3 px and kept inside its segment.
            double width = Math.Min(available, Math.Max(3, available * (end - start) / node.Length));
            double left = Math.Min(available - width, available * start / node.Length);
            Assert.InRange(Math.Abs(marker.Bounds.X - left), 0, 1);
            Assert.InRange(Math.Abs(marker.Bounds.Width - width), 0, 1);
            Assert.True(marker.IsEffectivelyVisible);
        }
    }
}
