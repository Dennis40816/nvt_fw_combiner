using Nvt.Core.Avalonia.ReportList;
using NvtFwCombiner.Application.HexEditor;
using NvtFwCombiner.Presentation.Avalonia.HexViewport;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Clearing and replacing a raw BIN share the unsaved-edit decision.</summary>
public sealed class HexEditorClearDiscardTests
{
    private static readonly byte[] SourceBytes = [0x10];
    private static readonly byte[] ReplacementBytes = [0x20];
    private static readonly byte[] ReloadedOutput = [0xFF, 0x45, 0x58, 0x54];

    /// <summary>Clear cannot run before a document is loaded.</summary>
    [Fact]
    public async Task ClearWithoutDocumentIsDisabled()
    {
        var editor = new HexEditorWorkspaceViewModel(
            ShellTextResources.For(ShellLanguage.English),
            PresentationTestHost.CreateRawBinaryEditorFileSessionFactory());
        Assert.False(editor.ClearCommand.CanExecute(null));

        await editor.ClearCommand.ExecuteAsync(null);

        Assert.False(editor.HasDocument);
        Assert.False(editor.HasSelectedFile);
    }

    /// <summary>Clear removes document state, history, search, selection and open editing prompts.</summary>
    [Fact]
    public async Task ClearRestoresEmptyStateAndSupportsAnotherDocument()
    {
        using var workspace = TempWorkspace.Create("hex-clear-empty");
        string source = workspace.Write("source.bin", "NVT NVT"u8.ToArray());
        var editor = new HexEditorWorkspaceViewModel(
            ShellTextResources.For(ShellLanguage.English),
            PresentationTestHost.CreateRawBinaryEditorFileSessionFactory());
        await editor.LoadAsync(source, TestContext.Current.CancellationToken);
        editor.SetByteToFfCommand.Execute(6L);
        editor.UndoCommand.Execute(null);
        editor.RedoCommand.Execute(null);
        Assert.NotEmpty(editor.HistoryFeedbackAddresses);
        editor.AsciiSearchText = "NVT";
        await editor.FindAsciiCommand.ExecuteAsync(null);
        Assert.True(editor.HasAsciiSearchResults);
        editor.IsOriginalRowsVisible = true;
        editor.IsFillModeSelected = true;
        editor.RangeValue = "FF";
        editor.RequestInsertBytesAfterCommand.Execute(6L);
        editor.BeginByteEditCommand.Execute(0L);
        editor.SetTextEntryFocused(true);
        editor.RequestSaveCommand.Execute(null);
        Assert.True(editor.ClearCommand.CanExecute(null));

        await editor.ClearCommand.ExecuteAsync(null);

        Assert.False(editor.HasDocument);
        Assert.False(editor.HasSelectedFile);
        Assert.Null(editor.SourcePath);
        Assert.Empty(editor.SourcePathDisplay);
        Assert.Equal(editor.Text.NoBinSelectedLabel, editor.SourceName);
        Assert.Equal(editor.Text.HexEditorSourceEmptyDetail, editor.EditorStatus);
        Assert.Equal("edited.bin", editor.SuggestedOutputFileName);
        Assert.False(editor.HasUnsavedChanges);
        Assert.False(editor.CanSave);
        Assert.False(editor.HasChangedBlocks);
        Assert.Equal(0, editor.ChangeCount);
        Assert.Equal(0, editor.TotalRowCount);
        Assert.Equal(0, editor.ViewportStartRow);
        Assert.Equal(0, editor.DocumentScrollMaximum);
        Assert.Empty(editor.ViewportSnapshot.Rows);
        Assert.Equal(0, editor.ViewportSnapshot.DocumentLength);
        Assert.Null(editor.ViewportSnapshot.SelectedAddress);
        Assert.Null(editor.SelectedByteAddress);
        Assert.All(editor.ColumnHeaders, column => Assert.False(column.IsSelected));
        Assert.False(editor.IsInlineEditActive);
        Assert.False(editor.IsTextEntryFocused);
        Assert.False(editor.IsSaveConfirmationOpen);
        Assert.False(editor.IsInsertBytesPromptOpen);
        Assert.Equal("0x000000", editor.InsertTargetAddress);
        Assert.Equal(editor.Text.HexEditorInsertBytesBeforeTitle, editor.InsertBytesPromptTitle);
        Assert.Equal(1, editor.InsertByteCount);
        Assert.False(editor.IsOriginalRowsVisible);
        Assert.False(editor.IsFillModeSelected);
        Assert.False(editor.HasEditFeedback);
        Assert.False(editor.HasAsciiSearchResults);
        Assert.Empty(editor.AsciiSearchText);
        Assert.Empty(editor.AsciiSearchResultLabel);
        Assert.Equal("0x000000", editor.ViewportAddress);
        Assert.Equal("0x000000", editor.RangeStartAddress);
        Assert.Equal("0x000000", editor.RangeEndAddress);
        Assert.Empty(editor.RangeValue);
        Assert.Empty(editor.HistoryFeedbackAddresses);
        Assert.Equal(0, editor.HistoryFeedbackVersion);
        Assert.False(editor.UndoCommand.CanExecute(null));
        Assert.False(editor.RedoCommand.CanExecute(null));
        Assert.False(editor.ClearCommand.CanExecute(null));

        string next = workspace.Write("next.bin", "NEXT"u8.ToArray());
        await editor.LoadAsync(next, TestContext.Current.CancellationToken);
        editor.AsciiSearchText = "NEXT";
        await editor.FindAsciiCommand.ExecuteAsync(null);
        Assert.True(editor.HasAsciiSearchResults);
        Assert.Equal("0x000000", editor.SelectedByteAddress);
        editor.SetByteToFfCommand.Execute(0L);
        string output = workspace.PathFor("next-edited.bin");
        await editor.SaveAsAsync(output, TestContext.Current.CancellationToken);
        Assert.Equal(ReloadedOutput, File.ReadAllBytes(output));
    }

