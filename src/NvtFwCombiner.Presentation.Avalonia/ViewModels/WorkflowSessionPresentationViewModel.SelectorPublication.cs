using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class WorkflowSessionPresentationViewModel
{
    private CapabilitySelectorPublication? _selectorPublication;

    internal bool HasPublishedWorkflowAuthoringChoices(params string[] workflowIds)
    {
        ArgumentNullException.ThrowIfNull(workflowIds);
        return _selectorPublication is { } publication &&
            publication.IcIds.Any(icId => workflowIds.Any(workflowId =>
                publication.IsWorkflowAuthorable(icId, workflowId)));
    }

    internal IReadOnlyList<string> GetPublishedWorkflowIcChoices(string workflowId)
    {
        return _selectorPublication is { } publication
            ? WorkflowSelectorProjection.WorkflowIcChoices(publication, workflowId)
            : [];
    }

    private void ApplySelectorPublication(CapabilitySelectorPublication publication)
    {
        ArgumentNullException.ThrowIfNull(publication);
        _selectorPublication = publication;

        if (publication.IcIds.Count == 0)
        {
            _mergeWorkflowContextNeedsRefresh |= !string.IsNullOrEmpty(_mergeWorkflowContextIc);
            _replaceWorkflowContextNeedsRefresh |= !string.IsNullOrEmpty(_replaceWorkflowContextIc);
            _mergeWorkflowContextIc = string.Empty;
            _replaceWorkflowContextIc = string.Empty;
            _mergeWorkflowContextNumber = string.Empty;
            _replaceWorkflowContextNumber = string.Empty;
            InvalidateWorkflowContextDraft();
            PublishActiveSelectorState(string.Empty, string.Empty);
            PublishCurrentCatalogChoices();
            return;
        }

        WorkflowPageCatalogReconciliation mergeReconciliation = WorkflowNavigationTransaction.ReconcileCatalogPage(
            publication, ShellPage.Merge, _mergeWorkflowContextIc, _mergeWorkflowContextNumber, _merge, _replace);
        WorkflowPageCatalogReconciliation replaceReconciliation = WorkflowNavigationTransaction.ReconcileCatalogPage(
            publication, ShellPage.Replace, _replaceWorkflowContextIc, _replaceWorkflowContextNumber, _merge, _replace);
        if (replaceReconciliation.ModeChanged &&
            _replaceWorkflowNumbersByMode.TryGetValue(
                _replace.SelectedReplaceMode,
                out string? retainedReplaceNumber))
        {
            replaceReconciliation = replaceReconciliation with
            {
                Number = WorkflowSelectorProjection.Number(
                    publication,
                    replaceReconciliation.IcId,
                    retainedReplaceNumber,
                    _replace.SelectedReplaceMode),
                NeedsRefresh = true,
            };
        }
        _mergeWorkflowContextIc = mergeReconciliation.IcId;
        _replaceWorkflowContextIc = replaceReconciliation.IcId;
        _mergeWorkflowContextNumber = mergeReconciliation.Number;
        StoreReplaceNumber(replaceReconciliation.Number);
        // Reconciled selector values cannot acknowledge an unmaterialized or
        // invalidated page. Its successful refresh owns clearing this flag.
        _mergeWorkflowContextNeedsRefresh |= mergeReconciliation.NeedsRefresh;
        _replaceWorkflowContextNeedsRefresh |= replaceReconciliation.NeedsRefresh;

        ReconcileOpenWorkflowContext(publication);
        (string activeIc, string activeNumber) = ActiveWorkflowOwner is { } owner
            ? GetWorkflowPageContext(WorkflowPage(owner))
            : (publication.DefaultIcId!, ResolvePublishedNumber(publication.DefaultIcId!, SelectedNumber, workflowId: null));
        PublishActiveSelectorState(activeIc, activeNumber);
        PublishCurrentCatalogChoices();
    }

    private string ResolvePublishedNumber(
        string icId,
        string preferredToken,
        string? workflowId)
    {
        return WorkflowSelectorProjection.Number(
            _selectorPublication ?? throw new InvalidOperationException(
                "Canonical selector publication is not ready."),
            icId,
            preferredToken,
            workflowId);
    }

    private string? ResolveNumberWorkflowId()
    {
        string? workflowId = IsAbMergeContextActive
            ? ExperienceIds.AbMerge
            : ActiveWorkflowOwner == WorkflowInspectionOwner.Replace
                ? _replace.SelectedReplaceMode
                : null;
        return WorkflowSelectorProjection.NumberWorkflowScope(workflowId);
    }

    private void RefreshGeneralMergeDefaults(string icId)
    {
        _merge.RefreshGeneralMergeDefaults(
            icId,
            IsPublishedWorkflowAuthorable(icId, ExperienceIds.GeneralMerge));
    }

    private void PrepareGeneralMergeDefaults(string icId)
    {
        _merge.PrepareGeneralMergeDefaults(
            icId,
            IsPublishedWorkflowAuthorable(icId, ExperienceIds.GeneralMerge));
    }

    private void ValidateWorkflowContextRefresh(
        CapabilitySelectorPublication publication,
        ShellPage page)
    {
        (string retainedIc, string retainedNumber) = GetWorkflowPageContext(page);
        WorkflowNavigationTransaction.PrepareContextRefresh(
            publication, page, retainedIc, retainedNumber, _merge, _replace);
    }
}
