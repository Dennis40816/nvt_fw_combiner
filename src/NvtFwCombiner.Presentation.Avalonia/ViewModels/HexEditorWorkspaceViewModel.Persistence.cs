using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.HexEditor;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class HexEditorWorkspaceViewModel
{
    private long _loadGeneration;
    private long _sourceSelectionGeneration;
    private long _saveOperationGeneration;
    private RawBinaryEditorFileResult? _publishedLoad;
    private int _fileOperationCount;
    private readonly PendingOperations _saves = new();

    internal Task WhenSavesIdleAsync()
    {
        return _saves.WhenIdleAsync();
    }

    public bool HasSelectedFile { get; private set; }

    /// <summary>
    /// Optional host confirmation for discarding unsaved edits. A missing host allows the operation.
    /// The shell asks with the HexEditorDiscard resources and returns false to keep the current document.
    /// </summary>
    public Func<Task<bool>>? ConfirmDiscardChangesAsync { get; set; }

    private bool CanClear => HasDocument && _fileOperationCount == 0;

    internal Task<bool> CanDiscardChangesAsync()
    {
        return HasUnsavedChanges && ConfirmDiscardChangesAsync is { } confirm
            ? confirm()
            : Task.FromResult(true);
    }

    [RelayCommand(CanExecute = nameof(CanClear))]
    private async Task ClearAsync()
    {
        if (!CanClear)
        {
            return;
        }

        long selectionGeneration = BeginSourceSelection();
        if (!await CanDiscardChangesAsync() || !CanClear ||
            selectionGeneration != Volatile.Read(ref _sourceSelectionGeneration))
        {
            return;
        }

        FindAsciiCommand.Cancel();
        _editor = new RawBinaryEditorSession();
        _files = _fileSessions.Create(_editor);
        _publishedLoad = null;
        ResetDocumentPresentation(null, _editor.State);
    }

    internal long BeginSourceSelection()
    {
        return Interlocked.Increment(ref _sourceSelectionGeneration);
    }

    internal Task LoadFromSelectionAsync(
        long selectionGeneration,
        string path,
        CancellationToken cancellationToken = default)
    {
        return selectionGeneration == Volatile.Read(ref _sourceSelectionGeneration)
            ? LoadAsync(path, cancellationToken)
            : Task.CompletedTask;
    }

    public async Task LoadAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        long selectionGeneration = BeginSourceSelection();
        if (!await CanDiscardChangesAsync() ||
            selectionGeneration != Volatile.Read(ref _sourceSelectionGeneration))
        {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();
        long generation = Interlocked.Increment(ref _loadGeneration);
        HasSelectedFile = true;
        FindAsciiCommand.Cancel();
        _fileOperationCount++;
        ClearCommand.NotifyCanExecuteChanged();

        RawBinaryEditorFileResult result;
        try
        {
            result = await _files.LoadAsync(path, cancellationToken);
        }
        finally
        {
            SynchronizeAcceptedLoad();
            // A load that accepted nothing leaves the flag as the current document has it.
            if (generation == Volatile.Read(ref _loadGeneration))
            {
                HasSelectedFile = HasDocument;
                OnPropertyChanged(nameof(HasSelectedFile));
            }
            _fileOperationCount--;
            ClearCommand.NotifyCanExecuteChanged();
        }

        if (generation == Volatile.Read(ref _loadGeneration) && !result.Succeeded)
        {
            ShowFileFailure(result, path, isSave: false);
        }
    }

    private void SynchronizeAcceptedLoad()
    {
        RawBinaryEditorFileResult? result = _files.AcceptedLoad;
        if (result is null || ReferenceEquals(result, _publishedLoad))
        {
            return;
        }
        if (!result.Succeeded || result.State is null || string.IsNullOrWhiteSpace(result.Path))
        {
            throw new InvalidOperationException("Accepted Hex load must contain a successful document receipt.");
        }
        _publishedLoad = result;
        ResetDocumentPresentation(result.Path, result.State);
    }

    private void ResetDocumentPresentation(string? sourcePath, RawBinaryEditorState state)
    {
        HasSelectedFile = state.HasDocument;
        OnPropertyChanged(nameof(HasSelectedFile));
        IsSaveConfirmationOpen = false;
        if (IsInlineEditActive || !state.HasDocument)
        {
            ActiveInlineEditAddress = null;
            SetTextEntryFocused(false);
        }
        SourcePath = sourcePath;
        ViewportAddress = "0x000000";
        SearchResult = null;
        AsciiSearchText = string.Empty;
        RangeStartAddress = "0x000000";
        RangeEndAddress = "0x000000";
        RangeValue = string.Empty;
        UpdateSelection(null);
        UpdateState(state);
        _selectedChangedRangeIndex = -1;
        HistoryFeedbackAddresses = [];
        OnPropertyChanged(nameof(HistoryFeedbackAddresses));
        ClearEditFeedback();
        CancelInsertBytes();
        if (!state.HasDocument)
        {
            IsOriginalRowsVisible = false;
            IsFillModeSelected = false;
            _insertAnchor = 0;
            InsertBeforeSelectedByte = true;
            InsertByteCount = 1;
            OnPropertyChanged(nameof(InsertTargetAddress));
            OnPropertyChanged(nameof(InsertBytesPromptTitle));
            HistoryFeedbackVersion = 0;
            OnPropertyChanged(nameof(HistoryFeedbackVersion));
        }
        RefreshChangeTracking();
        ViewportStartRow = 0;
        RefreshViewportSnapshot();
        EditorStatus = HasDocument ? CreateReadyStatus() : Text.HexEditorSourceEmptyDetail;
    }

    /// <summary>Exports the current memory work buffer as a new BIN and never overwrites the opened source BIN.</summary>
    public async Task SaveAsAsync(string outputPath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        if (!CanSave)
        {
            return;
        }

        using IDisposable save = _saves.Begin();
        long documentGeneration = _documentGeneration;
        long operationGeneration = checked(++_saveOperationGeneration);
        _fileOperationCount++;
        ClearCommand.NotifyCanExecuteChanged();
        try
        {
            RawBinaryEditorFileResult result = await _files.SaveAsAsync(outputPath, cancellationToken);
            if (operationGeneration != _saveOperationGeneration)
            {
                return;
            }
            if (!result.Succeeded || result.State is null || string.IsNullOrWhiteSpace(result.Path))
            {
                ShowFileFailure(result, outputPath, isSave: true);
                return;
            }

            if (documentGeneration != _documentGeneration)
            {
                return;
            }

            UpdateState(result.State);
            EditorStatus = string.Format(
                CultureInfo.InvariantCulture,
                Text.HexEditorSaveCompletedDetail,
                FirmwarePathDisplay.Normalize(result.Path));
        }
        finally
        {
            _fileOperationCount--;
            ClearCommand.NotifyCanExecuteChanged();
        }
    }
}