    /// <summary>A copy that was just exported is not unsaved work; a later edit is.</summary>
    [Fact]
    public async Task ClearAfterSaveAsAsksOnlyForEditsMadeAfterTheExport()
    {
        using var workspace = TempWorkspace.Create("hex-saveas-then-clear");
        string source = workspace.Write("source.bin", [0x10, 0x20]);
        int questions = 0;
        var editor = new HexEditorWorkspaceViewModel(
            ShellTextResources.For(ShellLanguage.English),
            PresentationTestHost.CreateRawBinaryEditorFileSessionFactory())
        {
            ConfirmDiscardChangesAsync = () =>
            {
                questions++;
                return Task.FromResult(false);
            },
        };
        await editor.LoadAsync(source, TestContext.Current.CancellationToken);
        editor.SetByteToFfCommand.Execute(0L);
        await editor.SaveAsAsync(workspace.PathFor("saved.bin"), TestContext.Current.CancellationToken);

        Assert.False(editor.HasUnsavedChanges);
        await editor.ClearCommand.ExecuteAsync(null);
        Assert.Equal(0, questions);
        Assert.False(editor.HasDocument);

        await editor.LoadAsync(source, TestContext.Current.CancellationToken);
        editor.SetByteToFfCommand.Execute(0L);
        await editor.SaveAsAsync(workspace.PathFor("saved-2.bin"), TestContext.Current.CancellationToken);
        editor.SetByteToFfCommand.Execute(1L);
        Assert.True(editor.HasUnsavedChanges);
        await editor.ClearCommand.ExecuteAsync(null);
        Assert.Equal(1, questions);
        Assert.True(editor.HasDocument);
    }

    /// <summary>Undo and redo back to the exported buffer, and a repeated search, keep the saved state.</summary>
    [Fact]
    public async Task ExportedBufferStaysSavedAfterUndoRedoAndRepeatedSearch()
    {
        using var workspace = TempWorkspace.Create("hex-saveas-undo-search");
        string source = workspace.Write("source.bin", "ABCD"u8.ToArray());
        var editor = new HexEditorWorkspaceViewModel(
            ShellTextResources.For(ShellLanguage.English),
            PresentationTestHost.CreateRawBinaryEditorFileSessionFactory());
        await editor.LoadAsync(source, TestContext.Current.CancellationToken);
        editor.SetByteToFfCommand.Execute(0L);
        editor.AsciiSearchText = "BC";
        await editor.FindAsciiCommand.ExecuteAsync(null);
        await editor.SaveAsAsync(workspace.PathFor("saved.bin"), TestContext.Current.CancellationToken);
        Assert.False(editor.HasUnsavedChanges);

        await editor.FindAsciiCommand.ExecuteAsync(null);
        Assert.False(editor.HasUnsavedChanges);

        editor.UndoCommand.Execute(null);
        Assert.False(editor.HasUnsavedChanges);
        editor.RedoCommand.Execute(null);
        Assert.False(editor.HasUnsavedChanges);

        editor.UndoCommand.Execute(null);
        editor.SetByteToFfCommand.Execute(1L);
        Assert.True(editor.HasUnsavedChanges);
    }

