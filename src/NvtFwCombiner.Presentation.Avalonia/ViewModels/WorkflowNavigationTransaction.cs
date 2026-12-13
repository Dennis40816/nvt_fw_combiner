using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Diagnostics;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed record WorkflowContextSelection(
    ShellPage Page,
    string Mode,
    bool ShowNumber,
    string IcId,
    string Number);

internal sealed record WorkflowContextTarget(
    ShellPage Page,
    string Mode,
    bool ShowNumber);

internal static class WorkflowNavigationTransaction
{
    internal static WorkflowPageCatalogReconciliation ReconcileCatalogPage(
        CapabilitySelectorPublication publication,
        ShellPage page,
        string previousIc,
        string previousNumber,
        MergePresentationViewModel merge,
        ReplacePresentationViewModel replace)
    {
        (string icId, _, string number, bool modeChanged) = ResolveCatalogContext(
            publication, page, previousIc, previousNumber, merge, replace, stageMode: true);
        return new(icId, number, previousIc != icId || previousNumber != number || modeChanged, modeChanged);
    }

    internal static void PrepareContextRefresh(
        CapabilitySelectorPublication publication,
        ShellPage page,
        string retainedIc,
        string retainedNumber,
        MergePresentationViewModel merge,
        ReplacePresentationViewModel replace)
    {
        (string icId, string mode, string number, _) = ResolveCatalogContext(
            publication, page, retainedIc, retainedNumber, merge, replace, stageMode: false);
        if (string.IsNullOrWhiteSpace(mode))
        {
            return;
        }

        if (page == ShellPage.Merge)
        {
            merge.ValidateContextRefresh(icId, number, mode, publication);
        }
        else
        {
            replace.ValidateContextRefresh(icId, number, mode);
        }
    }

    private static (string IcId, string Mode, string Number, bool ModeChanged) ResolveCatalogContext(
        CapabilitySelectorPublication publication, ShellPage page, string retainedIc, string retainedNumber,
        MergePresentationViewModel merge, ReplacePresentationViewModel replace, bool stageMode)
    {
        string icId = WorkflowSelectorProjection.ContextIc(publication, retainedIc, page);
        bool IsAuthorable(string workflowId)
        {
            return !string.IsNullOrWhiteSpace(icId) && publication.IsWorkflowAuthorable(icId, workflowId);
        }

        // Validation previews the same mode without publishing a change to either page.
        bool changed = false;
        string mode;
        if (stageMode)
        {
            changed = page == ShellPage.Merge
                ? merge.StageAuthorableModeForCatalogReconciliation(IsAuthorable)
                : replace.StageAuthorableModeForCatalogReconciliation(IsAuthorable);
            mode = page == ShellPage.Merge ? merge.SelectedMergeMode : replace.SelectedReplaceMode;
        }
        else
        {
            mode = page == ShellPage.Merge
                ? merge.ResolveAuthorableModeForCatalogReconciliation(IsAuthorable)
                : replace.ResolveAuthorableModeForCatalogReconciliation(IsAuthorable);
        }

        return (icId, mode, WorkflowSelectorProjection.Number(publication, icId, retainedNumber, mode), changed);
    }

    internal static void RecordConfirmedSelection(
        Action<SystemActivityDraft> record,
        WorkflowContextSelection selection,
        string previousIc,
        string previousNumber)
    {
        if (previousIc != selection.IcId)
        {
            record(new(SystemActivityCodes.IcSelected, SystemActivityImportance.Debug,
                SystemActivityCategory.Workflow, SystemActivitySeverity.Information, selection.IcId));
        }
        if (selection.ShowNumber && previousNumber != selection.Number)
        {
            record(new(SystemActivityCodes.NumberSelected, SystemActivityImportance.Debug,
                SystemActivityCategory.Workflow, SystemActivitySeverity.Information, selection.Number, selection.IcId));
        }
    }
}

internal sealed record WorkflowPageCatalogReconciliation(
    string IcId,
    string Number,
    bool NeedsRefresh,
    bool ModeChanged);

internal readonly record struct PageActivationRollback(
    string SelectedIc,
    string SelectedNumber,
    bool WorkflowLoaded);

internal sealed record AcceptedFirmwareMismatchSelection(
    WorkflowInspectionContext Context,
    string SlotId,
    string Path);

internal sealed record WorkflowModeNavigationStage(
    ShellPage Page,
    string PreviousMode,
    bool PreviousNeedsRefresh,
    bool Changed)
{
    internal static WorkflowModeNavigationStage Create(
        ShellPage page,
        string mode,
        string icId,
        bool previousNeedsRefresh,
        MergePresentationViewModel merge,
        ReplacePresentationViewModel replace,
        Func<string, string, bool> isAuthorable)
    {
        string previousMode = page == ShellPage.Merge
            ? merge.SelectedMergeMode
            : replace.SelectedReplaceMode;
        bool changed = page switch
        {
            ShellPage.Merge => merge.StageModeForWorkflowNavigation(mode, isAuthorable(icId, mode)),
            ShellPage.Replace => replace.StageModeForWorkflowNavigation(mode, isAuthorable(icId, mode)),
            ShellPage.Home or ShellPage.HexEditor => throw new ArgumentException(
                "Workflow mode staging requires Merge or Replace ownership.",
                nameof(page)),
            _ => throw new InvalidOperationException("Unknown shell page."),
        };
        return new(page, previousMode, previousNeedsRefresh, changed);
    }

    internal void Restore(
        MergePresentationViewModel merge,
        ReplacePresentationViewModel replace)
    {
        if (Changed && Page == ShellPage.Merge)
        {
            merge.RestoreStagedWorkflowNavigationMode(PreviousMode);
        }
        else if (Changed)
        {
            replace.RestoreStagedWorkflowNavigationMode(PreviousMode);
        }
    }

    internal void Publish(
        MergePresentationViewModel merge,
        ReplacePresentationViewModel replace)
    {
        if (Changed && Page == ShellPage.Merge)
        {
            merge.CommitStagedWorkflowNavigationMode(PreviousMode);
        }
        else if (Changed)
        {
            replace.CommitStagedWorkflowNavigationMode(PreviousMode);
        }
    }
}
