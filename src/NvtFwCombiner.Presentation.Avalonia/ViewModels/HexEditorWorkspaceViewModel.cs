using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.HexEditor;
using NvtFwCombiner.Presentation.Avalonia.HexViewport;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>
/// Presentation state for the standalone raw-BIN Hex Editor utility. This workspace has no IC,
/// profile, flash-map, processor, or report behavior; it only projects one application-owned
/// in-memory binary editing session.
/// </summary>
internal sealed partial class HexEditorWorkspaceViewModel : ObservableObject
{
    private const string AddressSpace = "raw-binary-work-buffer";
    private RawBinaryEditorSession _editor = new();
    private IRawBinaryEditorFileSession _files;
    private readonly IRawBinaryEditorFileSessionFactory _fileSessions;
    private readonly Func<string, long, CancellationToken, Task<RawBinaryEditorSearchResult>> _findAsciiAsync;
    private RawBinaryEditorState _state;
    private long _saveDialogGeneration;
    private long _documentGeneration;

    public HexEditorWorkspaceViewModel(
        ShellTextResources text,
        IRawBinaryEditorFileSessionFactory fileSessions,
        Func<string, long, CancellationToken, Task<RawBinaryEditorSearchResult>>? findAsciiAsync = null)
    {
        ArgumentNullException.ThrowIfNull(fileSessions);
        Text = text ?? throw new ArgumentNullException(nameof(text));
        _fileSessions = fileSessions;
        _state = _editor.State;
        _files = fileSessions.Create(_editor);
        _findAsciiAsync = findAsciiAsync ?? ((searchText, startOffset, token) =>
            _files.FindAsciiAsync(searchText, startOffset, token));
        ChangedBlockPage = CreateChangedBlockPage([]);
        EditorStatus = text.HexEditorSourceEmptyDetail;
    }

    public ShellTextResources Text { get; private set; }

    public IReadOnlyList<HexEditorColumnHeaderViewModel> ColumnHeaders { get; } =
        [.. Enumerable.Range(0, HexViewportSnapshot.BytesPerRow).Select(index => new HexEditorColumnHeaderViewModel(index))];

    internal HexViewportSnapshot ViewportSnapshot { get; private set; } =
        HexViewportSnapshot.Empty(HexViewportCapabilityProfile.RawEditor, AddressSpace);

    /// <summary>Gets or sets the address used by the explicit Go to command.</summary>
    [ObservableProperty]
    public partial string ViewportAddress { get; set; } = "0x000000";

    [ObservableProperty]
    public partial string AsciiSearchText { get; set; } = string.Empty;

    /// <summary>Gets the first logical raw-BIN row currently projected into the bounded viewport.</summary>
    [ObservableProperty]
    public partial int ViewportStartRow { get; private set; }

    /// <summary>Gets or sets the selected inclusive range start for explicit range operations.</summary>
    [ObservableProperty]
    public partial string RangeStartAddress { get; set; } = "0x000000";

    /// <summary>Gets or sets the selected inclusive range end for explicit range operations.</summary>
    [ObservableProperty]
    public partial string RangeEndAddress { get; set; } = "0x000000";

