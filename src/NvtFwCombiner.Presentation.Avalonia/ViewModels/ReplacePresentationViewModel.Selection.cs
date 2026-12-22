namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ReplacePresentationViewModel
{
    public bool IsReplaceSelectionModalOpen { get; private set; }

    public string ReplaceSelectionCountLabel
    {
        get
        {
            int selected = GetSelectedReplacementCount();
            int targetCount = GetReplaceTargetCount();
            return Text.Format(targetCount == 1 ? "ReplaceSelectionSingleCount" : "ReplaceSelectionCount", selected, targetCount);
        }
    }

    public string ReplaceSelectionSubtitle => $"{SelectedIc} / {SelectedNumber} / {SelectedReplaceMode}";

    public string ReplaceSelectionStatusLabel => CanRunReplace()
        ? Text.Get("ReplaceSelectionReady")
        : ReplaceReadinessStatus;

    public string ReplaceSelectionRunHint => CanRunReplace()
        ? Text.Get("ReplaceSelectionBuildHint")
        : Text.Get("ReplaceSelectionIncomplete");

    /// <summary>Gets selected replacement inputs visible even when groups are collapsed.</summary>
    public IReadOnlyList<ReportLineViewModel> ReplaceSelectionRows
    {
        get
        {
            List<ReportLineViewModel> rows = CreateStructuredReplaceSelectionRows();
            return rows.Count > 0
                ? rows
                :
                [
                    Text.FormatReplaceSelectionRow(
                        "ReplaceSelectionEmpty", WorkflowModeDisplayConverters.GetDisplayName(SelectedReplaceMode)),
                ];
        }
    }

    /// <summary>Gets required Replace inputs that are still missing before Build can run.</summary>
    public IReadOnlyList<ReportLineViewModel> ReplaceSelectionMissingRows => CreateReplaceSelectionMissingRows();

    public bool HasReplaceSelectionMissingRows => ReplaceSelectionMissingRows.Count > 0;

    private void ShowReplaceSelection()
    {
        IsReplaceSelectionModalOpen = true;
        OnPropertyChanged(nameof(IsReplaceSelectionModalOpen));
    }

    private void CloseReplaceSelection()
    {
        if (!IsReplaceSelectionModalOpen)
        {
            return;
        }

        IsReplaceSelectionModalOpen = false;
        OnPropertyChanged(nameof(IsReplaceSelectionModalOpen));
    }

    internal void CloseSelectionForRun()
    {
        CloseReplaceSelection();
    }

    internal void RefreshSelectionState()
    {
        OnPropertyChanged(nameof(ReplaceSelectionCountLabel));
        OnPropertyChanged(nameof(ReplaceSelectionSubtitle));
        OnPropertyChanged(nameof(ReplaceSelectionStatusLabel));
        OnPropertyChanged(nameof(ReplaceSelectionRunHint));
        OnPropertyChanged(nameof(ReplaceSelectionRows));
        OnPropertyChanged(nameof(ReplaceSelectionMissingRows));
        OnPropertyChanged(nameof(HasReplaceSelectionMissingRows));
        OnPropertyChanged(nameof(CanBuildReplace));
    }

    private int GetSelectedReplacementCount()
    {
        return ReplaceSlots.Count(IsSelectedReplacementSlot);
    }

    private int GetReplaceTargetCount()
    {
        return ReplaceSlots.Count(slot => !ReferenceEquals(slot, ReplaceBaseSlot));
    }

    private List<ReportLineViewModel> CreateStructuredReplaceSelectionRows()
    {
        return
        [
            .. ReplaceSlots
            .Where(IsSelectedReplacementSlot)
            .Select(slot => new ReportLineViewModel(
                slot.Title,
                slot.DisplayName,
                GetStructuredReplaceSelectionMeta(slot))),
        ];
    }

    private string GetStructuredReplaceSelectionMeta(FirmwareSlotViewModel slot)
    {
        return slot.CtrlRamDescriptionFacts is { } facts
            ? Text.FormatCtrlRamTechnicalDescription(facts)
            : slot.Description;
    }

    private List<ReportLineViewModel> CreateReplaceSelectionMissingRows()
    {
        List<ReportLineViewModel> rows = [];
        if (!ReplaceBaseSlot.HasFile)
        {
            rows.Add(Text.FormatReplaceSelectionRow("ReplaceSelectionBaseMissing", ReplaceBaseSlot.Title));
        }

        foreach (FirmwareSlotViewModel slot in ReplaceSlots.Where(slot =>
            !ReferenceEquals(slot, ReplaceBaseSlot) &&
            !slot.IsOptional &&
            !slot.HasFile))
        {
            rows.Add(new ReportLineViewModel(
                slot.Title,
                slot.DisplayName,
                slot.Description));
        }

        if (IsCtrlRamReplaceModeSelected && GetSelectedReplacementCount() == 0)
        {
            rows.Add(Text.FormatReplaceSelectionRow("ReplaceSelectionCtrlRamMissing"));
        }

        return rows;
    }

    private bool IsSelectedReplacementSlot(FirmwareSlotViewModel slot)
    {
        return !ReferenceEquals(slot, ReplaceBaseSlot) && slot.HasFile;
    }
}
