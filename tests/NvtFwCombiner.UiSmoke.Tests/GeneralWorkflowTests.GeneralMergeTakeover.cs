using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class GeneralWorkflowTests
{
    /// <summary>Synthetic source accepted before the on-disk file changes.</summary>
    private static readonly byte[] MergeReselectInitialBytes = [0xA5, 0x5A];

    /// <summary>Synthetic source accepted only after explicit reselection.</summary>
    private static readonly byte[] MergeReselectChangedBytes = [0xA5, 0xC3];

    /// <summary>NT51926 builds accepted source bytes until explicitly reselecting the changed file.</summary>
    [Fact]
    public async Task GeneralMergeNt51926BuildUsesReselectedSource()
    {
        using var workspace = TempWorkspace.Create("general-merge-51926-source-reselect");
        string sourcePath = workspace.Write("source.bin", MergeReselectInitialBytes);
        string outputPath = workspace.PathFor("general-merge.bin");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.ShowMergeCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51926";
        viewModel.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        viewModel.Merge.GeneralMergeOutputLength = "0x40000";
        GeneralMergeMappingViewModel mapping = Assert.Single(viewModel.Merge.GeneralMergeMappings);
        mapping.SourceStartAddress = "0x0";
        mapping.TargetStartAddress = "0x3E020";
        mapping.Length = "0x2";
        await viewModel.WorkflowSession.SetSlotFileAsync(
            mapping.MappingId, sourcePath, TestContext.Current.CancellationToken);

        await viewModel.Merge.PreviewMergeCommand.ExecuteAsync(null);
        Assert.True(viewModel.RunSession.LastRunResult.Succeeded, viewModel.RunSession.LastRunResult.Detail);
        Assert.Equal("nt51926-general-merge-logical-candidate", viewModel.Reports.LoadedReport.ProfileId);
        AssertInspectionTerminal(viewModel.Merge.Inspection);

        await File.WriteAllBytesAsync(sourcePath, MergeReselectChangedBytes, TestContext.Current.CancellationToken);
        await viewModel.Merge.BuildMergeAsync(outputPath);

        Assert.True(viewModel.RunSession.LastRunResult.Succeeded, viewModel.RunSession.LastRunResult.Detail);
        Assert.Equal(MergeReselectInitialBytes, File.ReadAllBytes(outputPath)[0x3E020..0x3E022]);

        await viewModel.WorkflowSession.SetSlotFileAsync(
            mapping.MappingId, sourcePath, TestContext.Current.CancellationToken);
        Assert.True(
            mapping.AcceptedFileStamp == FileStamp.FromBytes(MergeReselectChangedBytes),
            $"{mapping.InspectionIssueMessage} | {viewModel.Merge.MergeReadinessStatus}");
        await viewModel.Merge.BuildMergeAsync(outputPath);

        Assert.True(viewModel.RunSession.LastRunResult.Succeeded, viewModel.RunSession.LastRunResult.Detail);
        Assert.Equal(MergeReselectChangedBytes, File.ReadAllBytes(outputPath)[0x3E020..0x3E022]);
        Assert.Equal(MergeReselectChangedBytes, File.ReadAllBytes(sourcePath));
    }
}
