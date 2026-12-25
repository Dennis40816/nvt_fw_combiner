using NvtFwCombiner.Application.HexEditor;
using NvtFwCombiner.Application.Ports;

namespace NvtFwCombiner.Infrastructure.Files;

/// <summary>
/// Host-owned file adapter for an application-owned raw-BIN memory editor. It performs source
/// loading, defensive-snapshot search scheduling, and atomic export without forwarding edits.
/// </summary>
public sealed class RawBinaryEditorFileSession : IRawBinaryEditorFileSession
{
    private readonly RawBinaryEditorSession _editor;
    private readonly Func<string, CancellationToken, ValueTask<ReadOnlyMemory<byte>>> _readFile;
    private readonly Lock _loadGate = new();
    private long _loadGeneration;
    private RawBinaryEditorFileResult? _acceptedLoad;
    private readonly Func<byte[], RawBinaryEditorState, string, long, CancellationToken, RawBinaryEditorSearchResult>
        _asciiSearch;
    private AsciiSearchSnapshot? _asciiSearchSnapshot;
    private int _asciiSearchSnapshotCaptureCount;

    internal RawBinaryEditorFileSession(
        RawBinaryEditorSession editor,
        Func<byte[], RawBinaryEditorState, string, long, CancellationToken, RawBinaryEditorSearchResult> asciiSearch,
        Func<string, CancellationToken, ValueTask<ReadOnlyMemory<byte>>>? readFile = null)
    {
        _editor = editor ?? throw new ArgumentNullException(nameof(editor));
        _asciiSearch = asciiSearch ?? throw new ArgumentNullException(nameof(asciiSearch));
        _readFile = readFile ?? ReadFileAsync;
    }

    internal int AsciiSearchSnapshotCaptureCount => Volatile.Read(ref _asciiSearchSnapshotCaptureCount);

    /// <summary>Creates a file adapter for one application-owned memory editor.</summary>
    public RawBinaryEditorFileSession(RawBinaryEditorSession editor)
        : this(
            editor,
            static (snapshot, state, text, startOffset, cancellationToken) =>
                RawBinaryEditorSearch.Find(snapshot, state, text, startOffset, cancellationToken))
    {
    }

    /// <summary>Gets the normalized source path of the currently loaded document.</summary>
    public string? SourcePath => AcceptedLoad?.Path;

    /// <inheritdoc />
    public RawBinaryEditorFileResult? AcceptedLoad => Volatile.Read(ref _acceptedLoad);

    /// <summary>Gets the suggested, non-destructive output file name for the loaded document.</summary>
    public string SuggestedOutputFileName => string.IsNullOrWhiteSpace(SourcePath)
        ? "edited.bin"
        : $"{Path.GetFileNameWithoutExtension(SourcePath)}-edited{Path.GetExtension(SourcePath)}";

