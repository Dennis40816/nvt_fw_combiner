using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class CtrlRamIssueTests
{
    /// <summary>Every accepted context change withdraws the dialog through the shared projection.</summary>
    [AvaloniaTheory]
    [InlineData("selection")]
    [InlineData("file")]
    [InlineData("mode")]
    [InlineData("route")]
    [InlineData("publication")]
    [InlineData("home")]
    [InlineData("merge")]
    public async Task ContextChangesCloseTheDialog(string change)
    {
        using var workspace = TempWorkspace.CreateShort();
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace);
        await LoadIssuesAsync(host, workspace, change == "mode" ? "NT51926" : "NT51950");
        MergeIssueProjection projection = host.Shell.Replace.Issues.Projection;
        Assert.True(projection.Model is not null,
            $"AcceptedSession={host.Shell.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession is not null}; " +
            string.Join("; ", host.Shell.Replace.ReplaceBaseSlot.InputAuthoringIssues.Select(issue => $"{issue.Code}: {issue.Message}")));
        IssueListItem warning = projection.Model.Issues.Single(item => item.HexLocations.Count > 0);
        projection.SelectedKey = warning.Key;
        warning.HexLocations[0].Open();
        Assert.True(projection.IsHexDialogOpen);
        switch (change)
        {
            case "selection": projection.SelectedKey = projection.Model.Issues[0].Key; break;
            case "file":
                await host.Shell.WorkflowSession.SetSlotFileAsync("replace-ctrlram-nf",
                    workspace.Write("other.bin", CreateHexPattern(0x5000)), TestContext.Current.CancellationToken);
                break;
            case "mode":
                Assert.Contains(ExperienceIds.GeneralReplace, host.Shell.Replace.ReplaceModeChoices);
                host.Shell.Replace.SelectedReplaceMode = ExperienceIds.GeneralReplace;
                Assert.Null(projection.Model);
                break;
            case "route": host.Shell.WorkflowSession.SelectedIc = "NT51926"; break;
            case "publication":
                host.Shell.Replace.InvalidateCanonicalCatalogSessions();
                host.Shell.Replace.NotifyCommandAvailabilityChanged();
                Assert.Null(projection.Model);
                break;
            default:
                (change == "home" ? host.Shell.ShowHomeCommand : host.Shell.ShowMergeCommand).Execute(null);
                if (host.Shell.Navigation.IsNavigationClearConfirmationOpen)
                {
                    host.Shell.Navigation.ConfirmNavigationAndClearCommand.Execute(null);
                }
                Assert.Equal(change == "home" ? ShellPage.Home : ShellPage.Merge, host.Shell.SelectedPage);
                break;
        }
        host.Render();
        Assert.False(projection.IsHexDialogOpen);
    }

    /// <summary>Empty CtrlRAM pages use the same hidden/ready card policy as Merge.</summary>
    [AvaloniaFact]
    public async Task EmptyListUsesSharedReadyState()
    {
        using var workspace = TempWorkspace.CreateShort();
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace);
        IssueList list = List(host);
        Assert.Null(list.Model);
        Assert.Empty(list.EmptyMessage);
        Assert.False(list.FindControl<Border>("IssueListCard")!.IsVisible);
        host.Shell.WorkflowSession.SelectedIc = "NT51950";
        await host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase,
            workspace.Write("base.bin", CreateUiAbTpImage(0x42, 0, 2, 0, 0, 0x1234)), TestContext.Current.CancellationToken);
        await host.Shell.WorkflowSession.SetSlotFileAsync("replace-ctrlram-nf",
            workspace.Write("nf.bin", CreateHexPattern(0x2A10)), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        Assert.True(host.Shell.Replace.CanBuildReplace);
        Assert.Null(list.Model);
        Assert.Equal("No issues.", list.EmptyMessage);
        Assert.True(list.FindControl<Border>("IssueListCard")!.IsVisible);
        host.Shell.SelectedLanguage = "Traditional Chinese";
        host.Render();
        Assert.Equal("沒有問題。", list.EmptyMessage);
    }
}
