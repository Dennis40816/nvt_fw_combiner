// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Text.Json;
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>One unreadable source cannot replace its readable batch peers with collateral errors.</summary>
public sealed class UnreadableInputBatchTests
{
    private static readonly string[] AbInputIds = ["dp-ab-input", "tp-a-input", "tp-b-input"];

    /// <summary>Readable and unreadable typed results are adopted as one failed batch.</summary>
    [AvaloniaTheory]
    [InlineData(ExperienceIds.StandardMerge)]
    [InlineData(ExperienceIds.AbMerge)]
    [InlineData(ExperienceIds.CtrlRamReplace)]
    public async Task LockedInputPreservesReadablePeersAndBlocksBuild(string mode)
    {
        using var workspace = TempWorkspace.Create("unreadable-input-batch");
        MainWindowViewModel shell = await PresentationTestHost.CreateConfiguredFormatViewModelAsync(workspace);
        (FirmwareSlotViewModel readable, FirmwareSlotViewModel locked) = await LoadAsync(shell, workspace, mode);
        AssertHealthy(readable);
        AssertHealthy(locked);
        using var fileLock = new FileStream(locked.FilePath!, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        await shell.WorkflowSession.SetSlotFileAsync(locked.SlotId, locked.FilePath!, TestContext.Current.CancellationToken);

        AssertFailedBatch(shell, readable, locked, mode);
    }

    /// <summary>A language switch also translates the locked input text; Issues lists it, so the layout only counts it.</summary>
    [AvaloniaTheory]
    [InlineData(ExperienceIds.StandardMerge)]
    [InlineData(ExperienceIds.AbMerge)]
    public async Task LanguageSwitchTranslatesLockedInput(string mode)
    {
        using var workspace = TempWorkspace.Create("unreadable-input-batch-language");
        MainWindowViewModel shell = await PresentationTestHost.CreateConfiguredFormatViewModelAsync(workspace);
        (_, FirmwareSlotViewModel locked) = await LoadAsync(shell, workspace, mode);
        using var fileLock = new FileStream(locked.FilePath!, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        await shell.WorkflowSession.SetSlotFileAsync(locked.SlotId, locked.FilePath!, TestContext.Current.CancellationToken);

        shell.SelectedLanguage = "Traditional Chinese";

        Assert.Equal(ShellTextResources.For(ShellLanguage.ChineseTraditional).FirmwareSlotErrorLabel, locked.SemanticStateLabel);
        Assert.Equal($"無法讀取 {locked.Title}。", locked.OutputLayoutErrorText);
        Assert.Equal(ShellLanguage.ChineseTraditional, shell.Merge.OutputLayout.Current.Panel!.Text.Language);
        Assert.Equal(1, shell.Merge.OutputLayout.Current.Panel.BlockingInputIssueCount);

        shell.SelectedLanguage = "English";

        Assert.Equal($"{locked.Title} can't be read.", locked.OutputLayoutErrorText);
        Assert.Equal(ShellLanguage.English, shell.Merge.OutputLayout.Current.Panel!.Text.Language);
        Assert.Empty(shell.Merge.OutputLayout.Current.Panel.InputErrors);
    }

    /// <summary>Retry acquires a fresh complete batch after an adopted unreadable result consumed the old leases.</summary>
    [AvaloniaTheory]
    [InlineData(ExperienceIds.StandardMerge)]
    [InlineData(ExperienceIds.AbMerge)]
    [InlineData(ExperienceIds.CtrlRamReplace)]
    public async Task RetryAfterUnlockRestoresHealthyCards(string mode)
    {
        using var workspace = TempWorkspace.Create("unreadable-input-batch-retry");
        MainWindowViewModel shell = await PresentationTestHost.CreateConfiguredFormatViewModelAsync(workspace);
        (FirmwareSlotViewModel readable, FirmwareSlotViewModel locked) = await LoadAsync(shell, workspace, mode);
        string lockedPath = locked.FilePath!;
        string? failedCompilation = null;
        using (var fileLock = new FileStream(locked.FilePath!, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            await shell.WorkflowSession.SetSlotFileAsync(locked.SlotId, locked.FilePath!, TestContext.Current.CancellationToken);
            AssertFailedBatch(shell, readable, locked, mode);
            if (mode == ExperienceIds.CtrlRamReplace)
            {
                ResolvedCapability capability = Assert.IsType<ResolvedCapability>(
                    Assert.Single(CtrlRamSlot(shell, locked.SlotId).CurrentInspectionProjection!.InputSlotCatalog!.Routes).ExactCapability);
                Assert.Equal(CompiledCompositionEligibility.InputInspectionOnly, capability.CompiledComposition.Eligibility);
                failedCompilation = capability.CompiledComposition.CompilationFingerprint;
            }
        }

        WorkflowInspectionLifecycle inspection = mode == ExperienceIds.CtrlRamReplace ? shell.Replace.Inspection : shell.Merge.Inspection;
        if (mode == ExperienceIds.CtrlRamReplace)
        {
            File.WriteAllBytes(lockedPath, [0xA5, 0x5A]);
        }
        await inspection.Loading.RetryCommand!.ExecuteAsync(null);

        Assert.Equal(WorkflowInspectionAttemptState.Succeeded, inspection.State);
        Assert.False(inspection.Loading.CanRetry);
        Assert.True(inspection.Loading.ShowsDetail);
        if (mode == ExperienceIds.CtrlRamReplace)
        {
            readable = CtrlRamSlot(shell, readable.SlotId);
            locked = CtrlRamSlot(shell, locked.SlotId);
            ResolvedCapability capability = Assert.IsType<ResolvedCapability>(
                Assert.Single(locked.CurrentInspectionProjection!.InputSlotCatalog!.Routes).ExactCapability);
            Assert.True(capability.ExecutionAdmitted);
            Assert.NotEqual(failedCompilation, capability.CompiledComposition.CompilationFingerprint);
            Assert.Equal(2, capability.CompiledComposition.Plan.AddressSpaces.Single(space => space.AddressSpaceId == locked.AddressSpaceId).Length);
            Assert.Equal(2, locked.CurrentInspectionProjection.InputSlotStatus!.AcceptedBytes!.Value.Length);
            Assert.True(shell.Replace.CanBuildReplace);
            Assert.True(shell.Replace.PreviewReplaceCommand.CanExecute(null));
            Assert.Contains(shell.Replace.OutputLayout.Current.Panel!.Layout!.AfterSegments, segment => segment.IsPrimaryContent);
            Assert.NotEmpty(shell.Replace.ReplaceOutputFileName);
        }
        AssertHealthy(readable);
        AssertHealthy(locked);
        _ = Assert.NotNull(locked.CurrentInspectionProjection!.InputSlotStatus!.FileStamp);
        OutputLayoutPublication layout = mode == ExperienceIds.CtrlRamReplace ? shell.Replace.OutputLayout.Current : shell.Merge.OutputLayout.Current;
        Assert.Null(layout.Panel!.Notice);
        Assert.Equal(0, layout.Panel.ErrorCount);
        Assert.NotEmpty(layout.Panel.Layout!.AfterSegments);
    }

    private static void AssertHealthy(FirmwareSlotViewModel slot)
    {
        Assert.True(slot.SemanticState is FirmwareSlotSemanticState.Verified or FirmwareSlotSemanticState.Warning);
        Assert.False(slot.IsInputUnread);
        Assert.False(slot.BlocksBuild);
    }

    private static void AssertFailedBatch(MainWindowViewModel shell, FirmwareSlotViewModel readable, FirmwareSlotViewModel locked,
        string mode)
    {
        bool ctrlRam = mode == ExperienceIds.CtrlRamReplace;
        if (ctrlRam)
        {
            readable = CtrlRamSlot(shell, readable.SlotId);
            locked = CtrlRamSlot(shell, locked.SlotId);
            AssertHealthy(CtrlRamSlot(shell, "replace-ctrlram-normal"));
        }
        AssertHealthy(readable);
        Assert.Equal(FirmwareSlotSemanticState.Error, locked.SemanticState);
        Assert.True(locked.BlocksBuild);
        Assert.Empty(locked.FirmwareFacts);
        AuthoringInputSlotStatus status = Assert.IsType<AuthoringInputSlotStatus>(locked.CurrentInspectionProjection?.InputSlotStatus);
        Assert.Equal(AuthoringSlotLifecycle.Error, status.InspectionLifecycle);
        Assert.Equal(InputArtifactInspectionIssueCodes.SourceUnreadable, status.InspectionIssueCode);
        Assert.Null(status.FileStamp);
        Assert.True(status.AcceptedBytes is null);
        WorkflowInspectionLifecycle inspection = ctrlRam ? shell.Replace.Inspection : shell.Merge.Inspection;
        Assert.Equal(WorkflowInspectionAttemptState.Failed, inspection.State);
        Assert.True(inspection.Loading.CanRetry);
        Assert.Equal(shell.Text.FileFact(Path.GetFileName(locked.FilePath)) + Environment.NewLine + shell.Text.Get("FirmwareInspectionFailureDetail"),
            inspection.Loading.Detail);
        // The locked card shows the reason, so the floating panel keeps the code on hover.
        Assert.False(inspection.Loading.ShowsDetail);
        Assert.Equal("input.artifact.read-failed", inspection.Loading.HiddenDetail);
        if (ctrlRam)
        {
            Assert.False(shell.Replace.CanBuildReplace);
            Assert.False(shell.Replace.PreviewReplaceCommand.CanExecute(null));
            AssertLayoutWithdrawn(shell, blockingInputIssueCount: 1);
            Assert.Empty(shell.Replace.OutputLayout.Current.Panel!.NodeRoots);
            Assert.Empty(shell.Replace.OutputLayout.Current.Panel.StartAddress);
            Assert.Empty(shell.Replace.OutputLayout.Current.Panel.EndAddress);
            Assert.Empty(shell.Replace.OutputLayout.Current.Panel!.Nodes);
            Assert.False(shell.Replace.HasCtrlRamBankView);
            Assert.Equal("nt51929-ctrlram-replace.bin", shell.Replace.ReplaceOutputFileName);
            return;
        }
        Assert.False(shell.Merge.CanBuildMerge);
        OutputLayoutPanelModel panel = shell.Merge.OutputLayout.Current.Panel!;
        Assert.Equal(1, panel.ErrorCount);
        // Issues lists the unreadable input, so the layout counts it once and leaves out its line.
        Assert.True(locked.IsIssueListed);
        Assert.Equal(1, panel.BlockingInputIssueCount);
        Assert.Empty(panel.InputErrors);
        Assert.Equal($"{locked.Title} can't be read.", locked.OutputLayoutErrorText);
        Assert.Equal(locked.IssueCard!.VisibleText, locked.SemanticStateText);
    }

    private static async Task<(FirmwareSlotViewModel Readable, FirmwareSlotViewModel Locked)> LoadAsync(
        MainWindowViewModel shell, TempWorkspace workspace, string mode)
    {
        shell.WorkflowSession.SelectedIc = "NT51929";
        shell.WorkflowSession.SelectedNumber = IcNumberSelectionTokens.SingleChip;
        if (mode == ExperienceIds.CtrlRamReplace)
        {
            shell.ShowReplaceCommand.Execute(null);
            shell.Replace.SelectedReplaceMode = mode;
            string reference = CanonicalGoldenTestData.ArtifactPath("standard-merge", "NT51929", "expected-output", caseId: "nt51929-gen-flash");
            await SelectAsync(CompositionSlotIds.ReplaceBase, workspace.Write("base.bin", File.ReadAllBytes(reference)));
            await SelectAsync("replace-ctrlram-nf", workspace.Write("nf.bin", [0xA5]));
            await SelectAsync("replace-ctrlram-normal", workspace.Write("normal.bin", [0x5A]));
            Assert.True(shell.Replace.CanBuildReplace);
            Assert.True(shell.Replace.PreviewReplaceCommand.CanExecute(null));
            Assert.NotEmpty(shell.Replace.OutputLayout.Current.Panel!.Layout!.AfterSegments);
            return (shell.Replace.ReplaceBaseSlot, CtrlRamSlot(shell, "replace-ctrlram-nf"));
        }
        shell.ShowMergeCommand.Execute(null);
        shell.Merge.SelectedMergeMode = mode;
        if (mode == ExperienceIds.AbMerge)
        {
            JsonElement fixture = CanonicalGoldenTestData.LoadDirectCase("ab-merge", "nt51929-ab-t05-d06");
            foreach (string id in AbInputIds)
            {
                string path = CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(fixture, id));
                await SelectAsync(id, id == "tp-b-input" ? workspace.Write("locked.bin", File.ReadAllBytes(path)) : path);
            }
            return (Assert.Single(shell.Merge.MergeSlots, static slot => slot.SlotId == "tp-a-input"),
                Assert.Single(shell.Merge.MergeSlots, static slot => slot.SlotId == "tp-b-input"));
        }

        using var golden = StandardMergeGoldenManifest.Load();
        JsonElement inputs = golden.CaseByIc("51929", "nt51929-gen-flash").GetProperty("inputs");
        foreach (FirmwareSlotViewModel slot in shell.Merge.MergeSlots.ToArray())
        {
            if (inputs.TryGetProperty(slot.AddressSpaceId!, out JsonElement input))
            {
                string path = golden.ManifestPath(input);
                await SelectAsync(slot.SlotId, slot.SlotId == CompositionSlotIds.MergeTp
                    ? workspace.Write("locked.bin", File.ReadAllBytes(path)) : path);
            }
        }
        return (Assert.Single(shell.Merge.MergeSlots, static slot => slot.SlotId == CompositionSlotIds.MergeDp),
            Assert.Single(shell.Merge.MergeSlots, static slot => slot.SlotId == CompositionSlotIds.MergeTp));

        Task SelectAsync(string id, string path)
        {
            return shell.WorkflowSession.SetSlotFileAsync(id, path, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>An unreadable Base has no typed batch to adopt; its failure keeps details and withdraws all layout.</summary>
    [AvaloniaFact]
    public async Task CtrlRamLockedBaseRejectsBatchAndRetryRestoresLayout()
    {
        using var workspace = TempWorkspace.Create("ctrlram-unreadable-base");
        MainWindowViewModel shell = await PresentationTestHost.CreateConfiguredFormatViewModelAsync(workspace);
        _ = await LoadAsync(shell, workspace, ExperienceIds.CtrlRamReplace);
        FirmwareSlotViewModel reference = shell.Replace.ReplaceBaseSlot;
        using (var fileLock = new FileStream(reference.FilePath!, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            await shell.WorkflowSession.SetSlotFileAsync(reference.SlotId, reference.FilePath!, TestContext.Current.CancellationToken);

            Assert.Equal(WorkflowInspectionAttemptState.Failed, shell.Replace.Inspection.State);
            Assert.True(shell.Replace.Inspection.Loading.CanRetry);
            Assert.True(shell.Replace.Inspection.Loading.ShowsDetail);
            Assert.Equal(shell.Text.FileFact(Path.GetFileName(reference.FilePath)) + Environment.NewLine + shell.Text.Get("FirmwareInspectionFailureDetail"),
                shell.Replace.Inspection.Loading.Detail);
            Assert.Null(reference.CurrentInspectionProjection);
            Assert.False(shell.Replace.CanBuildReplace);
            Assert.False(shell.Replace.PreviewReplaceCommand.CanExecute(null));
            AssertLayoutWithdrawn(shell, blockingInputIssueCount: 0);
            Assert.Equal("nt51929-ctrlram-replace.bin", shell.Replace.ReplaceOutputFileName);
        }

        await shell.Replace.Inspection.Loading.RetryCommand!.ExecuteAsync(null);

        Assert.Equal(WorkflowInspectionAttemptState.Succeeded, shell.Replace.Inspection.State);
        Assert.All(shell.Replace.ReplaceSlots.Where(static slot => slot.HasFile), AssertHealthy);
        Assert.True(shell.Replace.CanBuildReplace);
        Assert.True(shell.Replace.PreviewReplaceCommand.CanExecute(null));
        Assert.Null(shell.Replace.OutputLayout.Current.Panel!.Notice);
        Assert.NotEmpty(shell.Replace.OutputLayout.Current.Panel!.Layout!.AfterSegments);
    }

    /// <summary>A readable rejection keeps its typed reason on the card and hides the duplicate floating detail.</summary>
    [AvaloniaFact]
    public async Task CtrlRamRejectedExtensionHidesDuplicateFloatingDetail()
    {
        using var workspace = TempWorkspace.Create("ctrlram-rejected-extension-panel");
        MainWindowViewModel shell = await PresentationTestHost.CreateConfiguredFormatViewModelAsync(workspace);
        _ = await LoadAsync(shell, workspace, ExperienceIds.CtrlRamReplace);

        await shell.WorkflowSession.SetSlotFileAsync("replace-ctrlram-nf", workspace.Write("nf.txt", [0xA5]), TestContext.Current.CancellationToken);

        FirmwareSlotViewModel rejected = CtrlRamSlot(shell, "replace-ctrlram-nf");
        Assert.Equal(InputArtifactInspectionIssueCodes.ExtensionNotAccepted, rejected.CurrentInspectionProjection!.InputSlotStatus!.InspectionIssueCode);
        Assert.True(rejected.IsSemanticStateError);
        Assert.False(rejected.IsInputUnread);
        Assert.Equal(WorkflowInspectionAttemptState.Failed, shell.Replace.Inspection.State);
        Assert.False(shell.Replace.Inspection.Loading.ShowsDetail);
        Assert.Equal(InputArtifactInspectionIssueCodes.ExtensionNotAccepted, shell.Replace.Inspection.Loading.HiddenDetail);
        Assert.Equal(shell.Text.FileFact("nf.txt") + Environment.NewLine + shell.Text.Get("FirmwareInspectionFailureDetail"),
            shell.Replace.Inspection.Loading.Detail);
        OutputLayoutPanelModel panel = Assert.IsType<OutputLayoutPanelModel>(shell.Replace.OutputLayout.Current.Panel);
        Assert.NotEqual(OutputLayoutNoticeKind.Unavailable, panel.Notice?.Kind);
        Assert.True(panel.Context.Pending is not null || panel.Layout?.AfterSegments.Count > 0);
    }

    private static FirmwareSlotViewModel CtrlRamSlot(MainWindowViewModel shell, string slotId)
    {
        return Assert.Single(shell.Replace.ReplaceSlots, slot => slot.SlotId == slotId);
    }

    private static void AssertLayoutWithdrawn(MainWindowViewModel shell, int blockingInputIssueCount)
    {
        OutputLayoutPublication layout = shell.Replace.OutputLayout.Current;
        OutputLayoutPanelModel panel = Assert.IsType<OutputLayoutPanelModel>(layout.Panel);
        Assert.Equal(blockingInputIssueCount, panel.BlockingInputIssueCount);
        Assert.Equal(1, panel.ErrorCount);
        if (blockingInputIssueCount > 0)
        {
            Assert.Equal(blockingInputIssueCount, shell.Replace.Issues.Projection.Model!.ErrorCount);
            Assert.Null(panel.Notice);
        }
        else
        {
            Assert.Null(shell.Replace.Issues.Projection.Model);
            Assert.Equal(OutputLayoutNoticeKind.Unavailable, panel.Notice!.Kind);
        }
        Assert.Empty(panel.Nodes);
        Assert.Null(panel.Layout);
        Assert.Null(panel.Context.Pending);
    }
}
