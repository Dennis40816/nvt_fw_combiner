using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Authoring;

/// <summary>
/// File authoring presets over the same explicit Start + Length operation.
/// They do not introduce execution-time range behavior.
/// </summary>
public enum GeneralMappingFileRangePreset
{
    /// <summary>An explicit, potentially non-zero file source start.</summary>
    SourceSlice,

    /// <summary>Source start is fixed at zero.</summary>
    FromFileStart,
}

/// <summary>
/// One accepted typed General mapping row. Ranges are canonical half-open
/// values; operation order is the row order inside its draft.
/// </summary>
public sealed record GeneralMappingDraftRow
{
    /// <summary>Creates one locally valid typed mapping row.</summary>
    public GeneralMappingDraftRow(
        string mappingId,
        string sourceReference,
        ByteRange sourceRange,
        ByteRange targetRange,
        int alignment,
        string reason,
        OperationProvenance? provenance = null,
        GeneralMappingFileRangePreset? fileRangePreset = null,
        FileStamp? acceptedFileStamp = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mappingId);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceReference);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        if (alignment <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(alignment),
                alignment,
                "Alignment must be positive.");
        }

        if (sourceRange.Length != targetRange.Length)
        {
            throw new ArgumentException(
                "Source and target mapping lengths must match.",
                nameof(targetRange));
        }

        if (targetRange.Start % alignment != 0)
        {
            throw new ArgumentException(
                "Target start must satisfy the mapping alignment.",
                nameof(targetRange));
        }

        FileRangePreset = fileRangePreset ?? (sourceRange.Start == 0
            ? GeneralMappingFileRangePreset.FromFileStart
            : GeneralMappingFileRangePreset.SourceSlice);
        if (FileRangePreset == GeneralMappingFileRangePreset.FromFileStart && sourceRange.Start != 0)
        {
            throw new ArgumentException(
                "From File Start requires source start zero.",
                nameof(fileRangePreset));
        }

        MappingId = mappingId;
        SourceReference = sourceReference;
        AcceptedFileStamp = acceptedFileStamp;
        SourceRange = sourceRange;
        TargetRange = targetRange;
        Alignment = alignment;
        Reason = reason;
        Provenance = provenance ?? OperationProvenance.RuntimeGeneralMapping(mappingId);
    }

    /// <summary>Stable operation/mapping identity.</summary>
    public string MappingId { get; }

    /// <summary>Selected file reference or an unbound Saved Rule slot.</summary>
    public string SourceReference { get; private init; }

    /// <summary>Complete file identity, absent until inspection accepts the selection.</summary>
    public FileStamp? AcceptedFileStamp { get; private init; }

    /// <summary>Half-open source range.</summary>
    public ByteRange SourceRange { get; private init; }

    /// <summary>Half-open target range.</summary>
    public ByteRange TargetRange { get; private init; }

    /// <summary>Required target alignment.</summary>
    public int Alignment { get; }

    /// <summary>Reviewable reason for this explicit mapping.</summary>
    public string Reason { get; }

    /// <summary>Traceable mapping or saved-rule origin.</summary>
    public OperationProvenance Provenance { get; }

    /// <summary>File authoring preset, inferred from the source start when omitted.</summary>
    public GeneralMappingFileRangePreset FileRangePreset { get; }

    /// <summary>
    /// Returns the logical General Merge copy for this row at its zero-based
    /// draft position, reading from the given source address space.
    /// </summary>
    public ExplicitMapping ToGeneralMergeMapping(int index, string addressSpaceId)
    {
        return new ExplicitMapping(
            MappingId,
            100 + (index * 10),
            ExplicitMappingOperationKind.CopyRange,
            addressSpaceId,
            SourceRange,
            CompositionAddressSpaceIds.OutputImage,
            TargetRange,
            OverlapPolicy.Reject,
            Alignment,
            Reason,
            targetRegionId: null,
            provenance: Provenance);
    }

    /// <summary>Returns this row bound to one accepted complete-file stamp.</summary>
    public GeneralMappingDraftRow WithAcceptedFileStamp(FileStamp fileStamp)
    {
        return this with { AcceptedFileStamp = fileStamp };
    }

    /// <summary>Returns this row rebound to a selected file pending inspection.</summary>
    public GeneralMappingDraftRow RebindSelectedFile(string selectedPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(selectedPath);
        return this with { SourceReference = selectedPath, AcceptedFileStamp = null };
    }

    internal GeneralMappingDraftRow WithLength(long length)
    {
        return this with
        {
            SourceRange = new ByteRange(SourceRange.Start, length),
            TargetRange = new ByteRange(TargetRange.Start, length),
        };
    }
}

