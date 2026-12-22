using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class WorkflowSessionPresentationViewModel
{
    private (string SlotId, string Path, string Token)? _firmwareNumberMismatch;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFirmwareMismatchNoticeOpen))]
    [NotifyPropertyChangedFor(nameof(FirmwareMismatchNotice))]
    public partial bool IsFirmwareNumberMismatchModalOpen { get; set; }

    public string FirmwareNumberMismatchFileName { get; private set; } = string.Empty;

    public string FirmwareNumberMismatchCurrentNumber { get; private set; } = string.Empty;

    public string FirmwareNumberMismatchDetectedNumber { get; private set; } = string.Empty;

    public byte FirmwareNumberMismatchDetectedChipCount { get; private set; }

    public IRelayCommand AcceptFirmwareNumberMismatchCommand { get; }

    /// <summary>Command that keeps the current Number without authorizing a mismatched Build.</summary>
    public IRelayCommand DismissFirmwareNumberMismatchCommand { get; }

    internal void PromptForFirmwareNumberMismatch(
        FirmwareSlotViewModel slot,
        FirmwareContextSuggestion? suggestion)
    {
        if (suggestion is null || string.IsNullOrWhiteSpace(slot.FilePath) || SelectedNumber == suggestion.NumberToken)
        {
            return;
        }

        (string SlotId, string Path, string Token) selection = (slot.SlotId, slot.FilePath, suggestion.NumberToken);
        if (IsFirmwareNumberMismatchModalOpen && _firmwareNumberMismatch == selection &&
            FirmwareNumberMismatchDetectedChipCount == suggestion.ChipNumber)
        {
            return;
        }

        _firmwareNumberMismatch = selection;
        FirmwareNumberMismatchFileName = Path.GetFileName(slot.FilePath);
        FirmwareNumberMismatchCurrentNumber = GetNumberDisplayLabel(SelectedNumber);
        FirmwareNumberMismatchDetectedNumber = GetNumberDisplayLabel(suggestion.NumberToken);
        FirmwareNumberMismatchDetectedChipCount = suggestion.ChipNumber;
        OnPropertyChanged(nameof(FirmwareNumberMismatchFileName));
        OnPropertyChanged(nameof(FirmwareNumberMismatchCurrentNumber));
        OnPropertyChanged(nameof(FirmwareNumberMismatchDetectedNumber));
        OnPropertyChanged(nameof(FirmwareNumberMismatchDetectedChipCount));
        IsFirmwareNumberMismatchModalOpen = true;
        OnPropertyChanged(nameof(FirmwareMismatchNotice));
    }

    private void AcceptFirmwareNumberMismatch()
    {
        string? numberToken = _firmwareNumberMismatch?.Token;
        byte detectedChipCount = FirmwareNumberMismatchDetectedChipCount;
        InvalidateFirmwareNumberMismatch();
        if (string.IsNullOrWhiteSpace(numberToken) ||
            string.Equals(SelectedNumber, numberToken, StringComparison.Ordinal))
        {
            return;
        }

        IsApplyingFirmwareInspectionContext = true;
        try
        {
            SelectedNumber = numberToken;
        }
        finally
        {
            IsApplyingFirmwareInspectionContext = false;
        }
        _showToast(
            Text.ContextUpdatedToastTitle,
            Text.FormatVerifiedFirmwareContextToast(
                GetNumberDisplayLabel(numberToken),
                detectedChipCount));
    }

    internal void InvalidateFirmwareNumberMismatch()
    {
        DismissFirmwareIcMismatch();
        IsFirmwareNumberMismatchModalOpen = false;

        _firmwareNumberMismatch = null;
    }

    private string GetNumberDisplayLabel(string numberToken)
    {
        return WorkflowSelectorProjection.FindNumberChoice(NumberSelectionChoices, numberToken)?.DisplayLabel ?? numberToken;
    }
}