    [ObservableProperty]
    public partial string RangeValue { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsOriginalRowsVisible { get; set; }

    /// <summary>True while Save requests a user confirmation before opening the Save As dialog.</summary>
    [ObservableProperty]
    public partial bool IsSaveConfirmationOpen { get; set; }

    partial void OnIsSaveConfirmationOpenChanged(bool value)
    {
        _saveDialogGeneration = checked(_saveDialogGeneration + 1);
    }

    internal (long Dialog, long Document) CaptureSaveContext()
    {
        return (_saveDialogGeneration, _documentGeneration);
    }

    internal bool IsSaveContextCurrent((long Dialog, long Document) context)
    {
        return IsSaveConfirmationOpen && CanSave && context == CaptureSaveContext();
    }

    /// <summary>Normalized source path for the in-memory document, never used as an output target.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SourceName))]
    [NotifyPropertyChangedFor(nameof(SourcePathDisplay))]
    public partial string? SourcePath { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EditorStatus), nameof(EditorStatusHeadline), nameof(EditorStatusTooltip),
        nameof(HasEmptySurfaceError))]
    private partial (string Message, string? Path) Status { get; set; }

    public string EditorStatus
    {
        get => Status.Message;
        private set => Status = (value, null);
    }

    /// <summary>A file failure with no document to show it, so the empty surface does.</summary>
    public bool HasEmptySurfaceError => !HasDocument && Status.Path is not null;

    public string EditorStatusHeadline => EditorStatus.Split('\n')[0];
    public string EditorStatusTooltip => Status.Path is { } path ? $"{EditorStatus}\n{path}" : EditorStatus;

    public string SourceName => string.IsNullOrWhiteSpace(SourcePath)
        ? Text.NoBinSelectedLabel
        : Path.GetFileName(SourcePath);

    /// <summary>Normalized source path used only for human display.</summary>
    public string SourcePathDisplay => string.IsNullOrWhiteSpace(SourcePath)
        ? string.Empty
        : FirmwarePathDisplay.Normalize(SourcePath);

    /// <summary>True when the application-owned work buffer has a loaded document.</summary>
    public bool HasDocument => _state.HasDocument;

    public bool HasUnsavedChanges => _state.HasUnsavedChanges;

    /// <summary>True when Save As can export a new BIN without modifying the source file.</summary>
    public bool CanSave => HasDocument && HasUnsavedChanges;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsInlineEditActive))]
    internal partial long? ActiveInlineEditAddress { get; private set; }

    public bool IsInlineEditActive => ActiveInlineEditAddress.HasValue;

    [ObservableProperty]
    public partial bool IsTextEntryFocused { get; set; }

    /// <summary>Currently selected work-buffer address, retained while it is outside the visible row window.</summary>
    public string? SelectedByteAddress { get; private set; }

    public string SelectedByteAccessibleLabel => ViewportSnapshot.SelectedAddress is long address &&
                                                 TryGetViewportCell(address, out HexViewportCell cell)
        ? CreateAccessibleLabel(cell)
        : SelectedByteAddress ?? string.Empty;

    public string WorkingLengthLabel => Text.FormatInvariant("HexEditorWorkingLengthTemplate", _state.WorkingLength);

    public int TotalRowCount => checked((int)((_state.WorkingLength + HexViewportSnapshot.BytesPerRow - 1) / HexViewportSnapshot.BytesPerRow));

    /// <summary>Gets the greatest valid first-row position for the bounded document viewport.</summary>
    public int DocumentScrollMaximum => TotalRowCount - CountVisibleRows(TotalRowCount - 1, -1);

    public int VisibleRowCount => CountVisibleRows(ViewportStartRow, 1);

    public int ChangeCount => _state.UndoCount;

    public string SuggestedOutputFileName => _files.SuggestedOutputFileName;

    public void SetTextEntryFocused(bool isFocused)
    {
        IsTextEntryFocused = isFocused;
    }

    /// <summary>Updates user-facing labels after a shell language change.</summary>
    public void ApplyTextResources(ShellTextResources text)
    {
        ArgumentNullException.ThrowIfNull(text);

        Text = text;
        OnPropertyChanged(nameof(Text));
        OnPropertyChanged(nameof(SourceName));
        OnPropertyChanged(nameof(WorkingLengthLabel));
        OnPropertyChanged(nameof(CurrentWriteModeLabel));
        OnPropertyChanged(nameof(CurrentWriteModeTooltip));
        OnPropertyChanged(nameof(EditGuidance));
        OnPropertyChanged(nameof(EditNotice));
        OnPropertyChanged(nameof(InsertBytesPromptTitle));
        OnPropertyChanged(nameof(InsertBytesMaximumLabel));
        ClearEditFeedback();
        RefreshChangeTracking();

        EditorStatus = HasDocument ? CreateReadyStatus() : Text.HexEditorSourceEmptyDetail;
    }

    [RelayCommand]
    private void GoTo()
    {
        ViewportAddress = Behaviors.HexTextInputBehavior.NormalizeAddress(ViewportAddress, 0).Text;
        bool parsed = RawBinaryEditorSession.TryParseAddress(ViewportAddress, out long address);
        if (!parsed || !IsInDocument(address))
        {
            EditorStatus = DescribeIssue(new RawBinaryEditorIssue(parsed
                ? RawBinaryEditorIssueCode.AddressOutOfRange : RawBinaryEditorIssueCode.InvalidAddress), ViewportAddress);
            return;
        }

        NavigateTo(address);
        EditorStatus = CreateReadyStatus();
    }

    private void NavigateTo(long address)
    {
        ApplyViewportStartRow(GetNavigationStartRow(address));
        UpdateSelection(address);
    }

    private bool IsInDocument(long address)
    {
        return address >= 0 && address < _state.WorkingLength;
    }

    internal void SelectByte(long address)
    {
        if (IsInDocument(address))
        {
            UpdateSelection(address, selectRange: true);
        }
    }

    internal void MoveSelection(int offsetDelta)
    {
        if (ViewportSnapshot.SelectedAddress is not long address || offsetDelta == 0)
        {
            return;
        }

        long next = Math.Clamp(address + offsetDelta, 0, _state.WorkingLength - 1);
        long row = next / HexViewportSnapshot.BytesPerRow;
        if (row < ViewportStartRow || row >= ViewportStartRow + VisibleRowCount)
        {
            ApplyViewportStartRow(GetNavigationStartRow(next));
        }

        SelectByte(next);
    }

    [RelayCommand]
    private void BeginByteEdit(long address)
    {
        if (IsInDocument(address))
        {
            UpdateSelection(address, selectRange: true);
            ActiveInlineEditAddress = address;
        }
    }

    [RelayCommand]
    private void CommitByteEdit(HexEditorByteEditRequest? request)
    {
        if (request is null || ActiveInlineEditAddress != request.Address)
        {
            return;
        }

        RawBinaryEditorOperationResult result = _editor.OverwriteByte(HexRangeViewModel.FormatAddress(request.Address), request.Value);
        if (result.Succeeded)
        {
            ActiveInlineEditAddress = null;
        }

        ApplyOperation(result, request.Address, request.Value);
    }

    [RelayCommand]
    private void CancelByteEdit(long address)
    {
        if (ActiveInlineEditAddress == address)
        {
            ActiveInlineEditAddress = null;
        }
    }

    [RelayCommand]
    private void InsertZeroBefore(long address)
    {
        EditByte(address, _editor.InsertZeroBefore);
    }

    [RelayCommand]
    private void InsertZeroAfter(long address)
    {
        EditByte(address, _editor.InsertZeroAfter, after: true);
    }

    [RelayCommand]
    private void DeleteByte(long address)
    {
        EditByte(address, _editor.DeleteByte);
    }

    [RelayCommand]
    private void SetByteToZero(long address)
    {
        EditByte(address, label => _editor.OverwriteByte(label, "00"));
    }

    [RelayCommand]
    private void SetByteToFf(long address)
    {
        EditByte(address, label => _editor.OverwriteByte(label, "FF"));
    }

    private void EditByte(long address, Func<string, RawBinaryEditorOperationResult> edit, bool after = false)
    {
        if (IsInDocument(address))
        {
            ApplyOperation(edit(HexRangeViewModel.FormatAddress(address)), after ? checked(address + 1) : address);
        }
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private void RequestSave()
    {
        if (CanSave)
        {
            IsSaveConfirmationOpen = true;
        }
    }

    [RelayCommand]
    private void CancelSave()
    {
        IsSaveConfirmationOpen = false;
    }

    private void ApplyOperation(RawBinaryEditorOperationResult result, long? selectedAddress, string? submittedValue = null, bool updateHistoryFeedback = false)
    {
        if (result.Issue is { } issue)
        {
            // The only count failure that reaches here is the one-byte insert of the context menu.
            EditorStatus = DescribeIssue(issue, submittedValue, requestedByteCount: 1);
            return;
        }

        FindAsciiCommand.Cancel();
        UpdateState(result.State);
        SearchResult = null;
        RefreshChangeTracking();
        ViewportStartRow = Math.Min(ViewportStartRow, DocumentScrollMaximum);
        RefreshViewportSnapshot(updateHistoryFeedback);
        if (selectedAddress is long address)
        {
            UpdateSelection(IsInDocument(address) ? address : null);
        }
        EditorStatus = CreateReadyStatus();
    }

    [RelayCommand]
    private void SetViewportStartRow(int requestedRow)
    {
        ApplyViewportStartRow(Math.Clamp(requestedRow, 0, DocumentScrollMaximum));
    }

    private int GetNavigationStartRow(long address)
    {
        return Math.Clamp(checked((int)(address / HexViewportSnapshot.BytesPerRow)) - 4, 0, DocumentScrollMaximum);
    }

    private void ApplyViewportStartRow(int nextRow)
    {
        if (ViewportStartRow != nextRow)
        {
            ViewportStartRow = nextRow;
            RefreshViewportSnapshot();
        }
    }

    private void RefreshViewportSnapshot(bool updateHistoryFeedback = false)
    {
        _selections.Clear();
        long start = checked((long)ViewportStartRow * HexViewportSnapshot.BytesPerRow);
        RawBinaryEditorViewport? page = TotalRowCount == 0 ? null : _editor.CreatePage(start, VisibleRowCount);
        if (updateHistoryFeedback)
        {
            UpdateHistoryFeedback(page?.Rows ?? []);
        }
        if (page is null)
        {
            ViewportSnapshot = HexViewportSnapshot.Empty(HexViewportCapabilityProfile.RawEditor, AddressSpace);
        }
        else
        {
            if (page.Issue is { } issue)
            {
                EditorStatus = DescribeIssue(issue);
                ViewportSnapshot = HexViewportSnapshot.Empty(HexViewportCapabilityProfile.RawEditor, AddressSpace);
                UpdateSelection(null);
            }
            else
            {
                long? selected = ViewportSnapshot.SelectedAddress;
                ViewportSnapshot = new HexViewportSnapshot(
                    HexViewportCapabilityProfile.RawEditor, AddressSpace, _state.WorkingLength, start,
                    [.. page.Rows.Select(CreateViewportRow)], selected < _state.WorkingLength ? selected : null,
                    IsOriginalRowsVisible, HistoryFeedbackVersion);
            }
        }

        OnPropertyChanged(nameof(ViewportSnapshot));
    }

    private void UpdateState(RawBinaryEditorState state)
    {
        _documentGeneration = checked(_documentGeneration + 1);
        _state = state;
        OnPropertyChanged(nameof(HasDocument));
        OnPropertyChanged(nameof(HasUnsavedChanges));
        OnPropertyChanged(nameof(CanSave));
        OnPropertyChanged(nameof(WorkingLengthLabel));
        OnPropertyChanged(nameof(TotalRowCount));
        OnPropertyChanged(nameof(VisibleRowCount));
        OnPropertyChanged(nameof(DocumentScrollMaximum));
        OnPropertyChanged(nameof(ChangeCount));
        OnPropertyChanged(nameof(SuggestedOutputFileName));
        ApplyRangeEditCommand.NotifyCanExecuteChanged();
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
        RequestSaveCommand.NotifyCanExecuteChanged();
        FindAsciiCommand.NotifyCanExecuteChanged();
        ClearCommand.NotifyCanExecuteChanged();
    }

}

internal sealed record HexEditorByteEditRequest(long Address, string Value);
