using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.MemoryLayout;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ReplacePresentationViewModel
{
    private string? _preparedCtrlRamIc;
    private string? _preparedCtrlRamNumber;
    private CtrlRamInspectionDisplay? _preparedCtrlRamDisplay;
    // UI thread only. Typed geometry, pending state and projection failure share one preparation lifetime.
    private OutputLayoutDisplayContext _memoryDisplayContext = new();
    private string? _viewedCtrlRamBankId;

    public bool HasCtrlRamBankView => IsCtrlRamReplaceModeSelected && IsAbCtrlRamReference &&
        _memoryDisplayContext.Layout?.CanViewIndividualBanks == true;

    public bool IsViewingCtrlRamBankB
    {
        get => _viewedCtrlRamBankId == "b-bank";
        set
        {
            string id = value ? "b-bank" : "a-bank";
            if (!HasCtrlRamBankView || id == _viewedCtrlRamBankId)
            {
                return;
            }
            _viewedCtrlRamBankId = id;
            PublishReplaceMemoryContext();
        }
    }

    internal void ValidateContextRefresh(string icId, string number, string mode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(icId);
        ArgumentException.ThrowIfNullOrWhiteSpace(mode);
        switch (mode)
        {
            case CtrlRamReplaceMode:
                _preparedCtrlRamIc = null;
                _preparedCtrlRamNumber = null;
                _preparedCtrlRamDisplay = null;
                CtrlRamInspectionDisplay display = _compositionServices.CtrlRamAuthoring
                    .GetDiscoveryDisplay(icId, number);
                _preparedCtrlRamIc = icId;
                _preparedCtrlRamNumber = number;
                _preparedCtrlRamDisplay = display;
                break;
            default:
                throw new InvalidOperationException("Unknown Replace workflow mode.");
        }
    }

    internal void RefreshContextState(bool preserveSlotFiles = false)
    {
        PrepareAcceptedModeContextState(preserveSlotFiles);
        PublishFullContext();
    }

    internal void PrepareAcceptedModeContextState(bool preserveSlotFiles = false)
    {
        RefreshReplaceModeState(preserveSlotFiles: preserveSlotFiles);
        PrepareReplaceMemoryMapState();
    }

    internal void ClearUnavailableContextState()
    {
        InvalidateCtrlRamInputSelectionState();
        ClearCtrlRamInspectionDisplay();
        ReplaceSlots.Clear();
        ReplaceLayoutSlots.Clear();
        ReplaceRegionGroupBuilder.UpdateSlotGroups(ReplaceSlotGroups, [], Text);
        PublishFullContext();
    }

    private void RefreshReplaceSlotGroups()
    {
        ReplaceRegionGroupBuilder.UpdateSlotGroups(
            ReplaceSlotGroups,
            IsCtrlRamReplaceModeSelected
                ? ReplaceSlots.Where(slot => !ReferenceEquals(slot, ReplaceBaseSlot))
                : [],
            Text);
    }

    internal void ClearCtrlRamInspectionDisplay()
    {
        PrepareClearCtrlRamInspectionDisplay();
        PublishReplaceMemoryContext();
    }

    private void PrepareClearCtrlRamInspectionDisplay()
    {
        _viewedCtrlRamBankId = null;
        CtrlRamRegions.Clear();
        ApplyPendingMemoryDisplay(null, GetReplaceMemorySlots());
    }

    // Leaving the page forgets the bank selection without rebuilding discovery for the page being opened.
    internal void ForgetCtrlRamBankSelection()
    {
        CurrentCtrlRamDraft = null;
        NotifyCtrlRamBankState();
    }

    /// <summary>Returns dynamic CtrlRAM inputs to discovery state after their Base identity is cleared.</summary>
    internal void ClearCtrlRamBaseSelectionState(bool preserveSelectedInputs = false)
    {
        ForgetCtrlRamBankSelection();
        PrepareClearCtrlRamInspectionDisplay();
        RefreshReplaceModeState(preserveSlotFiles: preserveSelectedInputs,
            ctrlRamInputSlots: preserveSelectedInputs
                ? [.. ReplaceSlots.Where(slot => !ReferenceEquals(slot, ReplaceBaseSlot))]
                : null);
        PublishAcceptedModeContext();
    }

    internal void CompleteReplaceInputInspectionDisplay()
    {
        RelocalizeReplaceMemoryMapState();
        if (IsCtrlRamReplaceModeSelected) { PublishAcceptedModeContext(); } else { PublishReplaceMemoryContext(); }
    }

    internal void PrepareCtrlRamInspectionDisplay(CtrlRamInspectionDisplay display, bool prepareMemory = true)
    {
        ArgumentNullException.ThrowIfNull(display);

        CtrlRamRegions.ReplaceRows(UiCompositionRunner.GetCtrlRamRegions(display.Regions));
        RefreshLayoutSlots(display);
        RefreshReplaceModeState(
            preserveSlotFiles: true,
            ctrlRamInputSlots: UiCompositionRunner.GetCtrlRamReplaceInputSlots(display.InputSlots));
        if (prepareMemory) { GetSelectedReplaceMemoryDisplay(display); }
    }

    private void RelocalizeReplaceMemoryMapState()
    {
        if (IsCtrlRamReplaceModeSelected && ReplaceBaseSlot.CurrentInspectionProjection is { } inspection)
        {
            GetSelectedReplaceMemoryDisplay(FirmwareInspectionProjection.ResolveCtrlRamDisplay(
                _firmwareInspection, inspection, SelectedIc, SelectedNumber));
            return;
        }

        PrepareReplaceMemoryMapState();
    }

    internal void RefreshReplaceMemoryMapState()
    {
        PrepareReplaceMemoryMapState();
        PublishReplaceMemoryContext();
    }

    private void PrepareReplaceMemoryMapState()
    {
        _memoryDisplayContext = new();
        CtrlRamInspectionDisplay? display = null;
        if (IsCtrlRamReplaceModeSelected && ReplaceBaseSlot.HasFile)
        {
            if (_stateBindings.GetBaseInspection() is not { } inspection)
            {
                PrepareClearCtrlRamInspectionDisplay();
                return;
            }
            display = FirmwareInspectionProjection.ResolveCtrlRamDisplay(
                _compositionServices.FirmwareInspection, inspection, SelectedIc, SelectedNumber);
            PrepareCtrlRamInspectionDisplay(display, prepareMemory: false);
        }
        GetSelectedReplaceMemoryDisplay(display);
    }

    private void ApplyPendingMemoryDisplay(ActiveSessionSnapshot? session, IReadOnlyList<FirmwareSlotViewModel> slots)
    {
        MemoryPendingPrerequisite prerequisite = SelectedReplaceMode == CtrlRamReplaceMode
            ? MemoryPendingPrerequisite.CtrlRamReplacement : MemoryPendingPrerequisite.BaseBin;
        _memoryDisplayContext = UiCompositionRunner.GetPendingMemoryDisplay(Text, slots, prerequisite, session);
    }

    private void PublishReplaceMemoryContext()
    {
        MemoryLayoutBankLocator? viewport = HasCtrlRamBankView
            ? _memoryDisplayContext.Layout!.Banks.SingleOrDefault(item => item.BankId == _viewedCtrlRamBankId)
            : null;
        Issues.Refresh();
        OutputLayoutBankDisplay? bank = HasCtrlRamBankView ? new(IsViewingCtrlRamBankB,
            Text.FormatCtrlRamBankView(false, IsCtrlRamBothBanksSelected || IsCtrlRamBankASelected),
            Text.FormatCtrlRamBankView(true, IsCtrlRamBothBanksSelected || IsCtrlRamBankBSelected),
            new RelayCommand<bool>(viewBankB => { IsViewingCtrlRamBankB = viewBankB; })) : null;
        OutputLayout.Publish(OutputLayoutPanelModel.CreatePublication(
            _memoryDisplayContext with { Viewport = viewport }, Text, [.. GetReplaceMemorySlots()],
            Issues.Projection.Model, Text.GetReplaceMemorySummary(SelectedReplaceMode),
            MemoryWorkflowDisposition.WillReplace, _memoryDisplayContext.Layout?.AuthoringRevision, bank: bank), Text);
        NotifyOutputFileNamesChanged();
    }

    private void GetSelectedReplaceMemoryDisplay(CtrlRamInspectionDisplay? inspection = null)
    {
        ActiveSessionSnapshot? session = inspection is not null ? _ctrlRamReplaceSession.CurrentSnapshot
            : !HasSelectedIc ? null : SelectedReplaceMode switch
            {
                CtrlRamReplaceMode => _ctrlRamReplaceSession.CurrentSnapshot,
                _ => null,
            };
        if (session?.ExactCapability is null)
        {
            ApplyPendingMemoryDisplay(session, inspection is null ? GetReplaceMemorySlots() : ReplaceSlots);
            return;
        }

        if (inspection is not null && FirmwareInspectionProjection.IsInputInspectionOnly(session))
        {
            _memoryDisplayContext = OutputLayoutDisplayContext.Unavailable(Text);
            return;
        }

        _memoryDisplayContext = UiCompositionRunner.GetMemoryDisplay(session, Text, inspection?.Regions);
        if (inspection is not null && _memoryDisplayContext.Layout is { } layout)
        {
            if (!layout.CanViewIndividualBanks) { _viewedCtrlRamBankId = null; }
            else if (!layout.Banks.Any(bank => bank.BankId == _viewedCtrlRamBankId))
            {
                _viewedCtrlRamBankId = IsCtrlRamBankBSelected ? "b-bank" : "a-bank";
            }
        }
    }

    private ObservableCollection<FirmwareSlotViewModel> GetReplaceMemorySlots()
    {
        return HasSelectedIc ? ReplaceSlots : [];
    }

    private void RefreshReplaceModeState(
        bool preserveSlotFiles = false,
        IReadOnlyList<FirmwareSlotViewModel>? ctrlRamInputSlots = null)
    {
        if (ctrlRamInputSlots is null)
        {
            // Discovery rebuilds change the input context; accepted inspection display updates do not.
            InvalidateCtrlRamInputSelectionState();
        }
        if (IsCtrlRamReplaceModeSelected && ctrlRamInputSlots is null)
        {
            CtrlRamInspectionDisplay display = ResolveCtrlRamDiscoveryDisplay(
                SelectedIc,
                SelectedNumber);
            CtrlRamRegions.ReplaceRows(UiCompositionRunner.GetCtrlRamRegions(display.Regions));
            RefreshLayoutSlots(display);
            ctrlRamInputSlots = UiCompositionRunner.GetCtrlRamReplaceInputSlots(display.InputSlots);
        }
        else if (!IsCtrlRamReplaceModeSelected)
        {
            _memoryDisplayContext = new();
            CtrlRamRegions.Clear();
            ReplaceLayoutSlots.Clear();
        }

        Dictionary<string, string?> preservedSlotFiles = preserveSlotFiles
            ? ReplaceSlots
                .Where(slot => !ReferenceEquals(slot, ReplaceBaseSlot))
                .ToDictionary(slot => slot.SlotId, slot => slot.FilePath, StringComparer.Ordinal)
            : new Dictionary<string, string?>(StringComparer.Ordinal);
        ReplaceSlots.Clear();
        if (IsSelectedReplaceModeSupported &&
            SelectedReplaceMode == CtrlRamReplaceMode)
        {
            ReplaceSlots.Add(ReplaceBaseSlot);
            IReadOnlyList<FirmwareSlotViewModel> inputSlots = ctrlRamInputSlots ??
                throw new InvalidOperationException("CtrlRAM mode requires one coherent discovery publication.");
            foreach (FirmwareSlotViewModel slot in inputSlots)
            {
                RestorePreservedSlotFile(slot, preservedSlotFiles);
                ReplaceSlots.Add(slot);
            }

        }

        ApplyFirmwareSlotText();
        RefreshReplaceSlotGroups();
        RefreshCommandState();
    }

    private CtrlRamInspectionDisplay ResolveCtrlRamDiscoveryDisplay(
        string icId,
        string number)
    {
        if (string.Equals(_preparedCtrlRamIc, icId, StringComparison.Ordinal) &&
            string.Equals(_preparedCtrlRamNumber, number, StringComparison.Ordinal) &&
            _preparedCtrlRamDisplay is not null)
        {
            CtrlRamInspectionDisplay prepared = _preparedCtrlRamDisplay;
            _preparedCtrlRamIc = null;
            _preparedCtrlRamNumber = null;
            _preparedCtrlRamDisplay = null;
            return prepared;
        }

        return _compositionServices.CtrlRamAuthoring.GetDiscoveryDisplay(icId, number);
    }

    private void RefreshLayoutSlots(CtrlRamInspectionDisplay display)
    {
        ReplaceLayoutSlots.Clear();
        (CtrlRamLayoutSlotRegion? Region, string Key)[] regions =
            [(display.InitialCodeRegion, "ReplaceInitialCodeTitle"), (display.LdcRegion, "ReplaceLdcTitle")];
        foreach ((CtrlRamLayoutSlotRegion? region, string key) in regions)
        {
            if (region is not null)
            {
                ReplaceLayoutSlots.Add(new FirmwareSlotViewModel(region.RegionId, key,
                    Text.Get("ReplaceLayoutSlotUnavailable"), FirmwareSlotKind.Dp, isOptional: true)
                { LayoutRegion = region, UsesOptionalFrame = true });
            }
        }
    }

    private static void RestorePreservedSlotFile(
        FirmwareSlotViewModel slot,
        Dictionary<string, string?> preservedSlotFiles)
    {
        if (!preservedSlotFiles.TryGetValue(slot.SlotId, out string? filePath) ||
            string.IsNullOrWhiteSpace(filePath))
        {
            return;
        }

        slot.FilePath = filePath;
    }
}
