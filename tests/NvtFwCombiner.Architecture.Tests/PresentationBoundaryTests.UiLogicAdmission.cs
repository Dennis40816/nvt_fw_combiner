namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Freezes existing Admission references until their semantic owners absorb them.</summary>
public sealed partial class PresentationBoundaryTests
{
    /// <summary>New references and stale allowances both fail; existing logic is not moved by this guard.</summary>
    [Fact]
    public void UiLogicAdmissionReferencesRemainWithinDeletionOnlyBaseline()
    {
        (string Path, string Symbol, int Count)[] allowed = UiAdmissionLogicAllowances;

        Assert.InRange(allowed.Length, 0, 68);
        Assert.InRange(allowed.Sum(reference => reference.Count), 0, 181);
        Assert.Empty(UiLogicMismatchMessages(allowed, ReadUiLogicReferences(UiAdmissionLogicRule())));
    }

    /// <summary>The Admission detector rejects unlisted semantic operations, including formatting variants.</summary>
    [Theory]
    [InlineData("bool CanBuildOther => accepted && ready;", "CanBuildOther")]
    [InlineData("return service.GetOtherAdmission(draft);", "service.GetOtherAdmission")]
    [InlineData("return PendingActivationRecoveryStatus.Unknown;", "PendingActivationRecoveryStatus.Unknown")]
    public void UiLogicAdmissionDetectorFindsNewViolations(string source, string symbol)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(symbol);
        (string Path, string Symbol, int Count)[] actual =
            FindUiLogicReferences(UiAdmissionLogicRule(), [("Unlisted.cs", source)]);

