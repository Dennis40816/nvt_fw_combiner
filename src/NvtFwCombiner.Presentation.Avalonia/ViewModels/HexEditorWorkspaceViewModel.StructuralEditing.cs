using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.HexEditor;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class HexEditorWorkspaceViewModel
{
    /// <summary>True while a context action requests a bounded multi-byte insertion.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfirmInsertBytesCommand))]
    public partial bool IsInsertBytesPromptOpen { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfirmInsertBytesCommand))]
    public partial decimal InsertByteCount { get; set; } = 1;

    private long _insertAnchor;
    public string InsertTargetAddress => HexRangeViewModel.FormatAddress(_insertAnchor);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasInsertBytesFeedback))]
    public partial string InsertBytesFeedback { get; set; } = string.Empty;

    private bool InsertBeforeSelectedByte { get; set; } = true;

    public decimal MaximumInsertByteCount { get; } = RawBinaryEditorSession.MaximumInsertByteCount;

    /// <summary>Localized modal title for the selected before/after direction.</summary>
    public string InsertBytesPromptTitle => InsertBeforeSelectedByte
        ? Text.HexEditorInsertBytesBeforeTitle
        : Text.HexEditorInsertBytesAfterTitle;

    /// <summary>Localized display of the bounded insertion count.</summary>
    public string InsertBytesMaximumLabel => string.Format(
        CultureInfo.CurrentCulture,
        Text.HexEditorInsertBytesMaximumTemplate,
        MaximumInsertByteCount);

    private bool CanSubmitInsertBytes => IsInsertBytesPromptOpen &&
        InsertByteCount == decimal.Truncate(InsertByteCount) &&
        InsertByteCount >= 1 &&
        InsertByteCount <= MaximumInsertByteCount;

    public bool HasInsertBytesFeedback => !string.IsNullOrWhiteSpace(InsertBytesFeedback);

    [RelayCommand]
    private void RequestInsertBytesBefore(long address)
    {
        RequestInsertBytes(address, before: true);
    }

    [RelayCommand]
    private void RequestInsertBytesAfter(long address)
    {
        RequestInsertBytes(address, before: false);
    }

    private void RequestInsertBytes(long address, bool before)
    {
        if (!IsInDocument(address))
        {
            return;
        }

        InsertBeforeSelectedByte = before;
        _insertAnchor = address;
        OnPropertyChanged(nameof(InsertTargetAddress));
        InsertByteCount = 1;
        InsertBytesFeedback = string.Empty;
        IsInsertBytesPromptOpen = true;
        OnPropertyChanged(nameof(InsertBytesPromptTitle));
    }

    [RelayCommand(CanExecute = nameof(CanSubmitInsertBytes))]
    private void ConfirmInsertBytes()
    {
        if (!CanSubmitInsertBytes)
        {
            InsertBytesFeedback = DescribeIssue(new RawBinaryEditorIssue(RawBinaryEditorIssueCode.InvalidByteCount));
            return;
        }

        int count = decimal.ToInt32(InsertByteCount);
        RawBinaryEditorOperationResult result = InsertBeforeSelectedByte
            ? _editor.InsertZeroBytesBefore(InsertTargetAddress, count)
            : _editor.InsertZeroBytesAfter(InsertTargetAddress, count);
        if (result.Issue is { } issue)
        {
            InsertBytesFeedback = DescribeIssue(issue, InsertTargetAddress);
            return;
        }

        CancelInsertBytes();
        ApplyOperation(result, InsertBeforeSelectedByte ? _insertAnchor : checked(_insertAnchor + 1));
    }

    [RelayCommand]
    private void CancelInsertBytes()
    {
        IsInsertBytesPromptOpen = false;
        InsertBytesFeedback = string.Empty;
    }

    partial void OnInsertByteCountChanged(decimal value) => InsertBytesFeedback = string.Empty;
}
