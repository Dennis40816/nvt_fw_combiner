using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Exercises the production CtrlRAM page with synthetic, non-Golden diagnostic inputs.</summary>
public sealed partial class CtrlRamIssueTests
{
    /// <summary>Retains the same page and filenames before and after issue-list integration.</summary>
    [AvaloniaFact]
    public async Task CaptureCtrlRamIssuesLight()
    {
        using var workspace = TempWorkspace.CreateShort();
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace, 1280, 1600);
        await LoadIssuesAsync(host, workspace);
        ActiveSessionSnapshot session = host.Shell.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession!;
        var identity = new CompositionIssueSnapshotIdentity(session.WorkflowId, session.SelectedRouteId,
            session.AuthoringRevision, session.ResolutionToken, CompositionIssueStage.Authoring);
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity,
            new(identity, host.Shell.Replace.BuildAvailability), session.InputSlotStatuses);
        _ = Assert.Single(snapshot.Occurrences, issue => issue.Severity == CompositionIssueSeverity.Error);
        Assert.Equal(1, snapshot.WarningOccurrenceCount);
        Assert.False(host.Shell.Replace.CanBuildReplace);
        host.Capture("ctrlram-issues-light");
    }

    private static async Task LoadIssuesAsync(ReplaceOutputLayoutTestHost host, TempWorkspace workspace, string ic = "NT51950")
    {
        host.Shell.WorkflowSession.SelectedIc = ic;
        host.Shell.WorkflowSession.SelectedNumber = "single";
        await host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase,
            workspace.Write("base.bin", CreateUiAbTpImage(0x42, 0, 2, 0, 0, 0x1234)), TestContext.Current.CancellationToken);
        await host.Shell.WorkflowSession.SetSlotFileAsync("replace-ctrlram-nf",
            workspace.Write("nf-ctrlram.bin", CreateHexPattern(0x5000)), TestContext.Current.CancellationToken);
        await host.Shell.WorkflowSession.SetSlotFileAsync("replace-ctrlram-normal",
            workspace.Write("ctrlram.txt", CreateHexPattern(1)), TestContext.Current.CancellationToken);
        await host.SettleAsync();
    }
}