    /// <summary>Reads a source BIN once through the file adapter and starts a fresh in-memory session.</summary>
    public async Task<RawBinaryEditorFileResult> LoadAsync(
        string sourcePath,
        CancellationToken cancellationToken = default)
    {
        long generation;
        long revision;
        lock (_loadGate)
        {
            generation = ++_loadGeneration;
            revision = _editor.WorkingRevision;
        }

        if (string.IsNullOrWhiteSpace(sourcePath))
        {
            return RawBinaryEditorFileResult.Failure("Select a BIN file to open in Hex Editor.");
        }

        try
        {
            string fullPath = Path.GetFullPath(sourcePath);
            string? directory = Path.GetDirectoryName(fullPath);
            if (string.IsNullOrWhiteSpace(directory))
            {
                return RawBinaryEditorFileResult.Failure("The selected BIN path has no usable parent folder.");
            }

            if (new FileInfo(fullPath).Length > RawBinaryEditorSession.MaximumDocumentLength)
            {
                return RawBinaryEditorFileResult.Failure(
                    $"The selected BIN exceeds the {RawBinaryEditorSession.MaximumDocumentLength} byte Hex Editor limit.");
            }

            // Resume on the caller's context because editor commands do not take the load lock.
            ReadOnlyMemory<byte> bytes = await _readFile(fullPath, cancellationToken).ConfigureAwait(true);
            lock (_loadGate)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (generation != _loadGeneration)
                {
                    return RawBinaryEditorFileResult.Failure("A newer BIN selection superseded this read.");
                }

                if (revision != _editor.WorkingRevision)
                {
                    return RawBinaryEditorFileResult.Failure("The raw-BIN document changed during the read.");
                }

                _asciiSearchSnapshot = null;
                var accepted = RawBinaryEditorFileResult.Success(fullPath, _editor.Load(bytes.Span));
                Volatile.Write(ref _acceptedLoad, accepted);
                return accepted;
            }
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return RawBinaryEditorFileResult.Failure("The selected BIN could not be opened.");
        }
    }

    private static ValueTask<ReadOnlyMemory<byte>> ReadFileAsync(string path, CancellationToken cancellationToken)
    {
        var reader = new FileArtifactReader([Path.GetDirectoryName(path)!]);
        return reader.ReadAsync(path, cancellationToken);
    }

    /// <summary>
    /// Finds printable ASCII on a defensive memory snapshot so large searches do not block the UI
    /// or race a later editor mutation.
    /// </summary>
    public async Task<RawBinaryEditorSearchResult> FindAsciiAsync(
        string text,
        long startOffset,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        RawBinaryEditorState state = _editor.State;
        if (!state.HasDocument)
        {
            return new RawBinaryEditorSearchResult(state, [], Issue: new RawBinaryEditorIssue(RawBinaryEditorIssueCode.NoDocument));
        }

        cancellationToken.ThrowIfCancellationRequested();
        long revision = _editor.WorkingRevision;
        AsciiSearchSnapshot? snapshot = _asciiSearchSnapshot;
        if (snapshot is null || snapshot.Revision != revision)
        {
            _ = _editor.TryCopyWorkingBytes(out byte[]? bytes);
            snapshot = _asciiSearchSnapshot = new AsciiSearchSnapshot(bytes!, revision);
            _ = Interlocked.Increment(ref _asciiSearchSnapshotCaptureCount);
        }

        if (snapshot.Cache is { } cache && cache.Text == text &&
            RawBinaryEditorSearch.TrySelectFromAnchoredResult(cache.Result, startOffset, out RawBinaryEditorSearchResult cached))
        {
            ThrowIfAsciiSearchSnapshotInvalidated(snapshot);
            return cached with { State = _editor.State };
        }

        RawBinaryEditorSearchResult result = await Task.Run(
            () =>
            {
                ThrowIfAsciiSearchSnapshotInvalidated(snapshot);
                return _asciiSearch(snapshot.Bytes, state, text, startOffset, cancellationToken);
            },
            cancellationToken).ConfigureAwait(false);
        ThrowIfAsciiSearchSnapshotInvalidated(snapshot);
        if (result.IsAnchored)
        {
            result = result with { Matches = Array.AsReadOnly(result.Matches.ToArray()) };
            snapshot.Cache = new AsciiSearchResultCache(text, result);
        }

        return result;
    }

    private void ThrowIfAsciiSearchSnapshotInvalidated(AsciiSearchSnapshot snapshot)
    {
        if (!ReferenceEquals(snapshot, _asciiSearchSnapshot) || snapshot.Revision != _editor.WorkingRevision)
        {
            throw new OperationCanceledException("The raw-BIN document changed while the ASCII search was running.");
        }
    }

    private sealed record AsciiSearchResultCache(string Text, RawBinaryEditorSearchResult Result);

    private sealed record AsciiSearchSnapshot(byte[] Bytes, long Revision)
    {
        public volatile AsciiSearchResultCache? Cache;
    }

    /// <summary>
    /// Exports the current memory buffer through the atomic writer. The loaded source path is never
    /// a valid output target, and output files are never overwritten.
    /// </summary>
    public async Task<RawBinaryEditorFileResult> SaveAsAsync(
        string outputPath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(SourcePath) || !_editor.TryCopyWorkingBytes(out byte[]? bytes))
        {
            return RawBinaryEditorFileResult.Failure("Open a BIN before exporting an edited copy.");
        }

        object exportedPoint = _editor.SavePoint;

        if (string.IsNullOrWhiteSpace(outputPath))
        {
            return RawBinaryEditorFileResult.Failure("Choose a new BIN output path.");
        }

        try
        {
            string fullOutputPath = Path.GetFullPath(outputPath);
            if (string.Equals(fullOutputPath, SourcePath, StringComparison.OrdinalIgnoreCase))
            {
                return RawBinaryEditorFileResult.Failure(
                    "Save As must use a new path; the opened BIN is read-only.",
                    new RawBinaryEditorIssue(RawBinaryEditorIssueCode.SourcePathReadOnly));
            }

            string? outputDirectory = Path.GetDirectoryName(fullOutputPath);
            string outputFileName = Path.GetFileName(fullOutputPath);
            if (string.IsNullOrWhiteSpace(outputDirectory) || string.IsNullOrWhiteSpace(outputFileName))
            {
                return RawBinaryEditorFileResult.Failure("Choose a valid new BIN output path.");
            }

            var writer = new AtomicFileCompositionOutputWriter(outputDirectory);
            (CompositionOutputCommitReceipt? receipt, _) = await writer.CommitAsync(
                    outputFileName,
                    bytes,
                    cancellationToken)
                .ConfigureAwait(false);
            _editor.MarkSaved(exportedPoint);
            return RawBinaryEditorFileResult.Success(receipt!.OutputId, _editor.State);
        }
        catch (IOException) when (File.Exists(outputPath))
        {
            return RawBinaryEditorFileResult.Failure(
                "The output BIN already exists. Choose a new path.",
                new RawBinaryEditorIssue(RawBinaryEditorIssueCode.OutputAlreadyExists));
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return RawBinaryEditorFileResult.Failure("The output BIN was not written. Choose a new writable path that does not already exist.");
        }
    }

}

/// <summary>Creates platform-backed raw-BIN file sessions.</summary>
public sealed class RawBinaryEditorFileSessionFactory : IRawBinaryEditorFileSessionFactory
{
    /// <inheritdoc />
    public IRawBinaryEditorFileSession Create(RawBinaryEditorSession editor)
    {
        return new RawBinaryEditorFileSession(editor);
    }
}
