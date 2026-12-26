using System.Globalization;
using NvtFwCombiner.Application.HexEditor;
using NvtFwCombiner.Presentation.Avalonia.HexViewport;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class HexEditorWorkspaceViewModel
{
    // Reuse the label and immutable selection for repeated clicks in the same window.
    private readonly Dictionary<long, (string Label, HexViewportSnapshot Snapshot)> _selections = [];
    private HexEditorColumnHeaderViewModel? _selectedColumn;

    private HexViewportRow CreateViewportRow(RawBinaryEditorViewportRow row)
    {
        HexViewportCell[] cells = new HexViewportCell[row.Bytes.Count];
        for (int index = 0; index < cells.Length; index++)
        {
            RawBinaryEditorByte value = row.Bytes[index];
            long address = value.Address;
            HexViewportCellDecoration flags = HexViewportCellDecoration.None;
            if (value.IsDataChanged) { flags |= HexViewportCellDecoration.DataChange; }
            if (value.IsStructuralChanged) { flags |= HexViewportCellDecoration.StructuralChange; }
            if (IsAsciiSearchMatch(address)) { flags |= HexViewportCellDecoration.Search; }
            if (HistoryFeedbackAddresses.Contains(address)) { flags |= HexViewportCellDecoration.HistoryFeedback; }

            int block = FindChangedBlock(address, address + 1);
            if (block >= 0 && _changedRanges[block].ChangeKind.HasFlag(RawBinaryEditorChangeKind.Structural))
            {
                (long start, long end) = DisplayBounds(_changedRanges[block]);
                if (address == start) { flags |= HexViewportCellDecoration.StructuralBoundaryStart; }
                if (address == end) { flags |= HexViewportCellDecoration.StructuralBoundaryEnd; }
            }
            else
            {
                block = -1;
            }

            cells[index] = new HexViewportCell(address, value.CurrentValue, value.OriginalValueAtAddress, flags, block);
        }

        return HexViewportRow.CreateOwned(row.Address, cells);
    }

    private void UpdateSelection(long? address, bool selectRange = false)
    {
        HexViewportSnapshot snapshot = ViewportSnapshot;
        HexEditorColumnHeaderViewModel? column = null;
        string? label = null;
        if (address is long selected)
        {
            if (!_selections.TryGetValue(selected, out (string Label, HexViewportSnapshot Snapshot) entry))
            {
                entry = (HexRangeViewModel.FormatAddress(selected), snapshot.SelectedAddress == selected ? snapshot : snapshot with { SelectedAddress = selected });
                _selections.Add(selected, entry);
            }

            (label, snapshot) = entry;
            column = ColumnHeaders[(int)(selected % HexViewportSnapshot.BytesPerRow)];
            if (selectRange)
            {
                RangeStartAddress = label;
                RangeEndAddress = label;
            }
        }
        else if (snapshot.SelectedAddress.HasValue)
        {
            snapshot = snapshot with { SelectedAddress = null };
        }

        bool snapshotChanged = !ReferenceEquals(snapshot, ViewportSnapshot);
        ViewportSnapshot = snapshot;
        SelectedByteAddress = label;
        OnPropertyChanged(nameof(SelectedByteAddress));
        OnPropertyChanged(nameof(SelectedByteAccessibleLabel));
        if (snapshotChanged)
        {
            OnPropertyChanged(nameof(ViewportSnapshot));
        }

        if (column != _selectedColumn)
        {
            _ = (_selectedColumn?.IsSelected = false);
            _selectedColumn = column;
            _ = (column?.IsSelected = true);
        }
    }

    internal bool TryGetViewportCell(long address, out HexViewportCell cell)
    {
        return ViewportSnapshot.TryGetVisibleCell(address, out cell);
    }

    internal string GetCurrentHex(long address)
    {
        return TryGetViewportCell(address, out HexViewportCell cell)
            ? cell.PrimaryValue.ToString("X2", CultureInfo.InvariantCulture)
            : string.Empty;
    }

    private static string CreateAccessibleLabel(HexViewportCell cell)
    {
        string address = HexRangeViewModel.FormatAddress(cell.Address);
        string current = cell.PrimaryValue.ToString("X2", CultureInfo.InvariantCulture);
        string original = cell.ComparisonValue?.ToString("X2", CultureInfo.InvariantCulture) ?? "--";
        return cell.IsDataChanged
            ? $"{address}: {original} changed to {current}"
            : cell.IsStructuralChanged
                ? $"{address}: {current}, source address shifted"
                : $"{address}: {current}";
    }
}
