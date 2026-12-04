using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Authoring;

/// <summary>Diagnostic availability, independent of firmware admission and issue severity.</summary>
public enum AuthoringIssueBytesStatus
{
    /// <summary>The requested range, or whole captured source when no range was supplied, is available.</summary>
    Available,
    /// <summary>Only AvailableRange of the original issue range exists in the capture.</summary>
    Partial,
    /// <summary>The capture is empty or does not intersect the original issue range.</summary>
    RangeUnavailable,
    /// <summary>The selected file could not be read.</summary>
    SourceUnreadable,
    /// <summary>No inspected bytes are retained for the current selection.</summary>
    BytesUnavailable,
    /// <summary>The request does not belong to the current authoring scope.</summary>
    StaleSession,
    /// <summary>The requested slot is not selected in this session.</summary>
    SlotMismatch,
    /// <summary>The requested coordinates do not belong to the selected capture.</summary>
    AddressSpaceMismatch,
    /// <summary>The inspection no longer matches the current selected file.</summary>
    SelectionChanged,
    /// <summary>Output coordinates have no produced output capture; diagnosis never runs Preview.</summary>
    NoOutputBytes,
}

/// <summary>Immutable diagnostic slice; Location always retains the original, unclamped issue geometry.</summary>
public sealed class AuthoringIssueBytes
{
    internal AuthoringIssueBytes(CompositionIssueSnapshotIdentity identity, CompositionIssueLocation location,
        AuthoringIssueBytesStatus status, FileStamp? fileStamp = null, ByteRange? availableRange = null,
        ReadOnlyMemory<byte> bytes = default)
    {
        Identity = identity;
        Location = location;
        Status = status;
        FileStamp = fileStamp;
        AvailableRange = availableRange;
        Bytes = bytes.ToArray();
    }

    /// <summary>Scope that must still match the current session when displaying this slice.</summary>
    public CompositionIssueSnapshotIdentity Identity { get; }
    /// <summary>Original owner-published location, including any unavailable range portion.</summary>
    public CompositionIssueLocation Location { get; }
    /// <summary>Typed availability or refusal reason.</summary>
    public AuthoringIssueBytesStatus Status { get; }
    /// <summary>Complete source identity, including when only a partial slice is available.</summary>
    public FileStamp? FileStamp { get; }
    /// <summary>Coordinates of Bytes in Location's address space; null when no byte is available.</summary>
    public ByteRange? AvailableRange { get; }
    /// <summary>Read-only slice copied from the retained capture, never re-read from the selected path.</summary>
    public ReadOnlyMemory<byte> Bytes { get; }
}
