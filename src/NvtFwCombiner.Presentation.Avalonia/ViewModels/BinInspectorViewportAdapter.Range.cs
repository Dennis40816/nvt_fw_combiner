using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.HexViewport;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal static class BinInspectorViewportAdapter
{
    internal static HexViewportSnapshot CreateRange(string addressSpaceId, ByteRange range,
        ReadOnlyMemory<byte> bytes, int presentRows, int totalRows, int firstRow, long? selectedAddress)
    {
        const int width = HexViewportSnapshot.BytesPerRow;
        HexViewportCapabilityProfile profile = HexViewportCapabilityProfile.BinInspector;
        var rows = new HexViewportRow[Math.Min(profile.InitialRows, totalRows - firstRow)];
        for (int row = 0; row < rows.Length; row++)
        {
            int index = firstRow + row;
            if (index < presentRows)
            {
                long address = checked(range.Start + ((long)index * width));
                int length = (int)Math.Min(width, Math.Min(range.EndExclusive, bytes.Length) - address);
                rows[row] = HexViewportRow.Create(address, bytes.Span.Slice(checked((int)address), length));
            }
            else if (index == presentRows)
            {
                rows[row] = HexViewportRow.EndOfFile(bytes.Length);
            }
            else
            {
                long address = checked(Math.Max(range.Start, bytes.Length) + ((long)(index - presentRows - 1) * width));
                rows[row] = HexViewportRow.Missing(address, (int)Math.Min(width, range.EndExclusive - address));
            }
        }

        return new HexViewportSnapshot(profile, addressSpaceId, range.EndExclusive, rows[0].Address, rows, selectedAddress, false);
    }
}
