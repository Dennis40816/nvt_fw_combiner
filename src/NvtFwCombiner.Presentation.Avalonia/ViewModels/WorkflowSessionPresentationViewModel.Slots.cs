namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class WorkflowSessionPresentationViewModel
{
    public void RemoveGeneralMappingRow(GeneralMergeMappingViewModel mapping)
    {
        ArgumentNullException.ThrowIfNull(mapping);

        if (_merge.RemoveGeneralMapping(mapping))
        {
            InvalidatePickerSelection(mapping);
        }
    }

    internal bool HasSelectedInputs(ShellPage page)
    {
        return SelectedInputFileNames(page).Any();
    }

    internal IEnumerable<string> SelectedInputFileNames(ShellPage page)
    {
        IEnumerable<FirmwareSlotViewModel> slots = page switch
        {
            ShellPage.Merge => _merge.MergeSlots.Concat(_merge.AbMergeSlotsByAddressSpace.Values)
                .Concat(_merge.StandardMergeSlots),
            ShellPage.Replace => _replace.ReplaceSlots.Append(_replace.ReplaceBaseSlot),
            ShellPage.Home or ShellPage.HexEditor => [],
            _ => [],
        };
        IEnumerable<string> names = slots.Where(static slot => slot.HasFile).Select(static slot => slot.DisplayName);
        return page == ShellPage.Merge
            ? names.Concat(_merge.GeneralMergeMappings.Where(static row => row.HasFile).Select(static row => Path.GetFileName(row.FilePath!)))
            : names;
    }

    internal void ClearSelectedInputs(ShellPage page)
    {
        if (page is not (ShellPage.Merge or ShellPage.Replace))
        {
            return;
        }

        InvalidateFirmwareInspection(
            page == ShellPage.Merge
                ? WorkflowInspectionOwner.Merge
                : WorkflowInspectionOwner.Replace,
            clearBaseProjection: page == ShellPage.Replace,
            clearSlotProjections: true);
        if (page == ShellPage.Replace)
        {
            _replace.InvalidateCtrlRamInputSelectionState();
        }
        InvalidateFirmwareIcMismatch();
        InvalidateFirmwareNumberMismatch();

        bool clearsActivePage = ActiveWorkflowOwner == (page == ShellPage.Merge
            ? WorkflowInspectionOwner.Merge
            : WorkflowInspectionOwner.Replace);
        if (page == ShellPage.Merge)
        {
            _merge.InvalidateAuthoringSessions();
            FirmwareSlotViewModel[] mergeSlots =
            [
                .. _merge.MergeSlots
                    .Concat(_merge.AbMergeSlotsByAddressSpace.Values)
                    .Concat([_merge.MergeDpSlot, _merge.MergeTpSlot, _merge.MergeLdcSlot])
                    .Distinct(),
            ];
            foreach (FirmwareSlotViewModel slot in mergeSlots)
            {
                InvalidatePickerSelection(slot);
                FirmwareSlotSelection.Clear(slot);
            }

            foreach (GeneralMergeMappingViewModel mapping in _merge.GeneralMergeMappings)
            {
                InvalidatePickerSelection(mapping);
            }
            _merge.ClearGeneralMergeMappingFilesWithoutRefresh();
            if (clearsActivePage)
            {
                _merge.RefreshMergeMemoryMapState();
            }
            else
            {
                _mergeWorkflowContextNeedsRefresh = true;
            }
        }
        else if (page == ShellPage.Replace)
        {
            FirmwareSlotViewModel[] replaceSlots =
            [
                .. _replace.ReplaceSlots
                    .Concat([_replace.ReplaceBaseSlot])
                    .Distinct(),
            ];
            foreach (FirmwareSlotViewModel slot in replaceSlots)
            {
                InvalidatePickerSelection(slot);
                FirmwareSlotSelection.Clear(slot);
            }

            _replace.ForgetCtrlRamBankSelection();
            _replace.ClearCtrlRamInspectionDisplay();
            if (clearsActivePage)
            {
                _replace.RefreshReplaceMemoryMapState();
            }
            else
            {
                _replaceWorkflowContextNeedsRefresh = true;
            }
        }

        if (clearsActivePage)
        {
            NotifySlotFileOutputNames();
        }
        ResetRunResults(page == ShellPage.Merge ? WorkflowInspectionOwner.Merge : WorkflowInspectionOwner.Replace, allModes: true);
        _stateBindings.RefreshCommandState();
    }

    /// <summary>Clears one selected slot without mutating its source file.</summary>
    public Task ClearSlotFileAsync(
        string slotId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(slotId);
        if (!IsWorkflowLoaded || ActiveInspectionContext is not { } context)
        {
            return Task.CompletedTask;
        }

        if (context.IsGeneralMerge &&
            FindPickerSelectionTarget(context, slotId) is GeneralMergeMappingViewModel { SlotName: not null } mapping)
        {
            mapping.FilePath = null;
            return Task.CompletedTask;
        }

        FirmwareSlotViewModel? slot = FindInspectionSlot(context, slotId);
        return slot is null || !slot.HasFile
            ? Task.CompletedTask
            : ClearSlotFilesAsync(
                FirmwareSlotSelection.Resolve(_merge, context, slot), cancellationToken: cancellationToken);
    }

    internal async Task ClearSlotFilesAsync(
        FirmwareSlotViewModel[] slotsToClear,
        bool preserveOtherSelections = false,
        CancellationToken cancellationToken = default)
    {
        if (slotsToClear.Length == 0 || ActiveInspectionContext is not { } context)
        {
            return;
        }
        bool clearsBase = slotsToClear.Contains(_replace.ReplaceBaseSlot);
        InvalidateSlotInspection(context, clearsBase);
        foreach (FirmwareSlotViewModel retained in InspectionSlots(context).Where(static item => item.HasFile))
        {
            retained.ClearInspection();
        }
        foreach (FirmwareSlotViewModel selected in slotsToClear)
        {
            InvalidatePickerSelection(selected);
            FirmwareSlotSelection.Clear(selected);
        }

        if (context.IsMerge)
        {
            _merge.InvalidateAuthoringSessions();
            _merge.RefreshMergeMemoryMapState();
        }
        else if (clearsBase && context.IsCtrlRamReplace)
        {
            _replace.ClearCtrlRamBaseSelectionState(preserveOtherSelections);
        }
        else
        {
            _replace.RefreshReplaceMemoryMapState();
        }

        NotifySlotFileOutputNames();
        ResetRunResults(context.Owner, context.Mode);
        _stateBindings.RefreshCommandState();
        Task refresh = context.IsMerge
            ? RefreshSelectedMergeFirmwareInspectionsAsync(cancellationToken: cancellationToken)
            : RefreshSelectedReplaceFirmwareInspectionsAsync(null, cancellationToken);
        await refresh;
    }

    private void InvalidateSlotInspection(WorkflowInspectionContext context, bool clearsBase)
    {
        if (context.IsReplace)
        {
            _replace.InvalidateCtrlRamInputSelectionState();
        }
        InvalidateFirmwareInspection(context.Owner, clearBaseProjection: clearsBase);
        InvalidateFirmwareIcMismatch();
        InvalidateFirmwareNumberMismatch();
    }

    private FirmwareSlotViewModel? SelectSlotFile(
        WorkflowInspectionContext context,
        string slotId,
        string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(slotId);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        FirmwareSlotViewModel? slot = FindInspectionSlot(context, slotId);
        if (slot is null || (context.IsStandardMerge && _merge.StandardMergeSlots.Contains(slot) && !slot.CanSelectFile))
        {
            return null;
        }

        bool isBase = slot.SlotId == ReplaceBaseSlot.SlotId;
        InvalidateSlotInspection(context, isBase);
        slot.FilePath = path;
        slot.SetFirmwareFacts([]);
        slot.ClearInputInspection();
        NotifySlotFileOutputNames();

        if (isBase && context.IsCtrlRamReplace)
        {
            _replace.ClearCtrlRamInspectionDisplay();
        }
        else if (context.IsReplace && (isBase || slot.RegionId is not null))
        {
            _replace.RefreshReplaceMemoryMapState();
        }

        _stateBindings.RefreshAfterFileSelection();
        return slot;
    }

    private void NotifySlotFileOutputNames()
    {
        _merge.NotifyOutputFileNamesChanged();
        _replace.NotifyOutputFileNamesChanged();
    }
}
