namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Freezes existing Workflow references until their semantic owners absorb them.</summary>
public sealed partial class PresentationBoundaryTests
{
    /// <summary>New references and stale allowances both fail; existing logic is not moved by this guard.</summary>
    [Fact]
    public void UiLogicWorkflowReferencesRemainWithinDeletionOnlyBaseline()
    {
        (string Path, string Symbol, int Count)[] allowed = UiWorkflowLogicAllowances;

        Assert.InRange(allowed.Length, 0, 79);
        Assert.InRange(allowed.Sum(reference => reference.Count), 0, 101);
        Assert.Empty(UiLogicMismatchMessages(allowed, ReadUiLogicReferences(UiWorkflowLogicRule())));
    }

    /// <summary>The Workflow detector rejects unlisted semantic operations, including formatting variants.</summary>
    [Theory]
    [InlineData("GeneralMergeAuthoringUseCase . CreateDraft (initializer, mappings);", "GeneralMergeAuthoringUseCase.CreateDraft")]
    [InlineData("await inspector.InspectFirmwareBatchAsync(request);", "inspector.InspectFirmwareBatchAsync")]
    [InlineData("await transaction.SetAbSameTpFileAsync(path);", "transaction.SetAbSameTpFileAsync")]
    public void UiLogicWorkflowDetectorFindsNewViolations(string source, string symbol)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(symbol);
        (string Path, string Symbol, int Count)[] actual =
            FindUiLogicReferences(UiWorkflowLogicRule(), [("Unlisted.cs", source)]);

