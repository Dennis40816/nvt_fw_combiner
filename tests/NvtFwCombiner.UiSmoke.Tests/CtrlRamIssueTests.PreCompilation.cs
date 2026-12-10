using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class CtrlRamIssueTests
{
    /// <summary>The page retains every producer finding, in order, without manufacturing an accepted session.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PreCompilationListRetainsFindingsAndCapturedHexLifecycle(bool chinese)
    {
        using var workspace = TempWorkspace.CreateShort();
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(
            workspace, 1280, 800, chinese: chinese);
        await LoadPreCompilationAsync(host, workspace);
        MergeIssueProjection projection = host.Shell.Replace.Issues.Projection;
        FirmwareSlotViewModel[] slots = [.. host.Shell.Replace.ReplaceSlots.Concat([host.Shell.Replace.ReplaceBaseSlot]).Distinct()];
        CompiledInputArtifactInspectionFinding[] findings = [.. slots.SelectMany(slot =>
            slot.CurrentInspectionProjection?.AuthoringCompilationFindings ?? [])];
        Assert.NotEmpty(findings);
        Assert.Null(host.Shell.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession);
        Assert.Equal(findings.Select(finding => finding.Identity.IssueCode), projection.Model!.Issues.Select(item => item.DetailLines[0]));
        Assert.Equal(findings.Select(finding => finding.Severity == CompositionIssueSeverity.Error ? IssueListSeverity.Error :
            IssueListSeverity.Warning), projection.Model.Issues.Select(item => item.Severity));
        Assert.False(host.Shell.Replace.CanBuildReplace);
        Assert.False(host.Window.BuildPart<Button>("Replace", "BuildButton").IsEnabled);
        IssueListItem item = projection.Model.Issues.First(item => item.HexLocations.Count > 0);
        List(host).SelectedKey = item.Key;
        List(host).BringIntoView();
        host.Render();
        Button eye = Eye(List(host));
        Assert.Equal(chinese ? "以 Hex 檢視" : "View in Hex", ToolTip.GetTip(eye));
        Assert.True(eye.Focus(NavigationMethod.Tab));
        await File.WriteAllBytesAsync(workspace.PathFor("short-active-record.bin"), [0xFF, 0xFF], TestContext.Current.CancellationToken);
        eye.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        host.Render();
        IssueHexRangeViewModel dialog = Assert.IsType<IssueHexRangeViewModel>(projection.HexDialog);
        Assert.Same(slots.Single(slot => slot.DisplayName == dialog.FileName).CurrentInspectionProjection!.Capture, dialog.Capture);
        Assert.Equal(new byte[] { 0xA5 }, dialog.Capture.Bytes.ToArray());
        Assert.Equal(new ByteRange(0, 0x1400), dialog.Range);
        Assert.True(dialog.HasMissingBytes);
        Assert.Contains(chinese ? "缺少" : "is missing", dialog.MissingBytesMessage, StringComparison.Ordinal);
        Assert.False(host.Shell.IsCompositionActionRailVisible);
        host.Window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        host.Window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        host.Render();
        Assert.False(projection.IsHexDialogOpen);
        Assert.True(eye.IsFocused);
        eye.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        host.Render();
        projection.HexDialog!.CloseCommand.Execute(null);
        host.Render();
        Assert.False(projection.IsHexDialogOpen);
        Assert.True(eye.IsFocused);
        Assert.True(host.Shell.IsCompositionActionRailVisible);
        Assert.Null(host.Shell.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession);
    }

    /// <summary>No previously inspected pre-session finding survives a stale or replaced authoring context.</summary>
    [AvaloniaTheory]
    [InlineData("stale")]
    [InlineData("ic")]
    [InlineData("mode")]
    [InlineData("file")]
    [InlineData("publication")]
    [InlineData("home")]
    [InlineData("language")]
    public async Task PreCompilationChangesWithdrawOldResults(string change)
    {
        using var workspace = TempWorkspace.CreateShort();
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace);
        if (change == "mode")
        {
            await LoadIssuesAsync(host, workspace, "NT51926");
            await host.Shell.WorkflowSession.SetSlotFileAsync("replace-ctrlram-nf",
                workspace.Write("empty.bin", []), TestContext.Current.CancellationToken);
            await host.SettleAsync();
            Assert.Contains(ExperienceIds.GeneralReplace, host.Shell.Replace.ReplaceModeChoices);
        }
        else { await LoadPreCompilationAsync(host, workspace); }
        MergeIssueProjection projection = host.Shell.Replace.Issues.Projection;
        IssueListModel old = Assert.IsType<IssueListModel>(projection.Model);
        Assert.Null(host.Shell.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession);
        if (change != "mode")
        {
            old.Issues.First(item => item.HexLocations.Count > 0).HexLocations[0].Open();
            Assert.True(projection.IsHexDialogOpen);
        }
        switch (change)
        {
            case "stale":
                foreach (FirmwareSlotViewModel slot in host.Shell.Replace.ReplaceSlots.Concat([host.Shell.Replace.ReplaceBaseSlot]))
                {
                    slot.SetInputInspection(FirmwareInputInspectionSeverity.Blocking, "stale", availabilityIssue: MemoryInputAvailabilityIssue.ContentChanged);
                }
                host.Shell.Replace.Issues.Refresh();
                break;
            case "ic": host.Shell.WorkflowSession.SelectedIc = "NT51950"; break;
            case "mode": host.Shell.Replace.SelectedReplaceMode = ExperienceIds.GeneralReplace; break;
            case "file":
                await host.Shell.WorkflowSession.SetSlotFileAsync("replace-ctrlram-diff",
                    workspace.Write("new-record.bin", CreateHexPattern(0x1400)), TestContext.Current.CancellationToken);
                break;
            case "publication":
                host.Shell.Replace.InvalidateCanonicalCatalogSessions();
                // Catalog refresh invalidates sessions and cached inspections together.
                host.Shell.WorkflowSession.InvalidateFirmwareInspection(WorkflowInspectionOwner.Replace,
                    clearBaseProjection: true, clearSlotProjections: true);
                break;
            case "language": host.Shell.SelectedLanguage = "Traditional Chinese"; break;
            default:
                host.Shell.ShowHomeCommand.Execute(null);
                if (host.Shell.Navigation.IsNavigationClearConfirmationOpen)
                {
                    host.Shell.Navigation.ConfirmNavigationAndClearCommand.Execute(null);
                }
                break;
        }
        host.Shell.Replace.Issues.Refresh();
        host.Render();
        Assert.False(projection.IsHexDialogOpen);
        Assert.NotSame(old, projection.Model);
        if (change is "stale" or "ic" or "mode" or "publication") { Assert.Null(projection.Model); }
        if (change == "file")
        {
            Assert.DoesNotContain(projection.Model?.Issues.SelectMany(item => item.HexLocations) ?? [],
                location => location.Label.StartsWith("short-active-record.bin", StringComparison.Ordinal));
        }
    }
}
