using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.HexViewport;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal static partial class BinInspectorViewportAdapter
{
    internal static int PresentRows(ByteRange range, int fileLength)
    {
        return checked((int)((Math.Max(0, Math.Min(range.EndExclusive, fileLength) - range.Start) + 15) / 16));
    }

    internal static int RangeRows(ByteRange range, int fileLength)
    {
        return checked(PresentRows(range, fileLength) +
            (range.EndExclusive > fileLength ? 1 + (int)((range.EndExclusive - Math.Max(range.Start, fileLength) + 15) / 16) : 0));
    }

    internal static HexViewportSnapshot CreateRange(string addressSpaceId, ByteRange range,
        ReadOnlyMemory<byte> bytes, int firstRow, long? selectedAddress)
    {
        int presentRows = PresentRows(range, bytes.Length);
        int totalRows = RangeRows(range, bytes.Length);
        int visibleRows = Math.Min(HexViewportCapabilityProfile.BinInspector.InitialRows, totalRows - firstRow);
        List<HexViewportRow> rows = [];
        for (int index = firstRow; index < firstRow + visibleRows; index++)
        {
            if (index < presentRows)
            {
                long address = checked(range.Start + (index * 16L));
                int length = (int)Math.Min(16, Math.Min(range.EndExclusive, bytes.Length) - address);
                rows.Add(ProjectBytes(bytes.Span.Slice(checked((int)address), length), address)[0]);
            }
            else if (index == presentRows)
            {
                rows.Add(HexViewportRow.EndOfFile(bytes.Length));
            }
            else
            {
                long address = checked(Math.Max(range.Start, bytes.Length) + ((index - presentRows - 1) * 16L));
                rows.Add(HexViewportRow.Missing(address, (int)Math.Min(16, range.EndExclusive - address)));
            }
        }
        return HexViewportSnapshot.CreateOwned(HexViewportCapabilityProfile.BinInspector, addressSpaceId,
            range.EndExclusive, rows.Count > 0 ? rows[0].Address : range.Start, [.. rows], selectedAddress, false, 0);
    }
}
