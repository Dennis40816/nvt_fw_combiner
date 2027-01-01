using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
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
        foreach (bool chinese in new[] { false, true, false })
        {
            host.Shell.SelectedLanguage = chinese ? "Traditional Chinese" : "English";
            host.Render();
            Assert.Equal(1, List(host).Model!.ErrorCount);
            Assert.Equal(1, host.Model.ErrorCount);
            Assert.Equal(chinese ? "有 1 個輸入問題阻擋建置" : "Blocked by 1 input issue",
                host.Panel.FindControl<TextBlock>("LayoutIssues")!.Text);
            Assert.Empty(host.Panel.FindControl<StackPanel>("LayoutInputErrors")!.Children);
            Assert.False(host.Panel.FindControl<StackPanel>("LayoutNotice")!.IsVisible);
            FirmwareSlotViewModel slot = Assert.Single(host.Shell.Replace.ReplaceSlots, static slot => slot.IsSemanticStateError);
            await FirmwareSlotCardAssertions.ErrorMarkerOnlyAsync(host.Window, slot, slot.IssueCard!.Summary, host.Render);
        }
        host.Capture("ctrlram-issues-light");
    }

    private static async Task LoadIssuesAsync(ReplaceOutputLayoutTestHost host, TempWorkspace workspace, string ic = "NT51950")
    {
        host.Shell.WorkflowSession.SelectedIc = ic;
        host.Shell.WorkflowSession.SelectedNumber = "single";
        byte[] baseImage = WithUiTpSvnStamp(CreateUiAbTpImage(0x42, 0, 2, 0, 0, 0x1234));
        if (ic == "NT51926")
        {
            // NT51926 declares its Backup at 0x3B000 and its end flag at 0x3BFFC.
            baseImage.AsSpan(UiTpBackupStart, 0x1000).CopyTo(baseImage.AsSpan(0x3B000));
            baseImage.AsSpan(UiTpBackupStart, 0x1000).Clear();
        }
        await host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase,
            workspace.Write("base.bin", baseImage), TestContext.Current.CancellationToken);
        await host.Shell.WorkflowSession.SetSlotFileAsync("replace-ctrlram-nf",
            workspace.Write("nf-ctrlram.bin", CreateHexPattern(0x5000)), TestContext.Current.CancellationToken);
        await host.Shell.WorkflowSession.SetSlotFileAsync("replace-ctrlram-normal",
            workspace.Write("ctrlram.txt", CreateHexPattern(1)), TestContext.Current.CancellationToken);
        await host.SettleAsync();
    }
}
