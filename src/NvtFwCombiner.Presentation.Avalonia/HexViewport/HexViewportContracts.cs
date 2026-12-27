using System.Collections.ObjectModel;

namespace NvtFwCombiner.Presentation.Avalonia.HexViewport;

/// <summary>Only the editor scrolls the document. Inspection has no original rows.</summary>
internal sealed class HexViewportCapabilityProfile
{
    private HexViewportCapabilityProfile() { }

    public static HexViewportCapabilityProfile RawEditor { get; } = new();
    public static HexViewportCapabilityProfile ReportDiff { get; } = new();
    public static HexViewportCapabilityProfile BinInspector { get; } = new();

    public int InitialRows { get; } = 12;
    public int MaximumRows { get; } = 28;
}

[Flags]
internal enum HexViewportCellDecoration
{
    None = 0,
    DataChange = 1 << 0,
    StructuralChange = 1 << 1,
    StructuralBoundaryStart = 1 << 2,
    StructuralBoundaryEnd = 1 << 3,
    Search = 1 << 4,
    HistoryFeedback = 1 << 5,
    DiagnosticReference = 1 << 6,
    DiagnosticError = 1 << 7,
}

/// <summary>One immutable numeric byte cell in a bounded viewport snapshot.</summary>
internal readonly record struct HexViewportCell(
    long Address,
    byte PrimaryValue,
    byte? ComparisonValue,
    HexViewportCellDecoration Decorations,
    int StructuralBlockIndex = -1)
{
    public bool IsDataChanged => Decorations.HasFlag(HexViewportCellDecoration.DataChange);

    public bool IsStructuralChanged => Decorations.HasFlag(HexViewportCellDecoration.StructuralChange);

    public bool IsStructuralBoundaryStart => Decorations.HasFlag(HexViewportCellDecoration.StructuralBoundaryStart);

    public bool IsStructuralBoundaryEnd => Decorations.HasFlag(HexViewportCellDecoration.StructuralBoundaryEnd);

    public bool IsStructuralBoundary => IsStructuralBoundaryStart || IsStructuralBoundaryEnd;

    public bool HasStructuralBlock => StructuralBlockIndex >= 0;

    public bool IsSearchMatch => Decorations.HasFlag(HexViewportCellDecoration.Search);

    public bool HasHistoryFeedback => Decorations.HasFlag(HexViewportCellDecoration.HistoryFeedback);

    public bool IsChanged => IsDataChanged || IsStructuralChanged;
}

/// <summary>Selection changes share the same immutable window of visible bytes.</summary>
internal sealed record HexViewportSnapshot
{
    internal const int BytesPerRow = 16;
    internal const double RowHeight = 25;

    internal HexViewportSnapshot(
        HexViewportCapabilityProfile profile, string addressSpaceId, long documentLength, long startAddress,
        ReadOnlySpan<HexViewportRow> rows, long? selectedAddress, bool showComparisonRows, int decorationVersion = 0)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(rows.Length, profile.MaximumRows, nameof(rows));
        if (showComparisonRows && profile == HexViewportCapabilityProfile.BinInspector)
        {
            throw new ArgumentException("Inspection has no comparison rows.", nameof(showComparisonRows));
        }

        long expectedAddress = startAddress;
        foreach (HexViewportRow row in rows)
        {
            if (profile == HexViewportCapabilityProfile.RawEditor && row.Address != expectedAddress)
            {
                throw new ArgumentException("Document rows must be contiguous.", nameof(rows));
            }

            expectedAddress = checked(row.Address + row.Length);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(expectedAddress, documentLength, nameof(rows));
        }

        Profile = profile;
        AddressSpaceId = addressSpaceId;
        DocumentLength = documentLength;
        StartAddress = startAddress;
        Rows = Array.AsReadOnly(rows.ToArray());
        SelectedAddress = selectedAddress;
        ShowComparisonRows = showComparisonRows;
        DecorationVersion = decorationVersion;
    }

    public HexViewportCapabilityProfile Profile { get; }
    public string AddressSpaceId { get; }
    public long DocumentLength { get; }
    public long StartAddress { get; }
    public ReadOnlyCollection<HexViewportRow> Rows { get; }
    public long? SelectedAddress { get; init; }
    public bool ShowComparisonRows { get; }
    public int DecorationVersion { get; }

    public static HexViewportSnapshot Empty(HexViewportCapabilityProfile profile, string addressSpaceId)
    {
        return new(profile, addressSpaceId, 0, 0, [], null, false);
    }

    public bool TryGetVisibleCell(long address, out HexViewportCell cell)
    {
        foreach (HexViewportRow row in Rows)
        {
            int index = row.CellIndex(address);
            if (index >= 0)
            {
                cell = row.Cells[index];
                return true;
            }
        }

        cell = default;
        return false;
    }
}
