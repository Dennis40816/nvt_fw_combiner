using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class CtrlRamIssueTests
{
    /// <summary>Records the same synthetic pre-session refusal page before and after wiring its findings.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CapturePreCompilationShortActiveRecord(bool chinese)
    {
        using var workspace = TempWorkspace.CreateShort();
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(
            workspace, 1280, 800, chinese: chinese);
        await LoadPreCompilationAsync(host, workspace);
        Assert.Null(host.Shell.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession);
        Assert.Contains(host.Shell.Replace.ReplaceSlots.SelectMany(slot =>
            slot.CurrentInspectionProjection?.AuthoringCompilationFindings ?? []),
            finding => finding.Identity.IssueCode == CompositionIssueCodes.InputAddressSpaceLengthMismatch);
        IssueListItem? item = host.Shell.Replace.Issues.Projection.Model is { Issues.Count: > 0 } model ? model.Issues[0] : null;
        if (item is not null)
        {
            List(host).SelectedKey = item.Key;
            host.Render();
        }
        host.Shell.Replace.Inspection.Loading.CollapseCommand.Execute(null);
        host.Render();
        Assert.True(host.Shell.Replace.Inspection.Loading.IsCollapsed);
        host.Panel.GetVisualAncestors().OfType<ScrollViewer>().First().Offset = new(0, 300);
        host.Render();
        host.Render();
        host.Capture($"ctrlram-precompilation-short-active-record-{(chinese ? "zh-TW" : "en")}");
    }

    private static async Task LoadPreCompilationAsync(ReplaceOutputLayoutTestHost host, TempWorkspace workspace)
    {
        host.Shell.WorkflowSession.SelectedIc = "NT51951";
        host.Shell.WorkflowSession.SelectedNumber = "cascade";
        byte[] reference = CreateUiAbTpImage(0x42, 0, 2, 0, 0, 0x1234);
        reference[UiTpBackupStart + FirmwareConfigLayout.ChipNumberOffset] = 2;
        await host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase,
            workspace.Write("base.bin", reference), TestContext.Current.CancellationToken);
        await host.Shell.WorkflowSession.SetSlotFileAsync("replace-ctrlram-diff",
            workspace.Write("short-active-record.bin", [0xA5]), TestContext.Current.CancellationToken);
        await host.SettleAsync();
    }
}
