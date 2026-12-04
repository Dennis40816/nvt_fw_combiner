using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.HexViewport;

internal sealed partial class HexViewportSnapshot
{
    /// <summary>Projects only the available bytes in one bounded, range-local window.</summary>
    internal static HexViewportSnapshot CreateRange(
        HexViewportCapabilityProfile profile, string addressSpaceId, ByteRange range,
        ByteRange? availableRange, ReadOnlyMemory<byte> bytes, long firstRow, long? selectedAddress)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentOutOfRangeException.ThrowIfNegative(firstRow);
        long totalRows = ((range.Length - 1) / BytesPerRow) + 1;
        ArgumentOutOfRangeException.ThrowIfGreaterThan(firstRow, Math.Max(0, totalRows - profile.InitialRows));
        if ((availableRange is { } available && (!range.Contains(available) || available.Length != bytes.Length)) ||
            (availableRange is null && !bytes.IsEmpty))
        {
            throw new ArgumentException("Available bytes must match their exact range intersection.", nameof(availableRange));
        }
        if (selectedAddress is long selected && !range.Contains(selected))
        {
            throw new ArgumentOutOfRangeException(nameof(selectedAddress));
        }

        long start = checked(range.Start + (firstRow * BytesPerRow));
        long windowLength = Math.Min(range.EndExclusive - start, (long)profile.InitialRows * BytesPerRow);
        ByteRange? visible = availableRange?.Intersect(new ByteRange(start, windowLength));
        List<HexViewportRow> rows = [];
        if (visible is { } visibleRange)
        {
            long address = visibleRange.Start;
            while (address < visibleRange.EndExclusive)
            {
                int count = (int)Math.Min(BytesPerRow - ((address - range.Start) % BytesPerRow), visibleRange.EndExclusive - address);
                int offset = checked((int)(address - availableRange!.Value.Start));
                HexViewportCell[] cells = new HexViewportCell[count];
                for (int index = 0; index < count; index++)
                {
                    cells[index] = new HexViewportCell(address + index, bytes.Span[offset + index], null, HexViewportCellDecoration.None);
                }
                rows.Add(HexViewportRow.CreateOwned(address, cells));
                address = checked(address + count);
            }
        }
        return CreateOwned(profile, addressSpaceId, range.EndExclusive, start, [.. rows], selectedAddress, false, 0);
    }
}
