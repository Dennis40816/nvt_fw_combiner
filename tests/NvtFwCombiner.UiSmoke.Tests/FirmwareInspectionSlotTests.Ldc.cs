// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Checks optional AB selection and disclosure without asserting layout.</summary>
public sealed partial class FirmwareInspectionSlotTests
{
    /// <summary>Normal and Dummy keep one optional LDC, same TP, and the same unverified page/report label.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Nt51951OptionalLdcSelectClearAndReportAgree(bool dummy)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ab-ldc-ui");
        PresentationHostServices services = await PresentationTestHost.CreateConfiguredFormatServicesAsync(workspace, "test");
        MainWindowViewModel model = PresentationTestHost.PublishCanonicalCatalog(services,
            ShellViewModelFactory.Create(services, ShellLanguage.ChineseTraditional));
        model.ShowMergeCommand.Execute(null);
        model.WorkflowSession.SelectedIc = "NT51951";
        model.Merge.SelectedMergeMode = ExperienceIds.AbMerge;
        FirmwareSlotViewModel ldcSlot = Assert.Single(model.Merge.MergeSlots, static slot => slot.SlotId == "ldc-input");
        Assert.True(ldcSlot.IsOptional);
        Assert.False(ldcSlot.HasFile);
        Assert.Equal("LDC BIN", ldcSlot.Title);
        if (dummy)
        {
            await model.Merge.ToggleAbDummyDpCommand.ExecuteAsync(null);
            await model.Merge.ConfirmAbDummyDpCommand.ExecuteAsync(null);
        }
        byte[] dp = [.. Enumerable.Repeat((byte)0xFF, 0x100000)];
        byte[] tp = CreateUiAbFormatTpImage(0x84, 2);
        byte[] ldc = [.. Enumerable.Repeat((byte)0xFF, 0x5D000)];
        ldc[0x41000] = 0x62;
        ldc[0x41001] = 0x63;
        string dpPath = workspace.Write("dp.bin", dp);
        string tpPath = workspace.Write("tp.bin", tp);
        string ldcPath = workspace.Write("ldc.bin", ldc);
        await model.Merge.ToggleAbSameTpCommand.ExecuteAsync(null);
        await model.WorkflowSession.SetSlotFileAsync("tp-a-input", tpPath, TestContext.Current.CancellationToken);
        if (!dummy)
        {
            await model.WorkflowSession.SetSlotFileAsync("dp-ab-input", dpPath, TestContext.Current.CancellationToken);
        }
        await model.WorkflowSession.SetSlotFileAsync("ldc-input", ldcPath, TestContext.Current.CancellationToken);

        Assert.True(ldcSlot.HasFile);
        Assert.False(ldcSlot.BlocksBuild);
        Assert.True(model.Merge.UseSameTpForAbMerge);
        Assert.Equal(tpPath, Assert.Single(model.Merge.MergeSlots, static slot => slot.SlotId == "tp-b-input").FilePath);
        Assert.Equal("未認證", model.Merge.ModeEvidence.Label);
        CompiledAuthoringSelectedInput[] normal = dummy ? [] : [new("dp-ab-input", dpPath, dp)];
        CompiledAuthoringSessionPreparation prepared = await services.Composition.AbMergeAuthoring.PrepareSessionAsync(
            new AuthoringSessionState(ExperienceIds.AbMerge), "NT51951", null,
            [.. normal, new("tp-a-input", tpPath, tp), new("tp-b-input", tpPath, tp), new("ldc-input", ldcPath, ldc)],
            dummy ? AbMergeDpMode.Dummy : AbMergeDpMode.Normal, TestContext.Current.CancellationToken);
        Assert.True(prepared.Succeeded, string.Join(" | ", prepared.Issues.Select(static issue => issue.Message)));
        ResolvedCapability capability = prepared.Snapshot!.ExactCapability!;
        CapabilityRunSummary summary = new(capability.Identity.RouteId, capability.CapabilityFingerprint,
            capability.Publication.Value, capability.Evidence.Value);
        ReportReviewViewModel loaded = ReportReviewViewModel.FromJson(
            ReportInputFeedbackTests.Json(ReportInputFeedbackTests.Report([], capability: summary)),
            "ab-ldc-report.json", language: ShellLanguage.ChineseTraditional);
        Assert.Equal(model.Merge.ModeEvidence.Label, loaded.VerificationStatusLabel);
        model.SelectedLanguage = "English";
        Assert.Equal("Unverified", model.Merge.ModeEvidence.Label);
        Assert.Equal("LDC BIN", ldcSlot.Title);

        await model.WorkflowSession.ClearSlotFileCommand.ExecuteAsync("ldc-input");

        Assert.False(ldcSlot.HasFile);
        Assert.True(ldcSlot.IsOptional);
        Assert.True(model.Merge.UseSameTpForAbMerge);
        Assert.Equal(tpPath, Assert.Single(model.Merge.MergeSlots, static slot => slot.SlotId == "tp-a-input").FilePath);
        Assert.Equal(tpPath, Assert.Single(model.Merge.MergeSlots, static slot => slot.SlotId == "tp-b-input").FilePath);
    }

}