/// <summary>
/// Deeply immutable typed draft shared by General Merge
/// authoring adapters before validation and compilation.
/// </summary>
public sealed record GeneralMappingDraftState : AuthoringDraftState
{
    private readonly GeneralMappingDraftRow[] _rows;

    /// <summary>Creates one draft with unique stable mapping ids.</summary>
    public GeneralMappingDraftState(
        IEnumerable<GeneralMappingDraftRow> rows)
        : base(AuthoringDraftKind.GeneralMapping)
    {
        ArgumentNullException.ThrowIfNull(rows);
        _rows = [.. rows];
        if (_rows.Any(static row => row is null))
        {
            throw new ArgumentException(
                "General mapping draft rows cannot be null.",
                nameof(rows));
        }

        if (_rows.Select(static row => row.MappingId)
            .Distinct(StringComparer.Ordinal).Count() != _rows.Length)
        {
            throw new ArgumentException(
                "General mapping draft ids must be unique.",
                nameof(rows));
        }

        Rows = Array.AsReadOnly(_rows);
    }

    /// <summary>Ordered typed mapping rows; row order determines operation order.</summary>
    public IReadOnlyList<GeneralMappingDraftRow> Rows { get; }

    /// <summary>Returns true when every ordered mapping value and accepted content identity matches.</summary>
    public bool HasSameValue(GeneralMappingDraftState other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return HasSameRows(other, includeFileIdentity: true);
    }

    /// <summary>
    /// Returns true when both drafts compile the same mapping semantics. Accepted
    /// file paths and stamps are selection evidence and deliberately excluded.
    /// </summary>
    public bool HasSameCompilationInputs(GeneralMappingDraftState other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return HasSameRows(other, includeFileIdentity: false);
    }

    /// <summary>
    /// Materializes the currently accepted full file length into one From File
    /// Start row. Reload never reapplies this helper.
    /// </summary>
    public GeneralMappingDraftState MaterializeFullFileLength(string mappingId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mappingId);
        GeneralMappingDraftRow selected = _rows.SingleOrDefault(row =>
            StringComparer.Ordinal.Equals(row.MappingId, mappingId)) ??
            throw new ArgumentException(
                "The General mapping draft does not contain the requested row.",
                nameof(mappingId));
        FileStamp stamp =
            selected.FileRangePreset == GeneralMappingFileRangePreset.FromFileStart &&
            selected.AcceptedFileStamp is { } accepted
                ? accepted
                : throw new InvalidOperationException(
                    "Use full file length requires an inspected From File Start row.");

        return stamp.AcceptedLength > 0
            ? new GeneralMappingDraftState(
                _rows.Select(row =>
                    ReferenceEquals(row, selected)
                        ? row.WithLength(stamp.AcceptedLength)
                        : row))
            : throw new InvalidOperationException(
                "Use full file length requires a non-empty accepted file.");
    }

    internal override AuthoringDraftState CreateImmutableSnapshot()
    {
        return this;
    }

    internal override bool HasSameValue(AuthoringDraftState other)
    {
        return other is GeneralMappingDraftState mapping && HasSameValue(mapping);
    }

    private bool HasSameRows(
        GeneralMappingDraftState other,
        bool includeFileIdentity)
    {
        return _rows.Length == other._rows.Length &&
            _rows.Zip(other._rows).All(pair =>
                HasSameRow(pair.First, pair.Second, includeFileIdentity));
    }

    private static bool HasSameRow(
        GeneralMappingDraftRow left,
        GeneralMappingDraftRow right,
        bool includeFileIdentity)
    {
        return left.MappingId == right.MappingId &&
            (!includeFileIdentity || (left.SourceReference == right.SourceReference &&
                left.AcceptedFileStamp == right.AcceptedFileStamp)) &&
            left.SourceRange == right.SourceRange &&
            left.TargetRange == right.TargetRange &&
            left.Alignment == right.Alignment &&
            left.Reason == right.Reason &&
            left.Provenance.Kind == right.Provenance.Kind &&
            left.Provenance.SourceId == right.Provenance.SourceId &&
            left.Provenance.SourceVersion == right.Provenance.SourceVersion &&
            left.FileRangePreset == right.FileRangePreset;
    }
}
