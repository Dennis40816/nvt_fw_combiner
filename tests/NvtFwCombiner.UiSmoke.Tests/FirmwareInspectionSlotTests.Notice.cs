using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class FirmwareInspectionSlotTests
{
    /// <summary>A newer selected BIN replaces an open IC notice and its accept target.</summary>
    [Fact]
    public async Task IcNoticeProjectsLatestSelectedFileAndAcceptsOnlyItsDetectedContext()
    {
        using TempWorkspace workspace = TempWorkspace.Create("firmware-ic-notice-latest");
        string first = workspace.Write("first.bin", [0x01]);
        string second = workspace.Write("second.bin", [0x02]);
        MainWindowViewModel shell = CreateBatchInspectionViewModel((_, _, inputs) =>
        [
            .. inputs.Select(input => new FirmwareInspectionSnapshotResult(input.InspectionId,
                new FirmwareInspectionSnapshot(input.Path == first ? "NT51927" : "NT51928",
                    null, null, null, null, null)
                {
                    DetectedIcHintSource = input.Path == first ? FirmwareIcHintSource.FileName : FirmwareIcHintSource.PrintableHeader,
                })),
        ]);
        OpenReplace(shell, ExperienceIds.CtrlRamReplace);
        shell.WorkflowSession.SelectedIc = "NT51926";
        await shell.WorkflowSession.SetSlotFileAsync("replace-base", first, TestContext.Current.CancellationToken);
        // The old VM cannot supply a shared notice projection; its accepted-IC tests remain intact.
        ToastModel firstToast = Assert.IsType<ToastModel>(shell.WorkflowSession.FirmwareMismatchNotice);
        ToastActions firstNotice = Assert.IsType<ToastActions>(firstToast.Actions);
        Assert.Equal("first.bin", firstNotice.FileName);
        Assert.Equal("NT51926", firstNotice.CurrentValue);
        Assert.Equal("NT51927", firstNotice.DetectedValue);
        // The prompt names where the IC came from, the IC and the current IC, and the buttons name both ICs.
        Assert.Equal("File name suggests NT51927", firstToast.Title);
        Assert.Equal("Because the file name contains NT51927, the app suggests switching from NT51926 to NT51927. " +
            "Switch only if this BIN is for NT51927. This prompt does not check or change the BIN.", firstToast.Detail);
        Assert.Equal("IC in file name", firstNotice.DetectedLabel);
        Assert.Equal("Keep NT51926", firstNotice.SafeLabel);
        Assert.Equal("Switch to NT51927", firstNotice.AcceptLabel);
        await shell.WorkflowSession.SetSlotFileAsync("replace-base", second, TestContext.Current.CancellationToken);
        ToastModel latestToast = Assert.IsType<ToastModel>(shell.WorkflowSession.FirmwareMismatchNotice);
        ToastActions latest = Assert.IsType<ToastActions>(latestToast.Actions);
        Assert.Equal("BIN header suggests NT51928", latestToast.Title);
        Assert.StartsWith("Because the header text of this BIN names NT51928, the app suggests switching from NT51926 to NT51928.", latestToast.Detail, StringComparison.Ordinal);
        Assert.Equal("IC in BIN header", latest.DetectedLabel);
        Assert.Equal("Switch to NT51928", latest.AcceptLabel);
        Assert.Equal("second.bin", latest.FileName);
        Assert.Equal("NT51926", latest.CurrentValue);
        Assert.Equal("NT51928", latest.DetectedValue);
        Assert.Same(shell.WorkflowSession.AcceptFirmwareIcMismatchCommand, latest.AcceptCommand);
        Assert.Same(shell.WorkflowSession.DismissFirmwareIcMismatchCommand, latest.DismissCommand);
        latest.AcceptCommand.Execute(null);
        await CurrentInspection(shell).ActiveTask;
        Assert.Equal("NT51928", shell.WorkflowSession.SelectedIc);
        Assert.Null(shell.WorkflowSession.FirmwareMismatchNotice);
    }
}
