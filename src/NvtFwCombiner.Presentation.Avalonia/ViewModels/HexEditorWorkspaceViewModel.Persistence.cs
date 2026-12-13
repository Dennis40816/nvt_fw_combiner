using System.Globalization;
using NvtFwCombiner.Application.HexEditor;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class HexEditorWorkspaceViewModel
{
    private long _loadGeneration;
    private long _sourceSelectionGeneration;
    private long _saveOperationGeneration;
    private RawBinaryEditorFileResult? _publishedLoad;

    public bool HasSelectedFile { get; private set; }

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
        _ = Interlocked.Increment(ref _sourceSelectionGeneration);
        long generation = Interlocked.Increment(ref _loadGeneration);
        HasSelectedFile = true;
        FindAsciiCommand.Cancel();

        RawBinaryEditorFileResult result;
        try
        {
            result = await _files.LoadAsync(path, cancellationToken);
        }
        finally
        {
            SynchronizeAcceptedLoad();
        }

        if (generation == Volatile.Read(ref _loadGeneration) && !result.Succeeded)
        {
            EditorStatus = result.ErrorMessage ?? Text.HexEditorFileOperationFailedDetail;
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
        if (IsInlineEditActive)
        {
            ActiveInlineEditAddress = null;
            SetTextEntryFocused(false);
        }
        SourcePath = result.Path;
        ViewportAddress = "0x000000";
        SearchResult = null;
        AsciiSearchText = string.Empty;
        RangeStartAddress = "0x000000";
        RangeEndAddress = "0x000000";
        RangeValue = string.Empty;
        UpdateSelection(null);
        UpdateState(result.State);
        _selectedChangedRangeIndex = -1;
        HistoryFeedbackAddresses = [];
        OnPropertyChanged(nameof(HistoryFeedbackAddresses));
        ClearEditFeedback();
        CancelInsertBytes();
        RefreshChangeTracking();
        ViewportStartRow = 0;
        RefreshViewportSnapshot();
        EditorStatus = CreateReadyStatus();
    }

    /// <summary>Exports the current memory work buffer as a new BIN and never overwrites the opened source BIN.</summary>
    public async Task SaveAsAsync(string outputPath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        if (!CanSave)
        {
            return;
        }

        long documentGeneration = _documentGeneration;
        long operationGeneration = checked(++_saveOperationGeneration);
        RawBinaryEditorFileResult result = await _files.SaveAsAsync(outputPath, cancellationToken);
        if (documentGeneration != _documentGeneration || operationGeneration != _saveOperationGeneration)
        {
            return;
        }
        if (!result.Succeeded || result.State is null || string.IsNullOrWhiteSpace(result.Path))
        {
            EditorStatus = result.ErrorMessage ?? Text.HexEditorFileOperationFailedDetail;
            return;
        }

        UpdateState(result.State);
        EditorStatus = string.Format(
            CultureInfo.InvariantCulture,
            Text.HexEditorSaveCompletedDetail,
            FirmwarePathDisplay.Normalize(result.Path));
    }
}