    /// <summary>Clean documents skip confirmation for direct loads, picker results and Clear.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task CleanReplacementAndClearDoNotAsk(bool clear, bool fromSelection)
    {
        using var workspace = TempWorkspace.Create("hex-clean-discard");
        string source = workspace.Write("source.bin", SourceBytes);
        string next = workspace.Write("next.bin", ReplacementBytes);
        int questions = 0;
        var editor = new HexEditorWorkspaceViewModel(
            ShellTextResources.For(ShellLanguage.English),
            PresentationTestHost.CreateRawBinaryEditorFileSessionFactory())
        {
            ConfirmDiscardChangesAsync = () =>
            {
                questions++;
                return Task.FromResult(false);
            },
        };
        await editor.LoadAsync(source, TestContext.Current.CancellationToken);

        await ChangeDocumentAsync(editor, next, clear, fromSelection);

        Assert.Equal(0, questions);
        Assert.Equal(!clear, editor.HasDocument);
        Assert.Equal(clear ? null : next, editor.SourcePath);
    }

    /// <summary>Keeping edits preserves the full view; discarding permits the requested change.</summary>
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    public async Task DirtyReplacementAndClearHonorTheDecision(bool clear, bool fromSelection, bool discard)
    {
        using var workspace = TempWorkspace.Create("hex-dirty-discard");
        string source = workspace.Write("source.bin", "NVT"u8.ToArray());
        string next = workspace.Write("next.bin", ReplacementBytes);
        var editor = new HexEditorWorkspaceViewModel(
            ShellTextResources.For(ShellLanguage.English),
            PresentationTestHost.CreateRawBinaryEditorFileSessionFactory());
        await editor.LoadAsync(source, TestContext.Current.CancellationToken);
        editor.SetByteToFfCommand.Execute(2L);
        editor.AsciiSearchText = "N";
        await editor.FindAsciiCommand.ExecuteAsync(null);
        HexViewportSnapshot snapshot = editor.ViewportSnapshot;
        ReportWindowedListViewModel changedBlocks = editor.ChangedBlockPage;
        string status = editor.EditorStatus;
        string rangeStart = editor.RangeStartAddress;
        string rangeEnd = editor.RangeEndAddress;
        var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        int questions = 0;
        editor.ConfirmDiscardChangesAsync = () =>
        {
            questions++;
            return answer.Task;
        };

        Task changing = ChangeDocumentAsync(editor, next, clear, fromSelection);
        Assert.Equal(1, questions);
        Assert.False(changing.IsCompleted);
        Assert.Equal(source, editor.SourcePath);
        Assert.Same(snapshot, editor.ViewportSnapshot);
        answer.SetResult(discard);
        await changing;

        if (discard)
        {
            Assert.False(editor.HasUnsavedChanges);
            Assert.False(editor.HasChangedBlocks);
            Assert.Equal(0, editor.ChangeCount);
            Assert.Equal(!clear, editor.HasDocument);
            Assert.Equal(clear ? null : next, editor.SourcePath);
            if (!clear)
            {
                Assert.Equal((byte)0x20, Assert.Single(Assert.Single(editor.ViewportSnapshot.Rows).Cells).PrimaryValue);
            }
        }
        else
        {
            Assert.Equal(source, editor.SourcePath);
            Assert.Same(snapshot, editor.ViewportSnapshot);
            Assert.Same(changedBlocks, editor.ChangedBlockPage);
            Assert.Equal(status, editor.EditorStatus);
            Assert.Equal(rangeStart, editor.RangeStartAddress);
            Assert.Equal(rangeEnd, editor.RangeEndAddress);
            Assert.True(editor.HasAsciiSearchResults);
            Assert.True(editor.HasUnsavedChanges);
            Assert.True(editor.HasChangedBlocks);
            Assert.Equal(1, editor.ChangeCount);
            Assert.True(editor.UndoCommand.CanExecute(null));
            Assert.Equal((byte)0xFF, editor.ViewportSnapshot.Rows[0].Cells[2].PrimaryValue);
        }
    }

