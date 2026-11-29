// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Text.Json;
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>One unreadable Merge source cannot replace its readable batch peers with collateral errors.</summary>
public sealed class UnreadableInputBatchTests
{
    private static readonly string[] AbInputIds = ["dp-ab-input", "tp-a-input", "tp-b-input"];

    /// <summary>Merge adopts readable and unreadable typed results as one failed batch.</summary>
    [AvaloniaTheory]
    [InlineData(ExperienceIds.StandardMerge)]
    [InlineData(ExperienceIds.AbMerge)]
    public async Task LockedInputPreservesReadablePeersAndBlocksBuild(string mode)
    {
        using var workspace = TempWorkspace.Create("unreadable-input-batch");
        MainWindowViewModel shell = await PresentationTestHost.CreateConfiguredFormatViewModelAsync(workspace);
        (FirmwareSlotViewModel readable, FirmwareSlotViewModel locked) = await LoadAsync(shell, workspace, mode);
        AssertHealthy(readable);
        AssertHealthy(locked);
        using var fileLock = new FileStream(locked.FilePath!, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        await shell.WorkflowSession.SetSlotFileAsync(locked.SlotId, locked.FilePath!, TestContext.Current.CancellationToken);

        AssertFailedBatch(shell, readable, locked);
    }

    /// <summary>A language switch also translates the card and the output layout line of the locked input.</summary>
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
        Assert.Equal($"無法讀取 {locked.Title}。", Assert.Single(shell.Merge.OutputLayout.Current.Panel!.InputErrors));

        shell.SelectedLanguage = "English";

        Assert.Equal($"{locked.Title} can't be read.", Assert.Single(shell.Merge.OutputLayout.Current.Panel!.InputErrors));
    }

    /// <summary>Retry acquires a fresh complete batch after an adopted unreadable result consumed the old leases.</summary>
    [AvaloniaTheory]
    [InlineData(ExperienceIds.StandardMerge)]
    [InlineData(ExperienceIds.AbMerge)]
    public async Task RetryAfterUnlockRestoresHealthyCards(string mode)
    {
        using var workspace = TempWorkspace.Create("unreadable-input-batch-retry");
        MainWindowViewModel shell = await PresentationTestHost.CreateConfiguredFormatViewModelAsync(workspace);
        (FirmwareSlotViewModel readable, FirmwareSlotViewModel locked) = await LoadAsync(shell, workspace, mode);
        using (var fileLock = new FileStream(locked.FilePath!, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            await shell.WorkflowSession.SetSlotFileAsync(locked.SlotId, locked.FilePath!, TestContext.Current.CancellationToken);
            AssertFailedBatch(shell, readable, locked);
        }

        await shell.Merge.Inspection.Loading.RetryCommand!.ExecuteAsync(null);

        Assert.Equal(WorkflowInspectionAttemptState.Succeeded, shell.Merge.Inspection.State);
        Assert.False(shell.Merge.Inspection.Loading.CanRetry);
        Assert.True(shell.Merge.Inspection.Loading.ShowsDetail);
        AssertHealthy(readable);
        AssertHealthy(locked);
        _ = Assert.NotNull(locked.CurrentInspectionProjection!.InputSlotStatus!.FileStamp);
        OutputLayoutPublication layout = shell.Merge.OutputLayout.Current;
        Assert.Null(layout.Panel!.Notice);
        Assert.Equal(0, layout.Panel.ErrorCount);
        Assert.NotEmpty(layout.CoverageSegments);
    }

    private static void AssertHealthy(FirmwareSlotViewModel slot)
    {
        Assert.True(slot.SemanticState is FirmwareSlotSemanticState.Verified or FirmwareSlotSemanticState.Warning);
        Assert.False(slot.IsInputUnread);
        Assert.False(slot.BlocksBuild);
    }

    private static void AssertFailedBatch(MainWindowViewModel shell, FirmwareSlotViewModel readable, FirmwareSlotViewModel locked)
    {
        AssertHealthy(readable);
        Assert.Equal(FirmwareSlotSemanticState.Error, locked.SemanticState);
        Assert.True(locked.BlocksBuild);
        Assert.Empty(locked.FirmwareFacts);
        AuthoringInputSlotStatus status = Assert.IsType<AuthoringInputSlotStatus>(locked.CurrentInspectionProjection?.InputSlotStatus);
        Assert.Equal(AuthoringSlotLifecycle.Error, status.InspectionLifecycle);
        Assert.Equal(InputArtifactInspectionIssueCodes.SourceUnreadable, status.InspectionIssueCode);
        Assert.Null(status.FileStamp);
        Assert.Null(status.AcceptedBytes);
        Assert.Equal(WorkflowInspectionAttemptState.Failed, shell.Merge.Inspection.State);
        Assert.True(shell.Merge.Inspection.Loading.CanRetry);
        Assert.Equal(shell.Text.GetFirmwareInspectionFailureDetail("input.artifact.read-failed"), shell.Merge.Inspection.Loading.Detail);
        // The locked card shows the reason, so the floating panel keeps its copy as a tooltip only.
        Assert.False(shell.Merge.Inspection.Loading.ShowsDetail);
        Assert.Equal(shell.Merge.Inspection.Loading.Detail, shell.Merge.Inspection.Loading.HiddenDetail);
        Assert.False(shell.Merge.CanBuildMerge);
        OutputLayoutPanelModel panel = shell.Merge.OutputLayout.Current.Panel!;
        Assert.Equal(1, panel.ErrorCount);
        Assert.Equal($"{locked.Title} can't be read.", Assert.Single(panel.InputErrors));
        Assert.Equal(locked.IssueCard!.Summary, locked.SemanticStateText);
    }

    private static async Task<(FirmwareSlotViewModel Readable, FirmwareSlotViewModel Locked)> LoadAsync(
        MainWindowViewModel shell, TempWorkspace workspace, string mode)
    {
        shell.WorkflowSession.SelectedIc = "NT51929";
        shell.WorkflowSession.SelectedNumber = IcNumberSelectionTokens.SingleChip;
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
        JsonElement inputs = golden.CaseByIc("51929").GetProperty("inputs");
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
}
