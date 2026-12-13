using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class BuildOutcomeTests
{
    /// <summary>Navigation preserves the committed output while the shared toast owns its own lifetime.</summary>
    [Theory]
    [InlineData("home")]
    [InlineData("merge")]
    [InlineData("replace-mode")]
    [InlineData("merge-mode")]
    public void LatestOutputSurvivesWorkflowNavigation(string destination)
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        if (destination == "merge-mode")
        {
            viewModel.ShowMergeCommand.Execute(null);
        }
        else
        {
            // The General Replace choice exists only for an IC that publishes it.
            viewModel.WorkflowSession.SelectedIc = "NT51926";
            OpenReplace(viewModel, ExperienceIds.CtrlRamReplace);
        }

        ShowBuildToast(viewModel);

        switch (destination)
        {
            case "home":
                viewModel.ShowHomeCommand.Execute(null);
                break;
            case "merge":
                viewModel.ShowMergeCommand.Execute(null);
                break;
            case "replace-mode":
                viewModel.Replace.SelectedReplaceMode = ExperienceIds.GeneralReplace;
                Assert.Equal(ExperienceIds.GeneralReplace, viewModel.Replace.SelectedReplaceMode);
                break;
            default:
                viewModel.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
                Assert.Equal(ExperienceIds.GeneralMerge, viewModel.Merge.SelectedMergeMode);
                break;
        }

        Assert.True(viewModel.BuildResult.HasLatestCommittedOutput);
    }

    /// <summary>Changing inputs does not discard the last committed output.</summary>
    [Fact]
    public void LatestOutputSurvivesAnInputChange()
    {
        using TempWorkspace workspace = TempWorkspace.Create("build-toast-input");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        OpenReplace(viewModel, ExperienceIds.CtrlRamReplace);
        ShowBuildToast(viewModel);

        viewModel.SetSlotFile("replace-base", workspace.Write("base.bin", new byte[0x40000]));

        Assert.True(viewModel.BuildResult.HasLatestCommittedOutput);
    }

    /// <summary>A real Standard Merge output remains reachable after replacing an input.</summary>
    [Fact]
    public async Task StandardMergeLatestOutputSurvivesInputChanges()
    {
        using TempWorkspace workspace = TempWorkspace.Create("build-toast-merge-input");
        MainWindowViewModel shell = await CreateSelectedFileStandardMergeAsync(workspace);
        string output = workspace.PathFor("merged.bin");

        await shell.Merge.RequestBuildOutputDeliveryAsync();
        await shell.ConfirmLooseBuildAsync(output);

        Assert.True(shell.RunSession.LastRunResult.Succeeded, shell.RunSession.LastRunResult.Detail);
        Assert.True(HasCompletionToast(shell));

        string replacement = workspace.PathFor("replacement-dp.bin");
        File.Copy(shell.Merge.MergeDpSlot.FilePath!, replacement);
        await shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.MergeDp, replacement,
            TestContext.Current.CancellationToken);

        Assert.True(shell.BuildResult.HasLatestCommittedOutput);
    }

    /// <summary>A real CtrlRAM output remains reachable after replacing its Base.</summary>
    [Fact]
    public async Task CtrlRamLatestOutputSurvivesBaseChanges()
    {
        using StandardMergeGoldenManifest golden = StandardMergeGoldenManifest.Load();
        using TempWorkspace workspace = TempWorkspace.Create("build-toast-ctrlram-input");
        byte[] baseBytes = golden.ReadExpectedOutput(golden.CaseByIc("51926", "nt51926-gen-flash"));
        MainWindowViewModel shell = CreateCtrlRamVersionReadyViewModel(baseBytes, workspace);

        Assert.True(await shell.Replace.RequestCtrlRamBuildSettingsAsync());
        await shell.ConfirmLooseBuildAsync(workspace.PathFor("replaced.bin"));

        Assert.True(shell.RunSession.LastRunResult.Succeeded, shell.RunSession.LastRunResult.Detail);
        Assert.True(HasCompletionToast(shell));

        shell.SetSlotFile(CompositionSlotIds.ReplaceBase, workspace.Write("other-base.bin", baseBytes));

        Assert.True(shell.BuildResult.HasLatestCommittedOutput);
    }

    /// <summary>An unreadable replacement cannot discard a previously committed output.</summary>
    [Fact]
    public async Task UnreadableInputDoesNotDiscardLatestOutput()
    {
        using TempWorkspace workspace = TempWorkspace.Create("build-toast-unreadable");
        MainWindowViewModel shell = await CreateSelectedFileStandardMergeAsync(workspace);
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        await shell.ConfirmLooseBuildAsync(workspace.PathFor("merged.bin"));
        Assert.True(HasCompletionToast(shell));
        string unreadable = workspace.Write("unreadable-dp.bin",
            File.ReadAllBytes(shell.Merge.MergeDpSlot.FilePath!));
        using FileStream fileLock = new FileStream(unreadable, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        await shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.MergeDp, unreadable,
            TestContext.Current.CancellationToken);

        Assert.True(shell.BuildResult.HasLatestCommittedOutput);
    }

    /// <summary>Editing or removing a mapping preserves the last committed output.</summary>
    [Theory]
    [InlineData(false, "edit")]
    [InlineData(false, "remove")]
    [InlineData(true, "edit")]
    [InlineData(true, "remove")]
    public void LatestOutputSurvivesGeneralMappingChanges(bool merge, string change)
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        GeneralMappingRowViewModel row;
        if (merge)
        {
            viewModel.ShowMergeCommand.Execute(null);
            viewModel.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
            viewModel.Merge.AddGeneralMergeMappingCommand.Execute(null);
            row = viewModel.Merge.GeneralMergeMappings[^1];
        }
        else
        {
            viewModel.WorkflowSession.SelectedIc = "NT51926";
            OpenReplace(viewModel, ExperienceIds.GeneralReplace);
            viewModel.Replace.AddGeneralReplaceMappingCommand.Execute(null);
            row = viewModel.Replace.GeneralReplaceMappings[^1];
        }

        ShowBuildToast(viewModel);

        if (change == "edit")
        {
            row.TargetStartAddress = "not-an-address";
        }
        else
        {
            viewModel.WorkflowSession.RemoveGeneralMappingRow(row);
        }

        Assert.True(viewModel.BuildResult.HasLatestCommittedOutput);
    }

    private static void ShowBuildToast(MainWindowViewModel viewModel)
    {
        string outputPath = Path.Combine(Path.GetTempPath(), "output", "firmware.bin");
        Assert.True(viewModel.TryShowBuildCompleted(CreateRunResult(succeeded: true, outputPath), build: true));
        Assert.True(HasCompletionToast(viewModel));
    }

    internal static bool HasCompletionToast(MainWindowViewModel viewModel)
    {
        return viewModel.Reports.HasReportToast &&
            viewModel.Reports.ShellToastTitle == viewModel.Text.BuildCompletedTitle;
    }
}