        Assert.Equal(symbol, Assert.Single(actual).Symbol);
        Assert.NotEmpty(UiLogicMismatchMessages([], actual));
    }

    // Owner-approved existing references only. Delete migrated pairs and lower counts/ceilings together.
    // Never add, transfer, rename, or increase an allowance to make new Presentation policy pass.
    private static (string Path, string Symbol, int Count)[] UiWorkflowLogicAllowances =>
    [
        (UiLogicSourceDirectory + "/MainWindow.AbMergeLaunch.cs",
            "ApplyAbMergeLaunchAsync", 1),
        (UiLogicSourceDirectory + "/MainWindow.AbMergeLaunch.cs",
            "ApplyStartupContext", 1),
        (UiLogicSourceDirectory + "/MainWindow.AbMergeLaunch.cs",
            "workflow.SetSlotFileAsync", 1),
        (UiLogicSourceDirectory + "/MainWindow.axaml.cs",
            "_preloadSession.RunCatalogAsync", 1),
        (UiLogicSourceDirectory + "/MainWindow.CtrlRamLaunch.cs",
            "ApplyAbMergeLaunchAsync", 1),
        (UiLogicSourceDirectory + "/MainWindow.CtrlRamLaunch.cs",
            "ApplyCtrlRamLaunchAsync", 2),
        (UiLogicSourceDirectory + "/MainWindow.CtrlRamLaunch.cs",
            "ApplyStandardMergeLaunchAsync", 1),
        (UiLogicSourceDirectory + "/MainWindow.CtrlRamLaunch.cs",
            "ApplyStartupContext", 2),
        (UiLogicSourceDirectory + "/MainWindow.CtrlRamLaunch.cs",
            "workflow.SetSlotFileAsync", 2),
        (UiLogicSourceDirectory + "/MainWindow.StandardMergeLaunch.cs",
            "ApplyStandardMergeLaunchAsync", 1),
        (UiLogicSourceDirectory + "/MainWindow.StandardMergeLaunch.cs",
            "ApplyStartupContext", 1),
        (UiLogicSourceDirectory + "/ShellPreloadSession.cs",
            "RunCatalogAsync", 1),
        (UiLogicSourceDirectory + "/ShellPreloadSession.cs",
            "RunCatalogCoreAsync", 2),
        (UiLogicSourceDirectory + "/ViewModels/CompositionRunPresentationViewModel.cs",
            "BeginRun", 3),
        (UiLogicSourceDirectory + "/ViewModels/CompositionRunPresentationViewModel.cs",
            "CancelRun", 1),
        (UiLogicSourceDirectory + "/ViewModels/CompositionRunPresentationViewModel.cs",
            "CompleteRun", 4),
        (UiLogicSourceDirectory + "/ViewModels/CtrlRamFirmwareVersionEditorViewModel.cs",
            "CtrlRamFirmwareVersionDraftState", 1),
        (UiLogicSourceDirectory + "/ViewModels/FirmwareInspectionSession.cs",
            "FirmwareInspectionBatchRequest", 1),
        (UiLogicSourceDirectory + "/ViewModels/MainWindowViewModel.Construction.cs",
            "SetAbDummyDpModeAsync", 1),
        (UiLogicSourceDirectory + "/ViewModels/MainWindowViewModel.Construction.cs",
            "SetAbSameTpFileAsync", 1),
        (UiLogicSourceDirectory + "/ViewModels/MainWindowViewModel.Context.cs",
            "WorkflowSession.RefreshContextState", 1),
        (UiLogicSourceDirectory + "/ViewModels/MainWindowViewModel.WorkflowSession.cs",
            "WorkflowSession.StageWorkflowModeForNavigation", 1),
        (UiLogicSourceDirectory + "/ViewModels/MergePresentationViewModel.AbDummyDp.cs",
            "_stateBindings.SetAbDummyDpModeAsync", 2),
        (UiLogicSourceDirectory + "/ViewModels/MergePresentationViewModel.AbDummyDp.cs",
            "ApplyAbDummyDpMode", 1),
        (UiLogicSourceDirectory + "/ViewModels/MergePresentationViewModel.AbSameTp.cs",
            "_stateBindings.SetAbSameTpFileAsync", 1),
        (UiLogicSourceDirectory + "/ViewModels/MergePresentationViewModel.Execution.cs",
            "GeneralMergeAuthoringUseCase.GetDefaultOutputFileName", 1),
        (UiLogicSourceDirectory + "/ViewModels/MergePresentationViewModel.General.cs",
            "GeneralAuthoring.PrepareMergeSessionAsync", 1),
        (UiLogicSourceDirectory + "/ViewModels/MergePresentationViewModel.General.cs",
            "GeneralAuthoringMappingUseCase.CreateGeneralMergeAuthoringState", 1),
        (UiLogicSourceDirectory + "/ViewModels/MergePresentationViewModel.General.cs",
            "PrepareGeneralMergeSessionAsync", 2),
        (UiLogicSourceDirectory + "/ViewModels/MergePresentationViewModel.State.cs",
            "CommitStagedWorkflowNavigationMode", 1),
        (UiLogicSourceDirectory + "/ViewModels/MergePresentationViewModel.State.cs",
            "GeneralMergeAuthoringUseCase.GetDefaultOutputFileName", 1),
        (UiLogicSourceDirectory + "/ViewModels/MergePresentationViewModel.State.cs",
            "RefreshContextState", 1),
        (UiLogicSourceDirectory + "/ViewModels/MergePresentationViewModel.State.cs",
            "RestoreStagedWorkflowNavigationMode", 1),
        (UiLogicSourceDirectory + "/ViewModels/MergePresentationViewModel.State.cs",
            "StageModeForWorkflowNavigation", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReplacePresentationViewModel.CtrlRamBanks.cs",
            "RefreshContextState", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReplacePresentationViewModel.General.cs",
            "GeneralAuthoring.PrepareReplaceSessionAsync", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReplacePresentationViewModel.General.cs",
            "GeneralAuthoringMappingUseCase.CreateGeneralReplaceAuthoringState", 2),
        (UiLogicSourceDirectory + "/ViewModels/ReplacePresentationViewModel.General.cs",
            "GeneralAuthoringMappingUseCase.TryCreateGeneralReplaceAuthoringDraft", 2),
        (UiLogicSourceDirectory + "/ViewModels/ReplacePresentationViewModel.General.cs",
            "PrepareGeneralReplaceSessionAsync", 2),
        (UiLogicSourceDirectory + "/ViewModels/ReplacePresentationViewModel.Memory.cs",
            "RefreshContextState", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReplacePresentationViewModel.State.cs",
            "CommitStagedWorkflowNavigationMode", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReplacePresentationViewModel.State.cs",
            "RestoreStagedWorkflowNavigationMode", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReplacePresentationViewModel.State.cs",
            "StageModeForWorkflowNavigation", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowInspectionLifecycle.cs",
            "WorkflowInspectionOperationResult", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowInspectionLifecycle.cs",
            "WorkflowInspectionRequest", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowNavigationTransaction.cs",
            "merge.CommitStagedWorkflowNavigationMode", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowNavigationTransaction.cs",
            "merge.RestoreStagedWorkflowNavigationMode", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowNavigationTransaction.cs",
            "merge.StageModeForWorkflowNavigation", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowNavigationTransaction.cs",
            "replace.CommitStagedWorkflowNavigationMode", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowNavigationTransaction.cs",
            "replace.RestoreStagedWorkflowNavigationMode", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowNavigationTransaction.cs",
            "replace.StageModeForWorkflowNavigation", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowSessionPresentationViewModel.AbDummyDp.cs",
            "_merge.ApplyAbDummyDpMode", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowSessionPresentationViewModel.AbDummyDp.cs",
            "SetAbDummyDpModeAsync", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowSessionPresentationViewModel.AbSameTp.cs",
            "RefreshContextState", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowSessionPresentationViewModel.AbSameTp.cs",
            "SelectSlotFile", 2),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowSessionPresentationViewModel.AbSameTp.cs",
            "SetAbSameTpFileAsync", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowSessionPresentationViewModel.ContextRefresh.cs",
            "_merge.RefreshContextState", 2),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowSessionPresentationViewModel.ContextRefresh.cs",
            "_replace.RefreshContextState", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowSessionPresentationViewModel.ContextRefresh.cs",
            "RefreshContextState", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowSessionPresentationViewModel.ContextRefresh.cs",
            "RefreshContextStateCore", 3),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowSessionPresentationViewModel.DeviceContext.cs",
            "RefreshContextState", 3),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowSessionPresentationViewModel.FirmwareInspection.cs",
            "FirmwareInspection.InspectFirmwareBatchAsync", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowSessionPresentationViewModel.FirmwareInspection.cs",
            "FirmwareInspectionBatchRequest", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowSessionPresentationViewModel.FirmwareInspection.cs",
            "RefreshContextState", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowSessionPresentationViewModel.FirmwareInspection.cs",
            "SelectSlotFile", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowSessionPresentationViewModel.FirmwareInspection.cs",
            "SetAbSameTpFileAsync", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowSessionPresentationViewModel.FirmwareInspection.cs",
            "SetSlotFileAsync", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowSessionPresentationViewModel.PickerSelection.cs",
            "RefreshContextState", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowSessionPresentationViewModel.SelectorPublication.cs",
            "WorkflowNavigationTransaction.PrepareContextRefresh", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowSessionPresentationViewModel.SelectorPublication.cs",
            "WorkflowNavigationTransaction.ReconcileCatalogPage", 2),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowSessionPresentationViewModel.Slots.cs",
            "SelectSlotFile", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowSessionPresentationViewModel.WorkflowContext.cs",
            "RefreshContextState", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowSessionPresentationViewModel.WorkflowContext.cs",
            "RestoreNavigationContext", 2),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowSessionPresentationViewModel.WorkflowContext.cs",
            "StageWorkflowModeForNavigation", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowSessionPresentationViewModel.WorkflowContext.cs",
            "WorkflowModeNavigationStage.Create", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowSessionPresentationViewModel.WorkflowContext.cs",
            "WorkflowNavigationTransaction.RecordConfirmedSelection", 1),
        (UiLogicSourceDirectory + "/Views/FirmwareSlotCard.axaml.cs",
            "WorkflowSession.SetSlotFileAsync", 1),
        (UiLogicSourceDirectory + "/Views/GeneralMappingRow.axaml.cs",
            "WorkflowSession.SetSlotFileAsync", 1),
    ];
}
