// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class GeneralSelectedFileWarningTests
{
    /// <summary>Build warnings use accepted bytes, remain navigable and translate without blocking the next Build.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ChangedAndUnavailableWarningsKeepBuildAndExistingMappingNavigation(bool chinese)
    {
        using var workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(
            workspace, 1280, 800, chinese: chinese);
        await LoadChangedAndUnavailableAsync(host, workspace);
        string output = workspace.PathFor("output.bin");
        await host.Shell.Merge.RequestBuildOutputDeliveryAsync();
        await host.Shell.ConfirmLooseBuildAsync(output);
        host.Shell.ShowMergeCommand.Execute(null);
        host.Render();

        Assert.True(host.Shell.RunSession.LastRunResult.Succeeded);
        byte[] expected = [0x10, 0x11, 0x12, 0x13, 0xFF, 0xFF, 0xFF, 0xFF,
            0x30, 0x31, 0x32, 0x33, 0xFF, 0xFF, 0xFF, 0xFF];
        Assert.Equal(expected, await File.ReadAllBytesAsync(output, TestContext.Current.CancellationToken));
        MergeIssueProjection projection = host.Shell.Merge.Issues.Projection;
        AssertWarningRows(projection, chinese);
        AssertGroupedWarningsKeepEachFileName(projection.Snapshot!, host.Shell.Text);
        Assert.True(host.Shell.Merge.CanBuildMerge, host.Shell.Merge.MergeReadinessStatus);
        Assert.True(host.Window.BuildPart<Button>("Merge", "BuildButton").IsEnabled);
        IssueList list = host.Window.GetVisualDescendants().OfType<IssueList>().Single();
        foreach (IssueListItem item in projection.Model!.Issues)
        {
            Button row = Assert.Single(list.GetVisualDescendants().OfType<Button>(),
                button => (button.CommandParameter as string) == item.Key);
            row.Command!.Execute(row.CommandParameter);
            host.Render();
            CompositionIssueOccurrence occurrence = Assert.Single(projection.SelectedOccurrences);
            string mappingId = Assert.IsType<CompositionIssueMappingTarget>(occurrence.NavigationTarget).MappingId;
            FirmwareSlotCard card = Assert.Single(host.Window.GetVisualDescendants().OfType<FirmwareSlotCard>(),
                control => control.DataContext is GeneralMergeMappingViewModel mapping && mapping.MappingId == mappingId);
            Assert.Contains("issueSelected", card.Classes);
            ScrollViewer scroll = host.Window.GetVisualDescendants().OfType<ScrollViewer>()
                .Single(static control => control.Name == "MergeMainScroll");
            Assert.True(host.Bounds(card).Intersects(host.Bounds(scroll)));
            Assert.Empty(item.HexLocations);
        }
        string? selected = projection.SelectedKey;
        host.Shell.SelectedLanguage = chinese ? "English" : "Traditional Chinese";
        host.Render();
        Assert.Equal(selected, projection.SelectedKey);
        AssertWarningRows(projection, !chinese);

        await host.Shell.Merge.RequestBuildOutputDeliveryAsync();
        host.Render();
        Assert.True(host.Shell.OutputDelivery.IsOpen);
        Assert.Equal(2, host.Shell.OutputDelivery.WarningCount);
        Assert.Equal(2, host.Shell.OutputDelivery.WarningRows.Count);
        Assert.Equal(projection.Model!.Issues.Select(static row => row.Sentence),
            host.Shell.OutputDelivery.WarningRows.Select(static row => row.Role));
        Assert.Equal(projection.Model.Issues.Select(static row => row.Message!.LocationText + Environment.NewLine + row.Message.Action),
            host.Shell.OutputDelivery.WarningRows.Select(static row => row.Detail));
        host.Shell.OutputDelivery.CancelCommand.Execute(null);

        // A new accepted selection must withdraw diagnostics from the previous Build.
        GeneralMergeMappingViewModel changed = host.Shell.Merge.GeneralMergeMappings[0];
        await host.Shell.WorkflowSession.SetSlotFileAsync(changed.MappingId, changed.FilePath!,
            TestContext.Current.CancellationToken);
        await host.SettleAsync();
        Assert.Null(projection.Model);
        Assert.True(host.Shell.Merge.CanBuildMerge, host.Shell.Merge.MergeReadinessStatus);
    }

    /// <summary>A Build revoked while it runs (for example by a close timeout) must not publish its warnings late.</summary>
    [AvaloniaFact]
    public async Task RevokedBuildDoesNotPublishSelectedFileWarnings()
    {
        using var workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 1280, 800);
        await LoadChangedAndUnavailableAsync(host, workspace);
        host.Shell.RunSession.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(host.Shell.RunSession.IsRunInProgress) && host.Shell.RunSession.IsRunInProgress)
            {
                host.Shell.RunSession.RevokeActiveRun();
            }
        };
        await host.Shell.Merge.RequestBuildOutputDeliveryAsync();
        await host.Shell.ConfirmLooseBuildAsync(workspace.PathFor("output.bin"));
        await host.SettleAsync();

        Assert.Null(host.Shell.Merge.Issues.Projection.Model);
    }

    private static void AssertWarningRows(MergeIssueProjection projection, bool chinese)
    {
        IssueListModel model = Assert.IsType<IssueListModel>(projection.Model);
        Assert.Equal(0, model.ErrorCount);
        Assert.Equal(2, model.WarningCount);
        Assert.Equal([GeneralSelectedFileWarningCodes.Changed, GeneralSelectedFileWarningCodes.Unavailable],
            projection.Snapshot!.Occurrences.Select(static occurrence => occurrence.OccurrenceId.Cause.Code));
        Assert.All(model.Issues, row => Assert.Equal(IssueListSeverity.Warning, row.Severity));
        Assert.Equal(chinese ? "輸入檔已變更" : "An input file changed", model.Issues[0].Sentence);
        Assert.Equal(chinese ? "無法再讀取輸入檔。" : "An input file can no longer be read.", model.Issues[1].Sentence);
        Assert.Equal(["source.bin", "unavailable.bin"], model.Issues.Select(static row => row.Message!.LocationText));
        Assert.All(model.Issues, row => Assert.Equal(chinese
            ? "Build 仍使用先前的內容。如要更新，請重新選取檔案。"
            : "Build still uses the earlier copy. Select the file again to update it.", row.Message!.Action));
        Assert.Equal([chinese ? "來源 1" : "Source 1"], model.Issues[0].LocationChips);
        Assert.Equal([chinese ? "來源 2" : "Source 2"], model.Issues[1].LocationChips);
        IReadOnlyList<OutputConfirmationWarningRow> confirmation = MergeIssueProjection.FormatWarningRows(
            projection.Snapshot, ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English), null);
        Assert.Equal(2, confirmation.Count);
        Assert.Equal(model.Issues.Select(static row => row.Sentence), confirmation.Select(static row => row.Role));
        Assert.Equal(model.Issues.Select(static row => row.Message!.LocationText + Environment.NewLine + row.Message.Action),
            confirmation.Select(static row => row.Detail));
    }

    private static void AssertGroupedWarningsKeepEachFileName(CompositionIssueSnapshot original, ShellTextResources text)
    {
        CompositionIssue first = original.Occurrences[0].Details.OfType<CompositionIssueSelectedFileDetail>().Single().Issue;
        CompositionIssue second = new(first.Code, first.Message, "other-mapping", first.Severity,
            arguments: ["other-mapping", "second.bin", first.Arguments[2], first.Arguments[3]]);
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(original.Identity,
            new(original.Identity, new([])), [], selectedFileIssues: new(original.Identity, [first, second]));
        var projection = new MergeIssueProjection();
        projection.Present(snapshot, text);
        IssueListItem group = Assert.Single(projection.Model!.Issues);
        Assert.Equal(2, group.OccurrenceCount);
        Assert.Contains(group.DetailLines, static line => line.Contains("source.bin", StringComparison.Ordinal));
        Assert.Contains(group.DetailLines, static line => line.Contains("second.bin", StringComparison.Ordinal));
        IReadOnlyList<OutputConfirmationWarningRow> rows = MergeIssueProjection.FormatWarningRows(snapshot, text, null);
        Assert.Equal(2, rows.Count);
        Assert.Contains("source.bin", rows[0].Detail, StringComparison.Ordinal);
        Assert.Contains("second.bin", rows[1].Detail, StringComparison.Ordinal);
        Assert.DoesNotContain("source.bin", rows[1].Detail, StringComparison.Ordinal);
    }
}
