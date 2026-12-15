using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Authoring;

/// <summary>Source kind accepted by General Merge authoring.</summary>
public enum GeneralMappingSourceKind
{
    /// <summary>Bytes come from one caller-selected file or artifact binding.</summary>
    FileArtifact,
}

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
/// Immutable source identity for one General mapping row. The Application
/// retains selected file references and stamps, never filesystem bytes.
/// </summary>
public sealed record GeneralMappingSource
{
    private GeneralMappingSource(
        string reference,
        FileStamp? acceptedFileStamp)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reference);
        Reference = reference;
        AcceptedFileStamp = acceptedFileStamp;
    }

    /// <summary>Closed source kind used by adapters and compilers.</summary>
    public GeneralMappingSourceKind Kind { get; } = GeneralMappingSourceKind.FileArtifact;

    /// <summary>Opaque selected-file reference.</summary>
    public string Reference { get; }

    /// <summary>
    /// Accepted complete-file content identity. Null means the selected file
    /// still requires explicit inspection.
    /// </summary>
    public FileStamp? AcceptedFileStamp { get; }

    /// <summary>Creates one file-backed source reference.</summary>
    public static GeneralMappingSource File(
        string reference,
        FileStamp? acceptedFileStamp = null)
    {
        return new GeneralMappingSource(
            reference,
            acceptedFileStamp);
    }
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
        ExplicitMappingOperationKind operationKind,
        GeneralMappingSource source,
        ByteRange sourceRange,
        string targetAddressSpaceId,
        ByteRange targetRange,
        OverlapPolicy overlapPolicy,
        int alignment,
        string reason,
        string? targetRegionId = null,
        OperationProvenance? provenance = null,
        GeneralMappingFileRangePreset? fileRangePreset = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mappingId);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetAddressSpaceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        if (!Enum.IsDefined(operationKind))
        {
            throw new ArgumentOutOfRangeException(
                nameof(operationKind),
                operationKind,
                "Unknown explicit mapping operation kind.");
        }

        if (!Enum.IsDefined(overlapPolicy))
        {
            throw new ArgumentOutOfRangeException(
                nameof(overlapPolicy),
                overlapPolicy,
                "Unknown mapping overlap policy.");
        }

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

        GeneralMappingFileRangePreset effectiveFileRangePreset = fileRangePreset ??
            (sourceRange.Start == 0
                ? GeneralMappingFileRangePreset.FromFileStart
                : GeneralMappingFileRangePreset.SourceSlice);
        if (effectiveFileRangePreset ==
                GeneralMappingFileRangePreset.FromFileStart &&
            sourceRange.Start != 0)
        {
            throw new ArgumentException(
                "From File Start requires source start zero.",
                nameof(fileRangePreset));
        }

        MappingId = mappingId;
        OperationKind = operationKind;
        Source = source;
        SourceRange = sourceRange;
        TargetAddressSpaceId = targetAddressSpaceId;
        TargetRegionId = string.IsNullOrWhiteSpace(targetRegionId)
            ? null
            : targetRegionId;
        TargetRange = targetRange;
        OverlapPolicy = overlapPolicy;
        Alignment = alignment;
        Reason = reason;
        Provenance = provenance ??
            OperationProvenance.RuntimeGeneralMapping(mappingId);
        FileRangePreset = effectiveFileRangePreset;
    }

    /// <summary>Stable operation/mapping identity.</summary>
    public string MappingId { get; }

    /// <summary>Normal composition operation selected by the workflow.</summary>
    public ExplicitMappingOperationKind OperationKind { get; }

    /// <summary>Typed source role and immutable source reference.</summary>
    public GeneralMappingSource Source { get; }

    /// <summary>Half-open source range.</summary>
    public ByteRange SourceRange { get; }

    /// <summary>Named target address space.</summary>
    public string TargetAddressSpaceId { get; }

    /// <summary>Optional canonical target-region reference.</summary>
    public string? TargetRegionId { get; }

    /// <summary>Half-open target range.</summary>
    public ByteRange TargetRange { get; }

    /// <summary>Declared overlap policy preserved through compilation.</summary>
    public OverlapPolicy OverlapPolicy { get; }

    /// <summary>Required target alignment.</summary>
    public int Alignment { get; }

    /// <summary>Reviewable reason for this explicit mapping.</summary>
    public string Reason { get; }

    /// <summary>Traceable mapping or saved-rule origin.</summary>
    public OperationProvenance Provenance { get; }

    /// <summary>
    /// Authoring preset inferred from the concrete source start. Both presets
    /// compile through this row's same explicit operation.
    /// </summary>
    public GeneralMappingFileRangePreset? FileRangePreset { get; }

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
            TargetAddressSpaceId,
            TargetRange,
            OverlapPolicy,
            Alignment,
            Reason,
            targetRegionId: null,
            provenance: Provenance);
    }

    /// <summary>Returns this row bound to one accepted complete-file stamp.</summary>
    public GeneralMappingDraftRow WithAcceptedFileStamp(FileStamp fileStamp)
    {
        return new GeneralMappingDraftRow(
            MappingId,
            OperationKind,
            GeneralMappingSource.File(Source.Reference, fileStamp),
            SourceRange,
            TargetAddressSpaceId,
            TargetRange,
            OverlapPolicy,
            Alignment,
            Reason,
            TargetRegionId,
            Provenance,
            FileRangePreset);
    }

    /// <summary>Returns this row rebound to a selected file pending inspection.</summary>
    public GeneralMappingDraftRow RebindSelectedFile(string selectedPath)
    {
        return new GeneralMappingDraftRow(
            MappingId,
            OperationKind,
            GeneralMappingSource.File(selectedPath),
            SourceRange,
            TargetAddressSpaceId,
            TargetRange,
            OverlapPolicy,
            Alignment,
            Reason,
            TargetRegionId,
            Provenance,
            FileRangePreset);
    }

    internal GeneralMappingDraftRow WithLength(long length)
    {
        return new GeneralMappingDraftRow(
            MappingId,
            OperationKind,
            Source,
            new ByteRange(SourceRange.Start, length),
            TargetAddressSpaceId,
            new ByteRange(TargetRange.Start, length),
            OverlapPolicy,
            Alignment,
            Reason,
            TargetRegionId,
            Provenance,
            FileRangePreset);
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
            selected.Source.Kind == GeneralMappingSourceKind.FileArtifact &&
            selected.FileRangePreset ==
                GeneralMappingFileRangePreset.FromFileStart &&
            selected.Source.AcceptedFileStamp is { } accepted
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
        return StringComparer.Ordinal.Equals(left.MappingId, right.MappingId) &&
            left.OperationKind == right.OperationKind &&
            (!includeFileIdentity ||
                StringComparer.Ordinal.Equals(left.Source.Reference, right.Source.Reference)) &&
            (!includeFileIdentity ||
                left.Source.AcceptedFileStamp == right.Source.AcceptedFileStamp) &&
            left.SourceRange == right.SourceRange &&
            StringComparer.Ordinal.Equals(
                left.TargetAddressSpaceId,
                right.TargetAddressSpaceId) &&
            StringComparer.Ordinal.Equals(left.TargetRegionId, right.TargetRegionId) &&
            left.TargetRange == right.TargetRange &&
            left.OverlapPolicy == right.OverlapPolicy &&
            left.Alignment == right.Alignment &&
            StringComparer.Ordinal.Equals(left.Reason, right.Reason) &&
            HasSameProvenance(left.Provenance, right.Provenance) &&
            left.FileRangePreset == right.FileRangePreset;
    }

    private static bool HasSameProvenance(
        OperationProvenance? left,
        OperationProvenance? right)
    {
        return left is null
            ? right is null
            : right is not null &&
                StringComparer.Ordinal.Equals(left.Kind, right.Kind) &&
                StringComparer.Ordinal.Equals(left.SourceId, right.SourceId) &&
                StringComparer.Ordinal.Equals(left.SourceVersion, right.SourceVersion);
    }
}