    /// <summary>Undoing all differences skips confirmation even though redo history remains.</summary>
    [Fact]
    public async Task RevertedChangesDoNotAskEvenWhenRedoHistoryRemains()
    {
        using var workspace = TempWorkspace.Create("hex-reverted-discard");
        string source = workspace.Write("source.bin", SourceBytes);
        var editor = new HexEditorWorkspaceViewModel(
            ShellTextResources.For(ShellLanguage.English),
            PresentationTestHost.CreateRawBinaryEditorFileSessionFactory());
        await editor.LoadAsync(source, TestContext.Current.CancellationToken);
        editor.SetByteToFfCommand.Execute(0L);
        editor.UndoCommand.Execute(null);
        Assert.True(editor.RedoCommand.CanExecute(null));
        Assert.False(editor.HasUnsavedChanges);
        editor.ConfirmDiscardChangesAsync = () => throw new InvalidOperationException("Clean documents must not ask.");

        await editor.ClearCommand.ExecuteAsync(null);

        Assert.False(editor.HasDocument);
    }

    /// <summary>Clear stays disabled until every in-flight load or save finishes.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ClearIsDisabledDuringFileOperations(bool saving)
    {
        using var workspace = TempWorkspace.Create("hex-clear-busy");
        string source = workspace.Write("source.bin", SourceBytes);
        var files = new DelayedFiles();
        var editor = new HexEditorWorkspaceViewModel(ShellTextResources.For(ShellLanguage.English), files);
        await editor.LoadAsync(source, TestContext.Current.CancellationToken);
        editor.SetByteToFfCommand.Execute(0L);
        files.Delay = true;
        int notifications = 0;
        editor.ClearCommand.CanExecuteChanged += (_, _) => notifications++;

        Task operation = saving
            ? editor.SaveAsAsync(workspace.PathFor("saved.bin"), TestContext.Current.CancellationToken)
            : editor.LoadAsync(source, TestContext.Current.CancellationToken);
        Assert.False(operation.IsCompleted);
        Assert.False(editor.ClearCommand.CanExecute(null));
        await editor.ClearCommand.ExecuteAsync(null);
        Assert.Equal(source, editor.SourcePath);
        Assert.True(editor.HasDocument);
        files.Release.SetResult();
        await operation;

        Assert.True(editor.ClearCommand.CanExecute(null));
        Assert.True(notifications >= 2);
    }

    private static Task ChangeDocumentAsync(HexEditorWorkspaceViewModel editor, string path, bool clear, bool fromSelection)
    {
        return clear
            ? editor.ClearCommand.ExecuteAsync(null)
            : fromSelection
                ? editor.LoadFromSelectionAsync(editor.BeginSourceSelection(), path, TestContext.Current.CancellationToken)
                : editor.LoadAsync(path, TestContext.Current.CancellationToken);
    }

    private sealed class DelayedFiles : IRawBinaryEditorFileSessionFactory, IRawBinaryEditorFileSession
    {
        private IRawBinaryEditorFileSession _inner = null!;
        internal bool Delay { get; set; }
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public string? SourcePath => _inner.SourcePath;
        public RawBinaryEditorFileResult? AcceptedLoad => _inner.AcceptedLoad;
        public string SuggestedOutputFileName => _inner.SuggestedOutputFileName;

        public IRawBinaryEditorFileSession Create(RawBinaryEditorSession editor)
        {
            ArgumentNullException.ThrowIfNull(editor);
            _inner = PresentationTestHost.CreateRawBinaryEditorFileSessionFactory().Create(editor);
            return this;
        }

        public async Task<RawBinaryEditorFileResult> LoadAsync(string sourcePath, CancellationToken cancellationToken = default)
        {
            if (Delay) { await Release.Task.WaitAsync(cancellationToken); }
            return await _inner.LoadAsync(sourcePath, cancellationToken);
        }

        public Task<RawBinaryEditorSearchResult> FindAsciiAsync(string text, long startOffset, CancellationToken cancellationToken = default)
        {
            return _inner.FindAsciiAsync(text, startOffset, cancellationToken);
        }

        public async Task<RawBinaryEditorFileResult> SaveAsAsync(string outputPath, CancellationToken cancellationToken = default)
        {
            if (Delay) { await Release.Task.WaitAsync(cancellationToken); }
            return await _inner.SaveAsAsync(outputPath, cancellationToken);
        }
    }
}
