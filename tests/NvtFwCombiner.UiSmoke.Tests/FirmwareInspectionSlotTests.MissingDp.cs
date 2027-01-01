using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Standard Merge inspection of unavailable DP files.</summary>
public sealed partial class FirmwareInspectionSlotTests
{
    /// <summary>Choosing a missing DP identifies the failed input and revokes a previously available Build.</summary>
    [Fact]
    public async Task MissingStandardDpFailsInspectionAndDisablesBuild()
    {
        using var workspace = TempWorkspace.Create("standard-missing-dp");
        MainWindowViewModel model = await PresentationTestHost.CreateConfiguredFormatViewModelAsync(workspace);
        model.ShowMergeCommand.Execute(null);
        model.WorkflowSession.SelectedIc = "NT51929";
        model.Merge.SelectedMergeMode = ExperienceIds.StandardMerge;
        CancellationToken token = TestContext.Current.CancellationToken;
        await model.WorkflowSession.SetSlotFileAsync(
            CompositionSlotIds.MergeDp, workspace.Write("dp.bin", new byte[0x6000]), token);
        await model.WorkflowSession.SetSlotFileAsync(
            CompositionSlotIds.MergeTp, workspace.Write("tp.bin", CreateUiAbTpImage(0x81, 0, 1, 4, 1, 0x5102)), token);
        Assert.True(model.Merge.BuildMergeCommand.CanExecute(null));

        await model.WorkflowSession.SetSlotFileAsync(
            CompositionSlotIds.MergeDp, workspace.PathFor("missing-dp.bin"), token);

        Assert.Equal(WorkflowInspectionAttemptState.Failed, model.Merge.Inspection.State);
        Assert.Equal(InputArtifactInspectionIssueCodes.SourceUnreadable,
            model.Merge.MergeDpSlot.CurrentInspectionProjection?.InputSlotStatus?.InspectionIssueCode);
        Assert.Contains("missing-dp.bin", model.Merge.Inspection.Loading.Detail, StringComparison.Ordinal);
        Assert.False(model.Merge.BuildMergeCommand.CanExecute(null));
    }
}
