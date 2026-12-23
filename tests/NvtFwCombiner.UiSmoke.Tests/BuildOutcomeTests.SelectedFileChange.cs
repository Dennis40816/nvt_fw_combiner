using System.ComponentModel;
using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class BuildOutcomeTests
{
    /// <summary>Changes before or during confirmation clear only the affected selection and keep the previous report.</summary>
    [Theory]
    [InlineData("before-open", false)]
    [InlineData("loose", false)]
    [InlineData("bundle", false)]
    [InlineData("before-open", true)]
    public async Task ChangedStandardInputClearsOnlyAffectedSlotAndShowsLocalizedToast(
        string entry, bool traditionalChinese)
    {
        ShellLanguage language = traditionalChinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English;
        using var workspace = TempWorkspace.Create("r43-standard-change");
        MainWindowViewModel shell = await CreateSelectedFileStandardMergeAsync(workspace, language);
        FirmwareSlotViewModel dp = shell.Merge.MergeDpSlot;
        FirmwareSlotViewModel tp = shell.Merge.MergeTpSlot;
        string dpPath = Assert.IsType<string>(dp.FilePath);
        string tpPath = Assert.IsType<string>(tp.FilePath);
        long? tpLength = tp.InspectedFileLength;
        string oldJson = ReportJsonSamples.Succeeded(runId: "before-input-change");
        shell.Reports.LoadReportJson(oldJson, "previous.json");
        ReportReviewViewModel oldReport = shell.Reports.LoadedReport;
        ReportHistoryEntryViewModel[] oldHistory = [.. shell.Reports.ReportHistoryEntries];
        string oldName = shell.Merge.MergeOutputFileName;
        if (entry == "before-open")
        {
            ChangeSelectedFileBytes(dpPath);
        }
        await shell.Merge.RequestBuildOutputDeliveryAsync();
        Assert.True(shell.OutputDelivery.IsOpen);
        if (entry == "bundle")
        {
            shell.OutputDelivery.SetBundleEnabled(true);
            shell.OutputDelivery.SetParentDirectory(workspace.Root);
            shell.OutputDelivery.SetBundleFolderName("refused-bundle");
            Assert.True(shell.OutputDelivery.IsBundleDestinationValid, shell.OutputDelivery.ValidationMessage);
        }
        if (entry != "before-open")
        {
            ChangeSelectedFileBytes(dpPath);
        }
        string output = workspace.PathFor("refused.bin");

        if (entry == "bundle")
        {
            await shell.OutputDelivery.ConfirmBundleAsync();
        }
        else
        {
            await shell.ConfirmLooseBuildAsync(output);
        }

        Assert.False(dp.HasFile);
        Assert.Null(dp.CurrentInspectionProjection);
        Assert.False(dp.HasInputInspectionStatus);
        Assert.Empty(dp.FirmwareFacts);
        Assert.Equal(tpPath, tp.FilePath);
        Assert.Equal(tpLength, tp.InspectedFileLength);
        Assert.False(tp.IsInputInspectionPending);
        Assert.False(shell.Merge.CanBuildMerge);
        Assert.NotEqual(oldName, shell.Merge.MergeOutputFileName);
        Assert.True(shell.Reports.HasReportToast);
        Assert.Equal(language == ShellLanguage.English ? "Input files changed" : "輸入檔案已變更",
            shell.Reports.ShellToastTitle);
        Assert.Equal(language == ShellLanguage.English
            ? $"Select these files again: {Path.GetFileName(dpPath)}"
            : $"請重新選取這些檔案：{Path.GetFileName(dpPath)}", shell.Reports.ReportToastText);
        AssertSelectedFileBuildBlocked(shell, output);
        Assert.Equal("input.artifact.content-snapshot-mismatch: Artifact binding 'dp-input' no longer matches " +
            "its accepted length and SHA-256; the run was not started.", shell.RunSession.LastRunResult.Detail);
        Assert.False(Directory.Exists(workspace.PathFor("refused-bundle")));
        Assert.Same(oldReport, shell.Reports.LoadedReport);
        Assert.Equal(oldJson, shell.Reports.LoadedReportJson);
        Assert.Equal(oldHistory, shell.Reports.ReportHistoryEntries);
    }

    /// <summary>Missing Base and dynamically declared CtrlRAM bindings use the same clear reaction.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeletedCtrlRamInputClearsOnlyItsBinding(bool deleteBase)
    {
        using var golden = StandardMergeGoldenManifest.Load();
        using var workspace = TempWorkspace.Create("r43-replace-delete");
        byte[] baseBytes = golden.ReadExpectedOutput(golden.CaseByIc("51926", "nt51926-gen-flash"));
        MainWindowViewModel shell = CreateCtrlRamVersionReadyViewModel(baseBytes, workspace);
        FirmwareSlotViewModel replacement = shell.Replace.ReplaceSlots.Single(slot =>
            slot.Title.Contains("VN CtrlRAM", StringComparison.Ordinal));
        FirmwareSlotViewModel affected = deleteBase ? shell.Replace.ReplaceBaseSlot : replacement;
        FirmwareSlotViewModel retained = deleteBase ? replacement : shell.Replace.ReplaceBaseSlot;
        string path = Assert.IsType<string>(affected.FilePath);
        string retainedPath = Assert.IsType<string>(retained.FilePath);
        File.Delete(path);
        string output = workspace.PathFor("refused.bin");

        Assert.True(await shell.Replace.RequestCtrlRamBuildSettingsAsync());
        await shell.ConfirmLooseBuildAsync(output);

        Assert.False(affected.HasFile);
        Assert.Null(affected.CurrentInspectionProjection);
        Assert.Equal(retainedPath, retained.FilePath);
        Assert.Contains(shell.Replace.ReplaceSlots, slot => slot.SlotId == retained.SlotId && slot.FilePath == retainedPath);
        Assert.False(shell.Replace.CanBuildReplace);
        Assert.Equal($"Select these files again: {Path.GetFileName(path)}", shell.Reports.ReportToastText);
        Assert.Contains(CompositionPlanningIssueCodes.InputArtifactReadFailed, shell.RunSession.LastRunResult.Detail,
            StringComparison.Ordinal);
        AssertSelectedFileBuildBlocked(shell, output);
    }

    /// <summary>Two changed AB bindings are cleared together, with one toast and their peer retained.</summary>
    [Fact]
    public async Task TwoChangedAbInputsProduceOneToastAndRetainUnchangedInput()
    {
        using var workspace = TempWorkspace.Create("r43-ab-two-changes");
        MainWindowViewModel shell = await PresentationTestHost.CreateConfiguredFormatViewModelAsync(workspace);
        shell.ShowMergeCommand.Execute(null);
        shell.WorkflowSession.SelectedIc = "NT51929";
        shell.Merge.SelectedMergeMode = ExperienceIds.AbMerge;
        foreach (string addressSpaceId in new[]
                 {
                     CompositionAddressSpaceIds.DpAbInput,
                     CompositionAddressSpaceIds.TpAInput,
                     CompositionAddressSpaceIds.TpBInput,
                 })
        {
            string source = CanonicalGoldenTestData.ArtifactPath("ab-merge", "51929", addressSpaceId, "t05-d06");
            string copy = workspace.PathFor($"selected-{addressSpaceId}.bin");
            File.Copy(source, copy);
            await shell.WorkflowSession.SetSlotFileAsync(addressSpaceId, copy, TestContext.Current.CancellationToken);
        }
        Assert.True(shell.Merge.CanBuildMerge);
        FirmwareSlotViewModel dp = shell.Merge.AbMergeSlotsByAddressSpace[CompositionAddressSpaceIds.DpAbInput];
        FirmwareSlotViewModel a = shell.Merge.AbMergeSlotsByAddressSpace[CompositionAddressSpaceIds.TpAInput];
        FirmwareSlotViewModel b = shell.Merge.AbMergeSlotsByAddressSpace[CompositionAddressSpaceIds.TpBInput];
        string aPath = Assert.IsType<string>(a.FilePath);
        string bPath = Assert.IsType<string>(b.FilePath);
        string dpPath = Assert.IsType<string>(dp.FilePath);
        ChangeSelectedFileBytes(aPath);
        ChangeSelectedFileBytes(bPath);
        int toasts = 0;
        void OnToast(object? sender, PropertyChangedEventArgs args)
        {
            if (args.PropertyName == nameof(ReportPresentationViewModel.ShellToastTitle))
            {
                toasts++;
            }
        }
        shell.Reports.PropertyChanged += OnToast;
        string output = workspace.PathFor("refused.bin");
        try
        {
            await shell.Merge.RequestBuildOutputDeliveryAsync();
            await shell.ConfirmLooseBuildAsync(output);
        }
        finally
        {
            shell.Reports.PropertyChanged -= OnToast;
        }

        Assert.False(a.HasFile);
        Assert.False(b.HasFile);
        Assert.Null(a.CurrentInspectionProjection);
        Assert.Null(b.CurrentInspectionProjection);
        Assert.Equal(dpPath, dp.FilePath);
        Assert.Equal(1, toasts);
        Assert.Equal($"Select these files again: {Path.GetFileName(aPath)}, {Path.GetFileName(bPath)}",
            shell.Reports.ReportToastText);
        Assert.False(shell.Merge.CanBuildMerge);
        AssertSelectedFileBuildBlocked(shell, output);
    }

    /// <summary>A changed shared TP file clears both linked bindings and names the file once.</summary>
    [Fact]
    public async Task ChangedSharedAbTpFileClearsBothLinkedSlots()
    {
        using var workspace = TempWorkspace.Create("r43-ab-same-tp");
        MainWindowViewModel shell = await PresentationTestHost.CreateConfiguredFormatViewModelAsync(workspace);
        shell.ShowMergeCommand.Execute(null);
        shell.WorkflowSession.SelectedIc = "NT51929";
        shell.Merge.SelectedMergeMode = ExperienceIds.AbMerge;
        await shell.Merge.ToggleAbSameTpCommand.ExecuteAsync(null);
        foreach (string addressSpaceId in new[]
                 {
                     CompositionAddressSpaceIds.DpAbInput,
                     CompositionAddressSpaceIds.TpAInput,
                 })
        {
            string source = CanonicalGoldenTestData.ArtifactPath("ab-merge", "51929", addressSpaceId, "t05-d06");
            string copy = workspace.PathFor($"selected-{addressSpaceId}.bin");
            File.Copy(source, copy);
            await shell.WorkflowSession.SetSlotFileAsync(addressSpaceId, copy, TestContext.Current.CancellationToken);
        }
        FirmwareSlotViewModel dp = shell.Merge.AbMergeSlotsByAddressSpace[CompositionAddressSpaceIds.DpAbInput];
        FirmwareSlotViewModel a = shell.Merge.AbMergeSlotsByAddressSpace[CompositionAddressSpaceIds.TpAInput];
        FirmwareSlotViewModel b = shell.Merge.AbMergeSlotsByAddressSpace[CompositionAddressSpaceIds.TpBInput];
        string shared = Assert.IsType<string>(a.FilePath);
        Assert.Equal(shared, b.FilePath);
        string dpPath = Assert.IsType<string>(dp.FilePath);
        Assert.True(shell.Merge.CanBuildMerge);
        ChangeSelectedFileBytes(shared);
        string output = workspace.PathFor("refused.bin");

        await shell.Merge.RequestBuildOutputDeliveryAsync();
        await shell.ConfirmLooseBuildAsync(output);

        Assert.False(a.HasFile);
        Assert.False(b.HasFile);
        Assert.True(shell.Merge.UseSameTpForAbMerge);
        Assert.Equal(dpPath, dp.FilePath);
        Assert.Equal($"Select these files again: {Path.GetFileName(shared)}", shell.Reports.ReportToastText);
        AssertSelectedFileBuildBlocked(shell, output);
    }

    /// <summary>Only the two selected-file codes on Build may clear selections or publish a toast.</summary>
    [Theory]
    [InlineData(true, "other.refusal", CompositionAddressSpaceIds.DpInput)]
    [InlineData(true, CompositionRunIssueCodes.InputArtifactContentSnapshotMismatch, "unrelated-binding")]
    [InlineData(false, CompositionRunIssueCodes.InputArtifactContentSnapshotMismatch, CompositionAddressSpaceIds.DpInput)]
    [InlineData(false, CompositionPlanningIssueCodes.InputArtifactReadFailed, CompositionAddressSpaceIds.DpInput)]
    public async Task OtherRefusalOrPreviewKeepsSelectedFiles(bool build, string code, string bindingId)
    {
        using var workspace = TempWorkspace.Create("r43-unrelated-refusal");
        MainWindowViewModel shell = await CreateSelectedFileStandardMergeAsync(workspace);
        string? dp = shell.Merge.MergeDpSlot.FilePath;
        string? tp = shell.Merge.MergeTpSlot.FilePath;
        shell.Reports.DismissReportToastCommand.Execute(null);

        _ = await shell.RunSession.RunCompositionAsync(
            shell.Merge.CaptureRunContext(ExperienceIds.StandardMerge, build), build,
            (_, _) => ValueTask.FromResult<CompositionRunOutcome>(new CompositionRefusal(
                [new CompositionIssue(code, "A path-like message must not select the cleared slot.", bindingId)])),
            (_, _) => throw new InvalidOperationException("A refusal must keep the existing report."));

        Assert.Equal(dp, shell.Merge.MergeDpSlot.FilePath);
        Assert.Equal(tp, shell.Merge.MergeTpSlot.FilePath);
        Assert.False(shell.Reports.HasReportToast);
        Assert.Equal(build ? "Build blocked" : "Preview blocked", shell.RunSession.LastRunResult.Title);
        Assert.Equal("No output", shell.RunSession.LastRunResult.Output);
    }

    /// <summary>A delayed refusal cannot clear a newer selection, including a reselected identical path.</summary>
    [Theory]
    [InlineData("file")]
    [InlineData("same-path")]
    [InlineData("ic")]
    [InlineData("mode")]
    [InlineData("page")]
    [InlineData("mode-roundtrip")]
    public async Task DelayedSelectedFileRefusalPreservesNewerContext(string change)
    {
        using var workspace = TempWorkspace.Create("r43-delayed-refusal");
        MainWindowViewModel shell = await CreateSelectedFileStandardMergeAsync(workspace);
        string path = Assert.IsType<string>(shell.Merge.MergeDpSlot.FilePath);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        shell.Reports.DismissReportToastCommand.Execute(null);
        Task run = shell.RunSession.RunCompositionAsync(
            shell.Merge.CaptureRunContext(ExperienceIds.StandardMerge, build: true), build: true,
            async (_, cancellationToken) =>
            {
                entered.SetResult();
                await release.Task.WaitAsync(cancellationToken);
                return new CompositionRefusal(
                    [new CompositionIssue(CompositionRunIssueCodes.InputArtifactContentSnapshotMismatch,
                        "Delayed refusal.", CompositionAddressSpaceIds.DpInput)]);
            }, (_, _) => throw new InvalidOperationException("No report expected."));
        await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        try
        {
            switch (change)
            {
                case "file":
                    string newer = workspace.PathFor("newer-dp.bin");
                    File.Copy(path, newer);
                    await shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.MergeDp, newer,
                        TestContext.Current.CancellationToken);
                    break;
                case "same-path":
                    await shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.MergeDp, path,
                        TestContext.Current.CancellationToken);
                    break;
                case "ic":
                    shell.WorkflowSession.SelectedIc = "NT51950";
                    break;
                case "mode":
                case "mode-roundtrip":
                    shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
                    if (change == "mode-roundtrip")
                    {
                        shell.Merge.SelectedMergeMode = ExperienceIds.StandardMerge;
                    }
                    break;
                case "page":
                    shell.ShowReplaceCommand.Execute(null);
                    shell.Navigation.ConfirmNavigationAndClearCommand.Execute(null);
                    break;
                default:
                    Assert.Fail(change);
                    break;
            }
            await shell.Merge.Inspection.ActiveTask.WaitAsync(TestContext.Current.CancellationToken);
            string? currentPath = shell.Merge.MergeDpSlot.FilePath;
            bool currentToast = shell.Reports.HasReportToast;
            string currentToastText = shell.Reports.ReportToastText;
            release.SetResult();
            await run;
            Assert.Equal(currentPath, shell.Merge.MergeDpSlot.FilePath);
            Assert.Equal(currentToast, shell.Reports.HasReportToast);
            Assert.Equal(currentToastText, shell.Reports.ReportToastText);
        }
        finally
        {
            _ = release.TrySetResult();
            await run;
        }
    }

    private static async Task<MainWindowViewModel> CreateSelectedFileStandardMergeAsync(
        TempWorkspace workspace, ShellLanguage language = ShellLanguage.English)
    {
        using var golden = StandardMergeGoldenManifest.Load();
        JsonElement goldenCase = golden.CaseByIc("51926", "nt51926-gen-flash");
        MainWindowViewModel shell = await PresentationTestHost.CreateViewModelAsync(
            TestContext.Current.CancellationToken, language);
        shell.ShowMergeCommand.Execute(null);
        shell.WorkflowSession.SelectedIc = "NT51926";
        foreach (JsonProperty input in goldenCase.GetProperty("inputs").EnumerateObject())
        {
            string copy = workspace.PathFor($"selected-{input.Name}.bin");
            File.Copy(golden.ManifestPath(input.Value), copy);
            await shell.WorkflowSession.SetSlotFileAsync(StandardMergeGoldenManifest.SlotIdForAddressSpace(input.Name),
                copy, TestContext.Current.CancellationToken);
        }
        Assert.True(shell.Merge.CanBuildMerge);
        return shell;
    }

    private static void ChangeSelectedFileBytes(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        bytes[^1] ^= 0x01;
        File.WriteAllBytes(path, bytes);
    }

    private static void AssertSelectedFileBuildBlocked(MainWindowViewModel shell, string output)
    {
        Assert.False(shell.RunSession.LastRunResult.Succeeded);
        Assert.Equal("Build blocked", shell.RunSession.LastRunResult.Title);
        Assert.Equal("No output", shell.RunSession.LastRunResult.Output);
        Assert.False(File.Exists(output));
        Assert.False(HasCompletionToast(shell));
        Assert.False(shell.Reports.IsReportModalOpen);
    }
}
