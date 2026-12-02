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
        projection.Publish(snapshot, host.Shell.Text);
        host.Render();
        OutputLayoutDisplayRange[] expected = [new("output-image", 0x7001, 0x7002), new("output-image", 0x7003, 0x7004)];
        IssueList list = Named<IssueList>(host, "MergeIssues");
        Button row = Assert.Single(list.GetVisualDescendants().OfType<Button>(), static button => button.CommandParameter is string);
        Assert.True(row.Focus(NavigationMethod.Directional));
        host.Window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
        host.Window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
        host.Render();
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
        Assert.Empty(host.Panel.FindControl<Canvas>("LayoutIssueHighlights")!.Children);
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
        projection.Publish(sourceOnly, host.Shell.Text);
        host.Render();
        IssueList list = Named<IssueList>(host, "MergeIssues");
        Button row = Assert.Single(list.GetVisualDescendants().OfType<Button>(), static button => button.CommandParameter is string);
        row.Command!.Execute(row.CommandParameter);
        host.Render();
        Assert.NotNull(list.SelectedKey);
        Assert.Empty(host.Panel.FindControl<Canvas>("LayoutIssueHighlights")!.Children);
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

    /// <summary>A listed General cause keeps only the notice title; removing the publication restores its reason.</summary>
    [AvaloniaFact]
    public async Task ListedGeneralNoticeShowsItsReasonOnlyInTheList()
    {
        using var workspace = TempWorkspace.Create("merge-issue-listed-notice");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        Assert.Single(host.Shell.Merge.GeneralMergeMappings).TargetStartAddress = "0x50000";
        await host.SettleAsync();
        OutputLayoutNotice notice = Assert.IsType<OutputLayoutNotice>(host.Model.Notice);
        ActiveSessionSnapshot session = host.Shell.Merge.CurrentIssueSession!;
        CompositionIssueSnapshotIdentity identity = new(session.WorkflowId, session.SelectedRouteId,
            session.AuthoringRevision, session.ResolutionToken, CompositionIssueStage.Authoring);
        GeneralAuthoringAdmissionResult admission = host.Shell.Merge.GeneralMergeAdmission!;
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity,
            new(identity, host.Shell.Merge.BuildAvailability), [], generalAdmission: new(identity, admission));
        MergeIssueProjection projection = host.Shell.Merge.Issues.Projection;
        projection.Publish(snapshot, host.Shell.Text);
        host.Render();
        StackPanel noticePanel = host.Panel.FindControl<StackPanel>("LayoutNotice")!;
        Assert.Equal(notice.Title, Assert.Single(noticePanel.GetVisualDescendants().OfType<TextBlock>()).Text);
        Assert.DoesNotContain(noticePanel.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == notice.Reason);
        IssueList list = Named<IssueList>(host, "MergeIssues");
        Button row = Assert.Single(list.GetVisualDescendants().OfType<Button>(), static button => button.CommandParameter is string);
        row.Command!.Execute(row.CommandParameter);
        host.Render();
        Assert.Contains(list.GetVisualDescendants().OfType<TextBlock>(), text =>
            text.IsEffectivelyVisible && text.Text != null && text.Text.Contains(admission.Issues[0].Message, StringComparison.Ordinal));
        projection.Publish(null, host.Shell.Text);
        host.Render();
        Assert.Contains(noticePanel.GetVisualDescendants().OfType<TextBlock>(), text =>
            text.IsEffectivelyVisible && text.Text == notice.Reason);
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
            rows.Select(static row => row.Detail));
        Assert.All(rows, row => Assert.Contains(warnings, item => item.Sentence == row.Detail &&
            item.LocationChips.Any(chip => row.Role.Contains(chip, StringComparison.Ordinal))));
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

    private static void AssertPublishedMarkers(MergeOutputLayoutTestHost host, OutputLayoutDisplayRange[] expected)
    {
        Canvas highlights = host.Panel.FindControl<Canvas>("LayoutIssueHighlights")!;
        Assert.Equal(expected, highlights.Children.Select(control => Assert.IsType<OutputLayoutDisplayRange>(control.DataContext)));
        OutputLayoutDisplayRange[] scale = [.. host.Model.Segments.Select(host.Model.RangeFor).OfType<OutputLayoutDisplayRange>()];
        long start = scale.Min(static range => range.Start);
        long length = scale.Max(static range => range.EndExclusive) - start;
        foreach (Control marker in highlights.Children)
        {
            OutputLayoutDisplayRange range = Assert.IsType<OutputLayoutDisplayRange>(marker.DataContext);
            // A range narrower than 3 px is widened to 3 px and kept inside the map.
            double width = Math.Max(3, highlights.Bounds.Width * (range.EndExclusive - range.Start) / length);
            double left = Math.Min(highlights.Bounds.Width - width, highlights.Bounds.Width * (range.Start - start) / length);
            Assert.InRange(Math.Abs(Canvas.GetLeft(marker) - left), 0, 0.5);
            Assert.InRange(Math.Abs(marker.Bounds.Width - width), 0, 0.5);
            Assert.Contains("active", marker.Classes);
        }
    }
}
