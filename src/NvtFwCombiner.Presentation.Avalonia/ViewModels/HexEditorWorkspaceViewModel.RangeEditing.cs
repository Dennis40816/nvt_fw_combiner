using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.HexEditor;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class HexEditorWorkspaceViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentWriteModeLabel), nameof(CurrentWriteModeTooltip), nameof(EditGuidance), nameof(EditNotice))]
    public partial bool IsFillModeSelected { get; set; }

    /// <summary>Inline diagnostic for the Edit Region only; the document header remains informational.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEditFeedback))]
    [NotifyPropertyChangedFor(nameof(EditNotice))]
    public partial string EditFeedback { get; set; } = string.Empty;

    public bool HasEditFeedback => !string.IsNullOrWhiteSpace(EditFeedback);

    public string CurrentWriteModeLabel => IsFillModeSelected
        ? Text.HexEditorFillModeLabel
        : Text.HexEditorOverwriteModeLabel;

    public string CurrentWriteModeTooltip => IsFillModeSelected
        ? Text.HexEditorFillModeTooltip
        : Text.HexEditorOverwriteModeTooltip;

    /// <summary>Short, always-visible rule for the active range-write mode.</summary>
    public string EditGuidance => IsFillModeSelected
        ? Text.HexEditorFillGuidance
        : Text.HexEditorOverwriteGuidance;

    public string EditNotice => HasEditFeedback ? EditFeedback : EditGuidance;

    private bool CanApplyRangeEdit => HasDocument && !string.IsNullOrWhiteSpace(RangeStartAddress) &&
        !string.IsNullOrWhiteSpace(RangeEndAddress) && !string.IsNullOrWhiteSpace(RangeValue);

    partial void OnIsFillModeSelectedChanged(bool value) => ClearEditFeedback();
    partial void OnRangeStartAddressChanged(string value) => RangeInputChanged();
    partial void OnRangeEndAddressChanged(string value) => RangeInputChanged();
    partial void OnRangeValueChanged(string value) => RangeInputChanged();

    private void RangeInputChanged()
    {
        ClearEditFeedback();
        ApplyOverwriteRangeCommand.NotifyCanExecuteChanged();
        ApplyRangeEditCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanApplyRangeEdit))]
    private void ApplyRangeEdit()
    {
        ApplyRangeOperation(IsFillModeSelected);
    }

    [RelayCommand(CanExecute = nameof(CanApplyRangeEdit))]
    private void ApplyOverwriteRange()
    {
        ApplyRangeOperation(fill: false);
    }

    private void ApplyRangeOperation(bool fill)
    {
        RawBinaryEditorOperationResult result = fill
            ? _editor.FillRange(RangeStartAddress, RangeEndAddress, RangeValue)
            : _editor.OverwriteRange(RangeStartAddress, RangeEndAddress, RangeValue);
        if (result.Issue is { } issue)
        {
            EditFeedback = DescribeIssue(issue);
            return;
        }

        ClearEditFeedback();
        _ = RawBinaryEditorSession.TryParseAddress(RangeStartAddress, out long start);
        ApplyOperation(result, start);
    }

    private void ClearEditFeedback()
    {
        EditFeedback = string.Empty;
    }
}
