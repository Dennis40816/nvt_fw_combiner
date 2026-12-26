using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Exercises firmware Drop actions through the real Avalonia event boundary.</summary>
[Collection(UiAvaloniaRuntimeCollection.Name)]
public sealed class FirmwareDropProcessSmokeTests
{
    /// <summary>Empty drops, a single folder and multiple files preserve the accepted slot session.</summary>
    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task FirmwareDropRejectsEmptyFolderOrMultipleFilesWithoutReplacingSelection(int itemCount)
    {
        using var golden = StandardMergeGoldenManifest.Load();
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-ui-drop-cardinality");
        JsonElement goldenCase = golden.CaseByIc("51926", "nt51926-gen-flash");
        MainWindowViewModel viewModel = await Task.Run(() =>
        {
            MainWindowViewModel prepared = PresentationTestHost.CreateViewModel();
            prepared.WorkflowSession.SelectedIc = "NT51926";
            prepared.ShowMergeCommand.Execute(null);
            prepared.Merge.SelectedMergeMode = ExperienceIds.StandardMerge;
            golden.CopyInputFilesToMergeSlots(prepared, workspace, goldenCase);
            return prepared;
        }, TestContext.Current.CancellationToken);
        FirmwareSlotViewModel slot = viewModel.Merge.MergeDpSlot;
        string acceptedPath = Assert.IsType<string>(slot.FilePath);
        FirmwareInspectionSnapshot acceptedProjection =
            Assert.IsType<FirmwareInspectionSnapshot>(slot.CurrentInspectionProjection);
        AuthoringRevision acceptedRevision = viewModel.Merge.StandardMergeAuthoringRevision;
        Task acceptedTask = viewModel.Merge.Inspection.ActiveTask;
        FirmwareSlotFactViewModel[] acceptedFacts = [.. slot.FirmwareFacts];
        var card = new FirmwareSlotCard { BrowseLabel = "Browse", DataContext = slot };
        var window = new Window { DataContext = viewModel, Content = card };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            string[] rejectedPaths = itemCount switch
            {
                0 => [],
                1 => [workspace.Root],
                _ => [workspace.Write("first.bin", [0xA5]), workspace.Write("second.bin", [0xA5])],
            };
            await RaiseDropAsync(window, card, rejectedPaths);
            await Dispatcher.UIThread.InvokeAsync(static () => { });

            Assert.Equal(acceptedPath, slot.FilePath);
            Assert.Same(acceptedProjection, slot.CurrentInspectionProjection);
            Assert.Equal(acceptedRevision, viewModel.Merge.StandardMergeAuthoringRevision);
            Assert.Same(acceptedTask, viewModel.Merge.Inspection.ActiveTask);
            Assert.Equal(acceptedFacts, slot.FirmwareFacts);
            Assert.True(viewModel.Merge.PreviewMergeCommand.CanExecute(null));
            Assert.True(viewModel.Reports.HasReportToast);
            Assert.Equal("Only one local file can be dropped at a time.", viewModel.Reports.ShellToastTitle);
            string facts = itemCount == 2 ? "Files: first.bin, second.bin" + Environment.NewLine : string.Empty;
            Assert.Equal(facts + "Drop a single local file again.", viewModel.Reports.ReportToastText);
            var chinese = ShellTextResources.For(ShellLanguage.ChineseTraditional);
            Assert.Equal("一次只能拖放一個本機檔案。", chinese.FileDropRejectedTitle);
            Assert.Equal("請重新拖放一個本機檔案。", chinese.FileDropRejectedDetail);
        }
        finally
        {
            await ReportControlTestHost.CloseAndFlushAsync(window);
        }
    }

    /// <summary>One local file reaches inspection, which rejects a non-BIN extension.</summary>
    [AvaloniaTheory]
    [InlineData("dp-input.bin", null)]
    [InlineData("dp-input.txt", InputArtifactInspectionIssueCodes.ExtensionNotAccepted)]
    public async Task FirmwareDropInspectsOneLocalFile(string fileName, string? expectedError)
    {
        using var golden = StandardMergeGoldenManifest.Load();
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-ui-drop-single");
        JsonElement goldenCase = golden.CaseByIc("51926", "nt51926-gen-flash");
        string sourcePath = golden.ManifestPath(goldenCase.GetProperty("inputs").GetProperty("dp-input"));
        string droppedPath = workspace.PathFor(fileName);
        File.Copy(sourcePath, droppedPath);
        MainWindowViewModel viewModel = await Task.Run(() =>
        {
            MainWindowViewModel prepared = PresentationTestHost.CreateViewModel();
            prepared.WorkflowSession.SelectedIc = "NT51926";
            prepared.ShowMergeCommand.Execute(null);
            prepared.Merge.SelectedMergeMode = ExperienceIds.StandardMerge;
            return prepared;
        }, TestContext.Current.CancellationToken);
        FirmwareSlotViewModel slot = viewModel.Merge.MergeDpSlot;
        var card = new FirmwareSlotCard { BrowseLabel = "Browse", DataContext = slot };
        var window = new Window { DataContext = viewModel, Content = card };

        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            await RaiseDropAsync(window, card, droppedPath);
            await viewModel.Merge.Inspection.ActiveTask.WaitAsync(
                TimeSpan.FromSeconds(15),
                TestContext.Current.CancellationToken);

            Assert.Equal(droppedPath, slot.FilePath);
            Assert.False(viewModel.Reports.HasReportToast);
            if (expectedError is not null)
            {
                Assert.Equal(expectedError, slot.CurrentInspectionProjection?.InputSlotStatus?.InspectionIssueCode);
                Assert.True(slot.BlocksBuild);
            }
        }
        finally
        {
            window.Close();
        }
    }

    internal static async Task RaiseDropAsync(Window window, FirmwareSlotCard card, params string[] paths)
    {
        Border zone = Assert.Single(card.GetVisualDescendants().OfType<Border>(),
            candidate => Equals(candidate.Tag, card.Display.SelectionId));
        using var transfer = new DataTransfer();
        DragEventArgs drop = await CreateDropEventAsync(window.StorageProvider, zone, paths, transfer);
        zone.RaiseEvent(drop);
        Assert.True(drop.Handled);
    }

    internal static async Task<DragEventArgs> CreateDropEventAsync(
        IStorageProvider storageProvider,
        Border source,
        IReadOnlyList<string> paths,
        DataTransfer transfer)
    {
        foreach (string path in paths)
        {
            IStorageItem? file = Directory.Exists(path)
                ? await storageProvider.TryGetFolderFromPathAsync(new Uri(path))
                : await storageProvider.TryGetFileFromPathAsync(new Uri(path));
            Assert.NotNull(file);
            var item = new DataTransferItem();
            item.SetFile(file);
            transfer.Add(item);
        }

        return new DragEventArgs(DragDrop.DropEvent, transfer, source, default, KeyModifiers.None);
    }
}
