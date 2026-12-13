using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.HexViewport;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Only changes inside the selected difference are highlighted, even when context bytes differ.</summary>
internal static class ReportHexDiffViewportAdapter
{
    internal static HexViewportSnapshot Create(
        string outputSpaceId, long documentLength, long differenceStart, long differenceLength,
        OutputDifferenceReplaySegment replay, int firstReplayRow, long? selectedAddress, bool showOriginalRows = false)
    {
        const int width = HexViewportSnapshot.BytesPerRow;
        var difference = new ByteRange(differenceStart, differenceLength);
        ReadOnlySpan<byte> before = replay.BeforeBytes.Span;
        ReadOnlySpan<byte> after = replay.AfterBytes.Span;
        int offset = checked(firstReplayRow * width);
        int visibleRows = Math.Min(GetLogicalRowBudget(showOriginalRows), HexRangeViewModel.RowCount(after.Length - offset));
        var rows = new HexViewportRow[visibleRows];
        for (int row = 0; row < rows.Length; row++)
        {
            long rowAddress = checked(replay.Range.Start + offset);
            var cells = new HexViewportCell[Math.Min(width, after.Length - offset)];
            for (int column = 0; column < cells.Length; column++, offset++)
            {
                long address = checked(rowAddress + column);
                cells[column] = new HexViewportCell(address, after[offset], before[offset],
                    difference.Contains(address) && before[offset] != after[offset]
                        ? HexViewportCellDecoration.DataChange : HexViewportCellDecoration.None);
            }

            rows[row] = HexViewportRow.CreateOwned(rowAddress, cells);
        }

        return new HexViewportSnapshot(HexViewportCapabilityProfile.ReportDiff, outputSpaceId, documentLength,
            rows[0].Address, rows, selectedAddress, showOriginalRows);
    }

    internal static int GetLogicalRowBudget(bool showOriginalRows)
    {
        return HexViewportCapabilityProfile.ReportDiff.InitialRows / (showOriginalRows ? 2 : 1);
    }
}
