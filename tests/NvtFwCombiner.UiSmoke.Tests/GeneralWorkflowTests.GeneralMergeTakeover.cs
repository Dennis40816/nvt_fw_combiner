using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class GeneralWorkflowTests
{
    /// <summary>Same-length reselection reaches Preview and Build with the complete current output.</summary>
    [AvaloniaTheory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task SelectingSameLengthSourceKeepsBuildAvailable(bool differentPath, bool sameBytes)
    {
        using var workspace = TempWorkspace.Create("customized-merge-same-length");
        string first = workspace.Write("first.bin", [1, 2, 3, 4]);
        string second = differentPath ? workspace.PathFor("second.bin") : first;
        byte[] selectedBytes = sameBytes ? [1, 2, 3, 4] : [5, 6, 7, 8];
        string outputPath = workspace.PathFor("output.bin");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.ShowMergeCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51926";
        viewModel.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        viewModel.Merge.GeneralMergeOutputLength = "0x10";
        GeneralMergeMappingViewModel mapping = Assert.Single(viewModel.Merge.GeneralMergeMappings);
        mapping.SourceStartAddress = "0";
        mapping.TargetStartAddress = "4";
        mapping.Length = "4";
        await viewModel.WorkflowSession.SetSlotFileAsync(mapping.MappingId, first, TestContext.Current.CancellationToken);
        Assert.True(viewModel.Merge.CanBuildMerge, viewModel.Merge.MergeReadinessStatus);
        await File.WriteAllBytesAsync(second, selectedBytes, TestContext.Current.CancellationToken);

        await viewModel.WorkflowSession.SetSlotFileAsync(mapping.MappingId, second, TestContext.Current.CancellationToken);

        Assert.Equal(FileStamp.FromBytes(selectedBytes), mapping.AcceptedFileStamp);
        Assert.Equal(WorkflowInspectionAttemptState.Succeeded, viewModel.Merge.Inspection.State);
        Assert.True(viewModel.Merge.CanBuildMerge, viewModel.Merge.MergeReadinessStatus);
        await viewModel.Merge.PreviewMergeCommand.ExecuteAsync(null);
        Assert.True(viewModel.RunSession.LastRunResult.Succeeded, viewModel.RunSession.LastRunResult.Detail);
        await File.WriteAllBytesAsync(second, [9, 9, 9, 9], TestContext.Current.CancellationToken);
        await viewModel.Merge.RequestBuildOutputDeliveryAsync();
        await viewModel.ConfirmLooseBuildAsync(outputPath);
        Assert.True(viewModel.RunSession.LastRunResult.Succeeded, viewModel.RunSession.LastRunResult.Detail);
        byte[] expected = [.. Enumerable.Repeat((byte)0xFF, 16)];
        selectedBytes.CopyTo(expected, 4);
        Assert.Equal(expected, await File.ReadAllBytesAsync(outputPath, TestContext.Current.CancellationToken));
    }

    /// <summary>Synthetic source accepted before the on-disk file changes.</summary>
    private static readonly byte[] MergeReselectInitialBytes = [0xA5, 0x5A];

    /// <summary>Synthetic source accepted only after explicit reselection.</summary>
    private static readonly byte[] MergeReselectChangedBytes = [0xA5, 0xC3];

    /// <summary>NT51926 builds accepted source bytes until explicitly reselecting the changed file.</summary>
    [Fact]
    public async Task GeneralMergeNt51926BuildUsesReselectedSource()
    {
        using var workspace = TempWorkspace.Create("customized-merge-51926-source-reselect");
        string sourcePath = workspace.Write("source.bin", MergeReselectInitialBytes);
        string outputPath = workspace.PathFor("customized-merge.bin");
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
        Assert.Equal("nt51926-customized-merge-logical-candidate", viewModel.Reports.LoadedReport.ProfileId);
        AssertInspectionTerminal(viewModel.Merge.Inspection);

        await File.WriteAllBytesAsync(sourcePath, MergeReselectChangedBytes, TestContext.Current.CancellationToken);
        await viewModel.Merge.RequestBuildOutputDeliveryAsync();
        await viewModel.ConfirmLooseBuildAsync(outputPath);

        Assert.True(viewModel.RunSession.LastRunResult.Succeeded, viewModel.RunSession.LastRunResult.Detail);
        Assert.Equal(MergeReselectInitialBytes, File.ReadAllBytes(outputPath)[0x3E020..0x3E022]);

        await viewModel.WorkflowSession.SetSlotFileAsync(
            mapping.MappingId, sourcePath, TestContext.Current.CancellationToken);
        Assert.True(
            mapping.AcceptedFileStamp == FileStamp.FromBytes(MergeReselectChangedBytes),
            $"{mapping.InspectionIssueMessage} | {viewModel.Merge.MergeReadinessStatus}");
        await viewModel.Merge.RequestBuildOutputDeliveryAsync();
        await viewModel.ConfirmLooseBuildAsync(outputPath);

        Assert.True(viewModel.RunSession.LastRunResult.Succeeded, viewModel.RunSession.LastRunResult.Detail);
        Assert.Equal(MergeReselectChangedBytes, File.ReadAllBytes(outputPath)[0x3E020..0x3E022]);
        Assert.Equal(MergeReselectChangedBytes, File.ReadAllBytes(sourcePath));
    }
}
