using System.Collections.ObjectModel;

namespace NvtFwCombiner.Presentation.Avalonia.HexViewport;

/// <summary>One defensively copied row with at most the fixed 16 visible bytes.</summary>
internal sealed class HexViewportRow
{
    public HexViewportRow(long address, IEnumerable<HexViewportCell> cells)
        : this(address, [.. cells])
    {
    }

    private HexViewportRow(long address, HexViewportCell[] cells, int missingByteCount = 0, bool endOfFile = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(address);

        if ((!endOfFile && cells.Length + missingByteCount < 1) ||
            cells.Length + missingByteCount > HexViewportSnapshot.BytesPerRow)
        {
            throw new ArgumentOutOfRangeException(nameof(cells), "A Hex viewport row contains between 1 and 16 bytes.");
        }

        for (int index = 0; index < cells.Length; index++)
        {
            HexViewportCell cell = cells[index];
            if (cell.Address != checked(address + index))
            {
                throw new ArgumentException("Hex viewport cell addresses must be contiguous within a row.", nameof(cells));
            }

            HasDataChanges |= cell.IsDataChanged;
            HasStructuralBoundary |= cell.IsStructuralBoundary;
            HasComparison |= cell.IsChanged;
        }

        MissingByteCount = missingByteCount;
        IsEndOfFile = endOfFile;
        Address = address;
        Cells = Array.AsReadOnly(cells);
    }

    internal static HexViewportRow Create(long address, ReadOnlySpan<byte> bytes)
    {
        var cells = new HexViewportCell[bytes.Length];
        for (int index = 0; index < cells.Length; index++)
        {
            cells[index] = new HexViewportCell(
                checked(address + index), bytes[index], null, HexViewportCellDecoration.None);
        }

        return CreateOwned(address, cells);
    }

    internal static HexViewportRow CreateOwned(long address, HexViewportCell[] cells)
    {
        return new HexViewportRow(address, cells);
    }

    internal static HexViewportRow Missing(long address, int count)
    {
        return new(address, [], count);
    }

    internal static HexViewportRow EndOfFile(long address)
    {
        return new(address, [], endOfFile: true);
    }

    public int MissingByteCount { get; }

    public bool IsEndOfFile { get; }

    public int Length => Cells.Count + MissingByteCount;

    public long Address { get; }

    public ReadOnlyCollection<HexViewportCell> Cells { get; }

    internal int CellIndex(long address)
    {
        long index = address - Address;
        return (ulong)index < (ulong)Cells.Count ? (int)index : -1;
    }

    public bool HasDataChanges { get; }

    public bool HasStructuralBoundary { get; }

    public bool HasComparison { get; }
}

