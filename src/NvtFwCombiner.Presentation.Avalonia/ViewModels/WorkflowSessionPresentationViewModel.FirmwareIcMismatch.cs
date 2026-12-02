using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class WorkflowSessionPresentationViewModel
{
    private AcceptedFirmwareMismatchSelection? _firmwareIcMismatchSelection;
    private AcceptedFirmwareMismatchSelection? _acceptedFirmwareMismatchSelection;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFirmwareMismatchNoticeOpen))]
    [NotifyPropertyChangedFor(nameof(FirmwareMismatchNotice))]
    public partial bool IsFirmwareIcMismatchModalOpen { get; set; }

    public string FirmwareIcMismatchFileName { get; private set; } = string.Empty;

    /// <summary>Gets the non-authoritative IC marker detected from the selected BIN.</summary>
    public string FirmwareIcMismatchDetectedIc { get; private set; } = string.Empty;

    public string FirmwareIcMismatchCurrentIc => SelectedIc;

    /// <summary>Command that adopts the prompted IC context and retains the selected BIN.</summary>
    public IRelayCommand AcceptFirmwareIcMismatchCommand { get; }

    /// <summary>Command that retains the current IC context despite the prompt.</summary>
    public IRelayCommand DismissFirmwareIcMismatchCommand { get; }

    internal bool ReconcileFirmwareIcMismatch(
        WorkflowInspectionContext context,
        FirmwareSlotViewModel slot,
        FirmwareInspectionSnapshot inspection)
    {
        ArgumentNullException.ThrowIfNull(inspection);
        if (IsFirmwareIcMismatchModalOpen ||
            !slot.HasFile ||
            string.IsNullOrWhiteSpace(slot.FilePath))
        {
            return false;
        }

        string? detectedIc = inspection.DetectedIcId;
        if (string.IsNullOrWhiteSpace(detectedIc) ||
            !IcChoices.Contains(detectedIc, StringComparer.OrdinalIgnoreCase) ||
            string.Equals(detectedIc, SelectedIc, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (inspection.DetectedIcHintSource == FirmwareIcHintSource.FileName &&
            _compositionServices.Capabilities.ArePerfectFamilyMembers(SelectedIc, detectedIc))
        {
            return false;
        }

        FirmwareIcMismatchFileName = Path.GetFileName(slot.FilePath);
        FirmwareIcMismatchDetectedIc = detectedIc;
        _firmwareIcMismatchSelection = new(context, slot.SlotId, slot.FilePath);
        OnPropertyChanged(nameof(FirmwareIcMismatchFileName));
        OnPropertyChanged(nameof(FirmwareIcMismatchDetectedIc));
        OnPropertyChanged(nameof(FirmwareIcMismatchCurrentIc));
        IsFirmwareIcMismatchModalOpen = true;
        return false;
    }

    private void AcceptFirmwareIcMismatch()
    {
        AcceptedFirmwareMismatchSelection? selection = _firmwareIcMismatchSelection;
        DismissFirmwareIcMismatch();
        if (!string.IsNullOrWhiteSpace(FirmwareIcMismatchDetectedIc) && selection is { } accepted)
        {
            _acceptedFirmwareMismatchSelection = accepted;
            SelectedIc = FirmwareIcMismatchDetectedIc;
        }
    }

    private void DismissFirmwareIcMismatch()
    {
        IsFirmwareIcMismatchModalOpen = false;
        _firmwareIcMismatchSelection = null;
    }

    internal void InvalidateFirmwareIcMismatch()
    {
        DismissFirmwareIcMismatch();

        _acceptedFirmwareMismatchSelection = null;
    }

    internal AcceptedFirmwareMismatchSelection? ConsumeAcceptedFirmwareMismatchSelection()
    {
        AcceptedFirmwareMismatchSelection? selection = _acceptedFirmwareMismatchSelection;
        _acceptedFirmwareMismatchSelection = null;
        return selection;
    }
}