        Assert.Equal(symbol, Assert.Single(actual).Symbol);
        Assert.NotEmpty(UiLogicMismatchMessages([], actual));
    }

    // Owner-approved existing references only. Delete migrated pairs and lower counts/ceilings together.
    // Never add, transfer, rename, or increase an allowance to make new Presentation policy pass.
    private static (string Path, string Symbol, int Count)[] UiAdmissionLogicAllowances =>
    [
        (UiLogicSourceDirectory + "/DesktopCaptureSession.cs",
            "AwaitCaptureSurfaceAsync", 2),
        (UiLogicSourceDirectory + "/DesktopCaptureSession.cs",
            "DesktopCaptureFailureException", 4),
        (UiLogicSourceDirectory + "/DesktopCaptureSession.cs",
            "ShellPreloadStageState.Cancelled", 1),
        (UiLogicSourceDirectory + "/DesktopCaptureSession.cs",
            "ShellPreloadStageState.DependencyBlocked", 1),
        (UiLogicSourceDirectory + "/DesktopCaptureSession.cs",
            "ShellPreloadStageState.Failed", 2),
        (UiLogicSourceDirectory + "/DesktopCaptureSession.cs",
            "ShellPreloadStageState.Skipped", 1),
        (UiLogicSourceDirectory + "/DesktopCaptureSession.cs",
            "ShellPreloadStageState.Succeeded", 2),
        (UiLogicSourceDirectory + "/DesktopLaunchCoordinator.cs",
            "DesktopCaptureFailureException", 2),
        (UiLogicSourceDirectory + "/DesktopScreenshotCapture.cs",
            "DesktopCaptureFailureException", 3),
        (UiLogicSourceDirectory + "/MainWindow.axaml.cs",
            "ShellPreloadStageState.Cancelled", 2),
        (UiLogicSourceDirectory + "/MainWindow.axaml.cs",
            "ShellPreloadStageState.DependencyBlocked", 1),
        (UiLogicSourceDirectory + "/MainWindow.axaml.cs",
            "ShellPreloadStageState.Failed", 2),
        (UiLogicSourceDirectory + "/MainWindow.axaml.cs",
            "ShellPreloadStageState.Pending", 1),
        (UiLogicSourceDirectory + "/MainWindow.axaml.cs",
            "ShellPreloadStageState.Running", 1),
        (UiLogicSourceDirectory + "/MainWindow.axaml.cs",
            "ShellPreloadStageState.Succeeded", 6),
        (UiLogicSourceDirectory + "/ShellPreloadSession.cs",
            "CanCancelOptionals", 1),
        (UiLogicSourceDirectory + "/ShellPreloadSession.cs",
            "ShellPreloadStageState.Cancelled", 10),
        (UiLogicSourceDirectory + "/ShellPreloadSession.cs",
            "ShellPreloadStageState.DependencyBlocked", 7),
        (UiLogicSourceDirectory + "/ShellPreloadSession.cs",
            "ShellPreloadStageState.Failed", 9),
        (UiLogicSourceDirectory + "/ShellPreloadSession.cs",
            "ShellPreloadStageState.Pending", 8),
        (UiLogicSourceDirectory + "/ShellPreloadSession.cs",
            "ShellPreloadStageState.Running", 15),
        (UiLogicSourceDirectory + "/ShellPreloadSession.cs",
            "ShellPreloadStageState.Skipped", 3),
        (UiLogicSourceDirectory + "/ShellPreloadSession.cs",
            "ShellPreloadStageState.Succeeded", 6),
        (UiLogicSourceDirectory + "/ShellPreloadSession.cs",
            "ValidateProgress", 3),
        (UiLogicSourceDirectory + "/ViewModels/CompositionRunPresentationViewModel.cs",
            "CanPublish", 10),
        (UiLogicSourceDirectory + "/ViewModels/CompositionRunPresentationViewModel.cs",
            "TryGetCommittedBuildOutput", 3),
        (UiLogicSourceDirectory + "/ViewModels/CtrlRamFirmwareVersionEditorViewModel.cs",
            "TryCreateDraft", 2),
        (UiLogicSourceDirectory + "/ViewModels/ForegroundLoadingState.cs",
            "CanCancel", 1),
        (UiLogicSourceDirectory + "/ViewModels/ForegroundLoadingState.cs",
            "ValidateProgress", 3),
        (UiLogicSourceDirectory + "/ViewModels/MergePresentationViewModel.General.cs",
            "GeneralAuthoring.GetMergeAdmission", 2),
        (UiLogicSourceDirectory + "/ViewModels/MergePresentationViewModel.General.cs",
            "GeneralMergeAuthoringUseCase.TryResolveOutputInitializer", 1),
        (UiLogicSourceDirectory + "/ViewModels/MergePresentationViewModel.General.cs",
            "TryResolveGeneralMergeOutputInitializer", 1),
        (UiLogicSourceDirectory + "/ViewModels/MergePresentationViewModel.General.cs",
            "ValidateGeneralMergeContextRefresh", 1),
        (UiLogicSourceDirectory + "/ViewModels/MergePresentationViewModel.Requirements.cs",
            "CanRunAbMerge", 2),
        (UiLogicSourceDirectory + "/ViewModels/MergePresentationViewModel.Requirements.cs",
            "CanRunGeneralMerge", 2),
        (UiLogicSourceDirectory + "/ViewModels/MergePresentationViewModel.Requirements.cs",
            "CanRunMerge", 1),
        (UiLogicSourceDirectory + "/ViewModels/MergePresentationViewModel.Requirements.cs",
            "CanRunStandardMerge", 2),
        (UiLogicSourceDirectory + "/ViewModels/MergePresentationViewModel.Requirements.cs",
            "GeneralMergeAuthoringUseCase.TryResolveOutputInitializer", 1),
        (UiLogicSourceDirectory + "/ViewModels/MergePresentationViewModel.Requirements.cs",
            "TryResolveGeneralMergeOutputInitializer", 1),
        (UiLogicSourceDirectory + "/ViewModels/MergePresentationViewModel.Requirements.cs",
            "ValidateContextRefresh", 1),
        (UiLogicSourceDirectory + "/ViewModels/MergePresentationViewModel.Requirements.cs",
            "ValidateGeneralMergeContextRefresh", 1),
        (UiLogicSourceDirectory + "/ViewModels/MergePresentationViewModel.State.cs",
            "CanBuildMerge", 1),
        (UiLogicSourceDirectory + "/ViewModels/MergePresentationViewModel.State.cs",
            "CanRunMerge", 1),
        (UiLogicSourceDirectory + "/ViewModels/MergePresentationViewModel.State.cs",
            "Capabilities.GetWorkflowReadiness", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReplacePresentationViewModel.Authoring.cs",
            "CanRunCompiledReplaceSession", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReplacePresentationViewModel.CtrlRamBanks.cs",
            "CtrlRamAuthoring.GetAbReferenceReadiness", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReplacePresentationViewModel.CtrlRamFirmwareVersion.cs",
            "CanRunReplace", 3),
        (UiLogicSourceDirectory + "/ViewModels/ReplacePresentationViewModel.CtrlRamFirmwareVersion.cs",
            "editor.TryCreateDraft", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReplacePresentationViewModel.Execution.cs",
            "CanRunCompiledReplaceSession", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReplacePresentationViewModel.Execution.cs",
            "CanRunReplace", 2),
        (UiLogicSourceDirectory + "/ViewModels/ReplacePresentationViewModel.General.cs",
            "GeneralAuthoring.GetReplaceAdmission", 2),
        (UiLogicSourceDirectory + "/ViewModels/ReplacePresentationViewModel.General.cs",
            "ValidateGeneralReplaceContextRefresh", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReplacePresentationViewModel.Memory.cs",
            "ValidateContextRefresh", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReplacePresentationViewModel.Memory.cs",
            "ValidateGeneralReplaceContextRefresh", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReplacePresentationViewModel.Selection.cs",
            "CanRunReplace", 2),
        (UiLogicSourceDirectory + "/ViewModels/ReplacePresentationViewModel.State.cs",
            "CanBuildReplace", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReplacePresentationViewModel.State.cs",
            "CanRunReplace", 1),
        (UiLogicSourceDirectory + "/ViewModels/ReplacePresentationViewModel.State.cs",
            "Capabilities.GetWorkflowReadiness", 1),
        (UiLogicSourceDirectory + "/ViewModels/SettingsViewModel.VersionManagement.cs",
            "CanRetryPendingActivation", 1),
        (UiLogicSourceDirectory + "/ViewModels/SettingsViewModel.VersionManagement.cs",
            "PendingActivationRecoveryStatus.Cleared", 5),
        (UiLogicSourceDirectory + "/ViewModels/SettingsViewModel.VersionManagement.cs",
            "PendingActivationRecoveryStatus.ConfirmedKept", 5),
        (UiLogicSourceDirectory + "/ViewModels/SettingsViewModel.VersionManagement.cs",
            "PendingActivationRecoveryStatus.Unknown", 13),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowNavigationTransaction.cs",
            "merge.ValidateContextRefresh", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowNavigationTransaction.cs",
            "replace.ValidateContextRefresh", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowSessionPresentationViewModel.DeviceContext.cs",
            "Capabilities.GetReplaceWorkflowReadiness", 2),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowSessionPresentationViewModel.DeviceContext.cs",
            "ValidateWorkflowContextRefresh", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowSessionPresentationViewModel.SelectorPublication.cs",
            "ValidateWorkflowContextRefresh", 1),
        (UiLogicSourceDirectory + "/ViewModels/WorkflowSessionPresentationViewModel.WorkflowContext.cs",
            "ValidateWorkflowContextRefresh", 1),
    ];
}

