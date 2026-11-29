// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Replace completion publishes current failures and rejects superseded inspection displays.</summary>
public sealed partial class FirmwareInspectionSlotTests
{
    /// <summary>A changed Reference publishes one blocking panel with the existing content-change reason.</summary>
    [Fact]
    public async Task ChangedReplaceReferencePublishesItsErrorAndReasonOnce()
    {
        using TempWorkspace workspace = TempWorkspace.Create("replace-layout-changed-reference");
        using StandardMergeGoldenManifest golden = StandardMergeGoldenManifest.Load();
        string path = workspace.Write("changing-reference.bin",
            File.ReadAllBytes(golden.ExpectedOutputPath(golden.CaseByIc("51926"))));
        MainWindowViewModel viewModel = CreateBatchInspectionViewModel((icId, inputs) =>
        {
            IReadOnlyList<FirmwareInspectionSnapshotResult> results = BuiltInFirmwareInspection.InspectFirmwareBatch(
                (BuiltInFirmwareInspection)TestHost.FirmwareInspectionExperience, icId, inputs);
            using FileStream stream = new(path, FileMode.Append, FileAccess.Write, FileShare.Read);
            stream.WriteByte(0);
            return results;
        });
        viewModel.WorkflowSession.SelectedIc = "NT51926";
        OpenReplace(viewModel, ExperienceIds.CtrlRamReplace);
        List<OutputLayoutPublication> completions = [];
        viewModel.Replace.OutputLayout.PropertyChanged += (_, _) =>
        {
            if (viewModel.Replace.ReplaceBaseSlot.IsInputInspectionBlocking &&
                !viewModel.Replace.ReplaceBaseSlot.IsInputInspectionPending)
            {
                completions.Add(viewModel.Replace.OutputLayout.Current);
            }
        };

        await viewModel.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase,
            path, TestContext.Current.CancellationToken);

        FirmwareSlotViewModel reference = viewModel.Replace.ReplaceBaseSlot;
        Assert.Null(reference.CurrentInspectionProjection);
        Assert.True(reference.IsInputInspectionBlocking);
        Assert.False(reference.IsInputInspectionPending);
        Assert.Equal(viewModel.Text.FirmwareInspectionStaleFileStatus, reference.InputInspectionStatus);
        OutputLayoutPublication completed = Assert.Single(completions);
        OutputLayoutPanelModel panel = Assert.IsType<OutputLayoutPanelModel>(completed.Panel);
        Assert.Equal(1, panel.ErrorCount);
        Assert.Equal(0, panel.WarningCount);
        OutputLayoutNotice notice = Assert.IsType<OutputLayoutNotice>(panel.Notice);
        Assert.Equal(OutputLayoutNoticeKind.Blocked, notice.Kind);
        Assert.Equal(Assert.Single(completed.Rows).Detail, notice.Reason);
        Assert.Contains(viewModel.Text.FirmwareInspectionStaleFileStatus, notice.Reason, StringComparison.Ordinal);
        Assert.False(viewModel.Replace.CanBuildReplace);
    }

    /// <summary>A superseded read cannot publish after its file changes; only the successor's failure reaches the panel.</summary>
    [Fact]
    public async Task SupersededReplaceReferenceDoesNotPublishItsChangedFile()
    {
        using TempWorkspace workspace = TempWorkspace.Create("replace-layout-superseded-reference");
        using StandardMergeGoldenManifest golden = StandardMergeGoldenManifest.Load();
        string firstPath = workspace.Write("first-reference.bin",
            File.ReadAllBytes(golden.ExpectedOutputPath(golden.CaseByIc("51926"))));
        string secondPath = workspace.PathFor("missing-successor.bin");
        PresentationHostServices services = PresentationTestHost.CreateServices("replace-layout-superseded");
        HeldReplaceInspection reader = new(services.Composition.FirmwareInspection);
        MainWindowViewModel viewModel = new("test-shell", "replace-layout-superseded",
            ShellLanguage.English, services, reader);
        _ = PresentationTestHost.PublishCanonicalCatalog(services, viewModel);
        viewModel.WorkflowSession.SelectedIc = "NT51926";
        OpenReplace(viewModel, ExperienceIds.CtrlRamReplace);
        Task first = viewModel.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase,
            firstPath, TestContext.Current.CancellationToken);
        try
        {
            await reader.ReadCompleted.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            using (FileStream stream = new(firstPath, FileMode.Append, FileAccess.Write, FileShare.Read))
            {
                stream.WriteByte(0);
            }
            Task second = viewModel.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase,
                secondPath, TestContext.Current.CancellationToken);
            List<OutputLayoutPublication> completions = [];
            viewModel.Replace.OutputLayout.PropertyChanged += (_, _) =>
            {
                completions.Add(viewModel.Replace.OutputLayout.Current);
            };
            reader.Release.SetResult();

            await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

            FirmwareSlotViewModel reference = viewModel.Replace.ReplaceBaseSlot;
            Assert.Equal(secondPath, reference.FilePath);
            Assert.Null(reference.CurrentInspectionProjection);
            Assert.Equal(viewModel.Text.FirmwareInspectionFailedTitle, reference.InputInspectionStatus);
            Assert.False(reference.IsInputInspectionPending);
            OutputLayoutPublication completed = Assert.Single(completions);
            OutputLayoutPanelModel panel = Assert.IsType<OutputLayoutPanelModel>(completed.Panel);
            Assert.Equal(1, panel.ErrorCount);
            Assert.Equal(0, panel.WarningCount);
            OutputLayoutNotice notice = Assert.IsType<OutputLayoutNotice>(panel.Notice);
            Assert.Equal(OutputLayoutNoticeKind.Blocked, notice.Kind);
            Assert.Equal(Assert.Single(completed.Rows).Detail, notice.Reason);
            Assert.Contains(viewModel.Text.FirmwareInspectionFailedTitle, notice.Reason, StringComparison.Ordinal);
            Assert.DoesNotContain(viewModel.Text.FirmwareInspectionStaleFileStatus, notice.Reason, StringComparison.Ordinal);
            Assert.False(viewModel.Replace.CanBuildReplace);
        }
        finally
        {
            _ = reader.Release.TrySetResult();
            await first.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        }
    }

    /// <summary>Holds the first completed read so a real selection can supersede its immutable result.</summary>
    private sealed class HeldReplaceInspection(IFirmwareInspection inner) : IFirmwareInspection
    {
        private int _reads;

        internal TaskCompletionSource ReadCompleted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Returns real inspection results after the test releases the first read.</summary>
        public async ValueTask<FirmwareInspectionBatchResult> InspectFirmwareBatchAsync(
            string icId, IReadOnlyList<FirmwareInspectionSnapshotInput> inputs,
            CancellationToken cancellationToken, IProgress<AuthoringInspectionProgress>? progress = null)
        {
            FirmwareInspectionBatchResult result = await inner.InspectFirmwareBatchAsync(icId, inputs, cancellationToken, progress);
            if (Interlocked.Increment(ref _reads) == 1)
            {
                ReadCompleted.SetResult();
                // Deliberately finish the obsolete read after cancellation to exercise the publication guard.
                await Release.Task;
            }
            return result;
        }

        /// <summary>Reuses the real display projector.</summary>
        public CtrlRamInspectionDisplay ProjectCtrlRamInspectionDisplay(
            string icId, string numberToken, FirmwareConfigMetadataSnapshot? baseFirmware)
        {
            return inner.ProjectCtrlRamInspectionDisplay(icId, numberToken, baseFirmware);
        }
    }
}
