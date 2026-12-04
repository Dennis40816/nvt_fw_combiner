using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Exercises General Replace authoring, readiness and mapping state.</summary>
public sealed partial class GeneralWorkflowTests
{
    /// <summary>Verifies General Replace authors base BIN and explicit range rows as separate UI state.</summary>
    [Fact]
    public void GeneralReplaceUsesIndependentBaseAndEditableMappings()
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.WorkflowSession.SelectedIc = "NT51926";

        OpenReplace(viewModel, Domain.Composition.ExperienceIds.GeneralReplace);

        Assert.True(viewModel.Replace.IsGeneralReplaceModeSelected);
        Assert.False(viewModel.Replace.IsStructuredReplaceModeSelected);
        Assert.Empty(viewModel.Replace.ReplaceSlots);
        Assert.Equal("replace-base", viewModel.Replace.ReplaceBaseSlot.SlotId);
        Assert.NotEmpty(viewModel.Replace.ReplaceCoverageSegments);
        Assert.Equal("Waiting for Base BIN", viewModel.Replace.ReplaceMemoryRangeLabel);
        Assert.Contains("explicit profile-approved", viewModel.Replace.SelectedReplaceModeDescription, StringComparison.Ordinal);
        Assert.False(viewModel.Replace.PreviewReplaceCommand.CanExecute(null));
        Assert.Equal(
            "Customized Replace is not ready; check the base BIN, mappings, and Build status.",
            viewModel.Replace.ReplaceReadinessStatus);
        GeneralReplaceMappingViewModel initial = Assert.Single(viewModel.Replace.GeneralReplaceMappings);
        Assert.False(initial.CanSelectFile);
        Assert.True(initial.IsFileSelectionPending);
        Assert.Equal("Load the prerequisite input, then inspect again.", initial.FileSelectionAvailabilityMessage);

        viewModel.SelectedLanguage = "Traditional Chinese";

        Assert.Equal("請載入必要的前置輸入後重新檢查。", initial.FileSelectionAvailabilityMessage);

        viewModel.Replace.AddGeneralReplaceMappingCommand.Execute(null);
        Assert.Equal(2, viewModel.Replace.GeneralReplaceMappings.Count);

        viewModel.WorkflowSession.RemoveGeneralMappingRow(viewModel.Replace.GeneralReplaceMappings[0]);
        _ = Assert.Single(viewModel.Replace.GeneralReplaceMappings);
        Assert.Equal(1, viewModel.Replace.GeneralReplaceMappings[0].Index);
        Assert.Equal("No replacement BIN selected", viewModel.Replace.GeneralReplaceMappings[0].DisplayName);
        Assert.Equal(string.Empty, viewModel.Replace.GeneralReplaceMappings[0].DisplayDetail);
    }

    /// <summary>Verifies a General Replace shape without an exact V2 route fails closed.</summary>
    [Fact]
    public void GeneralReplaceWithoutExactRouteStaysBlocked()
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.ShowReplaceCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51950";
        string retainedMode = viewModel.Replace.SelectedReplaceMode;

        viewModel.Replace.SelectedReplaceMode =
            Domain.Composition.ExperienceIds.GeneralReplace;

        Assert.DoesNotContain(
            Domain.Composition.ExperienceIds.GeneralReplace,
            viewModel.Replace.ReplaceModeChoices);
        Assert.Equal(retainedMode, viewModel.Replace.SelectedReplaceMode);
    }

    /// <summary>General Replace Home authoring excludes an IC without an exact V2 route.</summary>
    [Fact]
    public void GeneralReplaceHomeDraftExcludesIcWithoutExactRoute()
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.BeginGeneralReplaceFromHomeCommand.Execute(null);

        Assert.True(viewModel.WorkflowSession.IsWorkflowContextModalOpen);
        Assert.DoesNotContain(
            "NT51950",
            viewModel.WorkflowSession.WorkflowContextSetup.IcChoices);
    }

}
