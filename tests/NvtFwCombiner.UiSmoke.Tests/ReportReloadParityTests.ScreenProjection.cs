// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using System.Text.Json.Nodes;
using NvtFwCombiner.Application.Configuration;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Captures the public screen values without normalizing firmware-source differences.</summary>
public sealed partial class ReportReloadParityTests
{
    private async Task<(MainWindowViewModel V2, MainWindowViewModel Ic)> CreateScreenModelsAsync()
    {
        (CompositionHostServices v2, CompositionHostServices ic) = await _fixture.Hosts;
        await SaveScreenFormatDefaultsAsync(v2);
        await SaveScreenFormatDefaultsAsync(ic);
        MainWindowViewModel expected = await PresentationTestHost.CreateViewModelAsync(v2, TestContext.Current.CancellationToken);
        MainWindowViewModel actual = await PresentationTestHost.CreateViewModelAsync(ic, TestContext.Current.CancellationToken);
        return (expected, actual);
    }

    private static async Task SaveScreenFormatDefaultsAsync(CompositionHostServices host)
    {
        IEventBufferFormatConfigurationSession configuration = await host.GetEventBufferFormatConfigurationAsync(
            TestContext.Current.CancellationToken);
        Assert.True((await configuration.SaveAsync(configuration.CreateDefaultsDraft(),
            TestContext.Current.CancellationToken)).Succeeded);
    }

    private static JsonObject ScreenContext(MainWindowViewModel model)
    {
        return Assert.IsType<JsonObject>(JsonSerializer.SerializeToNode(new
        {
            model.SelectedPage,
            model.SelectedLanguage,
            model.IsMergeVisible,
            model.IsReplaceVisible,
            model.HasSelectedFiles,
            model.WorkflowSession.SelectedIc,
            model.WorkflowSession.SelectedNumber,
            model.WorkflowSession.IsFirmwareIcMismatchModalOpen,
            model.WorkflowSession.FirmwareIcMismatchFileName,
            model.WorkflowSession.FirmwareIcMismatchCurrentIc,
            model.WorkflowSession.FirmwareIcMismatchDetectedIc,
            model.WorkflowSession.IsFirmwareNumberMismatchModalOpen,
            model.WorkflowSession.FirmwareNumberMismatchFileName,
            model.WorkflowSession.FirmwareNumberMismatchCurrentNumber,
            model.WorkflowSession.FirmwareNumberMismatchDetectedNumber,
            model.WorkflowSession.FirmwareNumberMismatchDetectedChipCount,
            model.WorkflowSession.IsFirmwareMismatchNoticeOpen,
            model.WorkflowSession.FirmwareMismatchNotice,
        }));
    }

    private static JsonObject MergeScreen(MainWindowViewModel model)
    {
        // Inspection snapshots are internal execution authority, not the screen projection.
        // Serializing the slots and panel retains every public text, flag, row and physical range.
        return Assert.IsType<JsonObject>(JsonSerializer.SerializeToNode(new
        {
            Context = ScreenContext(model),
            model.Merge.SelectedMergeMode,
            model.Merge.IsAbCodeMergeModeSelected,
            model.Merge.UseDummyDpForAbMerge,
            model.Merge.CanBuildMerge,
            CanPreview = model.Merge.PreviewMergeCommand.CanExecute(null),
            CanBuild = model.Merge.BuildMergeCommand.CanExecute(null),
            model.Merge.MergeReadinessStatus,
            model.Merge.BuildAvailability,
            model.Merge.ModeEvidence,
            model.Merge.OutputVerificationNotice,
            Slots = model.Merge.MergeSlots,
            AbSlots = model.Merge.AbMergeSlots,
            model.Merge.OutputLayout.Current.RangeLabel,
            model.Merge.OutputLayout.Current.Rows,
            model.Merge.OutputLayout.Current.CoverageSegments,
            model.Merge.OutputLayout.Current.Panel,
            model.RunSession.LastRunResult,
            model.RunSession.IsRunInProgress,
            model.Reports.HasLoadedReport,
            model.Reports.CanOpenReport,
            model.Reports.ReportActionLabel,
            model.Reports.ReportActionStatus,
            model.Reports.HasReportToast,
            model.Reports.ReportToast,
            model.Reports.HasReportLoadFailure,
            model.Reports.ReportLoadFailureReason,
        }));
    }

    private static JsonObject ReplaceScreen(MainWindowViewModel model)
    {
        return Assert.IsType<JsonObject>(JsonSerializer.SerializeToNode(new
        {
            Context = ScreenContext(model),
            model.Replace.SelectedReplaceMode,
            model.Replace.CanBuildReplace,
            CanPreview = model.Replace.PreviewReplaceCommand.CanExecute(null),
            CanBuild = model.Replace.BuildReplaceCommand.CanExecute(null),
            model.Replace.ReplaceReadinessStatus,
            model.Replace.BuildAvailability,
            model.Replace.ModeEvidence,
            model.Replace.OutputVerificationNotice,
            Base = model.Replace.ReplaceBaseSlot,
            Slots = model.Replace.ReplaceSlots,
            model.Replace.IsAbCtrlRamReference,
            model.Replace.HasCtrlRamBankSettings,
            model.Replace.HasCtrlRamBankView,
            model.Replace.IsCtrlRamBankASelected,
            model.Replace.IsCtrlRamBankBSelected,
            model.Replace.IsCtrlRamBothBanksSelected,
            model.Replace.CtrlRamSelectedBanksLabel,
            model.Replace.IsViewingCtrlRamBankB,
            model.Replace.HasCtrlRamFocusLayout,
            model.Replace.CtrlRamFocusLanes,
            model.Replace.OutputLayout.Current.RangeLabel,
            model.Replace.OutputLayout.Current.Rows,
            model.Replace.OutputLayout.Current.CoverageSegments,
            model.Replace.OutputLayout.Current.Panel,
            PreparedZoom = model.Replace.OutputLayout.Current.Panel?.LaneLinks.Select(static link => new
            {
                link.Row,
                Data = ZoomScreenData(link.Zoom),
            }),
        }));
    }

    private static JsonObject FormatScreen(MainWindowViewModel model)
    {
        return Assert.IsType<JsonObject>(JsonSerializer.SerializeToNode(new
        {
            Merge = MergeScreen(model),
            model.IsSettingsModalOpen,
            model.Settings.SelectedSection,
            model.Settings.EventBufferFormatRows,
            model.Settings.EventBufferFormatIdentities,
            model.Settings.IsEventBufferFormatLoading,
            model.Settings.IsEventBufferFormatAvailable,
            model.Settings.IsEventBufferFormatBusy,
            model.Settings.IsEventBufferFormatCloseConfirmationOpen,
            model.Settings.IsEventBufferFormatMissingOrInvalid,
            model.Settings.EventBufferFormatStatus,
            model.Settings.EventBufferFormatFooterStatus,
            model.Settings.EventBufferFormatDraftStatus,
            model.Settings.HasEventBufferFormatUnsavedChanges,
            model.Settings.CanSaveEventBufferFormat,
            model.Settings.CanDiscardEventBufferFormat,
            model.Settings.CanRestoreEventBufferFormat,
            model.Settings.CanConfirmEventBufferFormatClose,
            model.Settings.CanReloadEventBufferFormat,
        }));
    }
}
