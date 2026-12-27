using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nvt.Core.Avalonia.ReportList;
using NvtFwCombiner.Application.HexEditor;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class HexEditorWorkspaceViewModel
{
    private IReadOnlyList<RawBinaryEditorChangedRange> _changedRanges = [];
    private int _selectedChangedRangeIndex = -1;

    public ReportWindowedListViewModel ChangedBlockPage { get; private set; }

    /// <summary>Current physical height reserved for the bounded document and compact change inspector.</summary>
    [ObservableProperty]
    public partial double HexViewportHeight { get; private set; } = 300;

    public int ChangedBlockCount => _changedRanges.Count;

    public bool HasChangedBlocks => ChangedBlockCount > 0;

    /// <summary>True before the first retained in-memory difference exists.</summary>
    public bool HasNoChangedBlocks => !HasChangedBlocks;

    public string ChangedBlockNavigationAccessibleLabel => string.Format(
        CultureInfo.InvariantCulture,
        Text.HexEditorChangedBlockNavigationAccessibleTemplate,
        ChangedBlockCount);

    public void SetViewportHeight(double availableHeight)
    {
        double height = Math.Clamp(Math.Floor(availableHeight), 300, 720);
        if (HexViewportHeight == height)
        {
            return;
        }

        HexViewportHeight = height;
        RefreshViewportLayout();
    }

    partial void OnIsOriginalRowsVisibleChanged(bool value)
    {
        RefreshViewportLayout();
    }

    private void RefreshViewportLayout()
    {
        OnPropertyChanged(nameof(VisibleRowCount));
        OnPropertyChanged(nameof(DocumentScrollMaximum));
        if (HasDocument)
        {
            ViewportStartRow = Math.Min(ViewportStartRow, DocumentScrollMaximum);
            RefreshViewportSnapshot();
        }
    }

    private void RefreshChangeTracking()
    {
        _changedRanges = _editor.GetChangedRanges();
        ChangedBlockPage = CreateChangedBlockPage(_changedRanges);
        if (_selectedChangedRangeIndex >= ChangedBlockCount)
        {
            _selectedChangedRangeIndex = -1;
        }
        else if (_selectedChangedRangeIndex >= 0)
        {
            ChangedBlockPage.ShowItemAt(_selectedChangedRangeIndex);
        }

        OnPropertyChanged(nameof(ChangedBlockCount));
        OnPropertyChanged(nameof(HasChangedBlocks));
        OnPropertyChanged(nameof(HasNoChangedBlocks));
        OnPropertyChanged(nameof(ChangedBlockNavigationAccessibleLabel));
        OnPropertyChanged(nameof(ChangedBlockPage));
        OnPropertyChanged(nameof(VisibleRowCount));
        OnPropertyChanged(nameof(DocumentScrollMaximum));
        SelectNextChangedBlockCommand.NotifyCanExecuteChanged();
    }

    private ReportWindowedListViewModel CreateChangedBlockPage(IReadOnlyList<RawBinaryEditorChangedRange> ranges)
    {
        FactoryReadOnlyList<HexEditorChangedBlockViewModel> rows = new(
            ranges.Count, index => CreateChangedBlock(ranges[index], index));
        return ReportWindowedListViewModel.Create(rows, 64, Text.CreateReportListLabels());
    }

    internal HexEditorChangedBlockViewModel? GetChangedBlock(int index)
    {
        return (uint)index < (uint)ChangedBlockCount ? CreateChangedBlock(_changedRanges[index], index) : null;
    }

    private HexEditorChangedBlockViewModel CreateChangedBlock(RawBinaryEditorChangedRange range, int index)
    {
        (long start, long end) = DisplayBounds(range);
        return new HexEditorChangedBlockViewModel(
            index, HexRangeViewModel.FormatAddress(start), HexRangeViewModel.FormatAddress(end), FormattableString.Invariant($"0x{range.Length:X} bytes"),
            range.ChangeKind, CreateChangedBlockReason(range));
    }

    // A deletion can leave only a source tail. Anchor it to the last remaining byte.
    private (long Start, long End) DisplayBounds(RawBinaryEditorChangedRange range)
    {
        long last = _state.WorkingLength - 1;
        return last < 0
            ? (range.Start, range.EndExclusive - 1)
            : (Math.Min(range.Start, last), Math.Min(range.EndExclusive - 1, last));
    }

    // Count forward for the viewport and backward for the last full page.
    private int CountVisibleRows(int row, int step)
    {
        int total = TotalRowCount;
        int remaining = (int)(HexViewportHeight / HexViewport.HexViewportSnapshot.RowHeight);
        int count = 0;
        while ((uint)row < (uint)total && remaining > 0)
        {
            long start = checked((long)row * HexViewport.HexViewportSnapshot.BytesPerRow);
            int cost = IsOriginalRowsVisible && FindChangedBlock(start, start + HexViewport.HexViewportSnapshot.BytesPerRow) >= 0 ? 2 : 1;
            if (cost > remaining)
            {
                break;
            }

            remaining -= cost;
            count++;
            row += step;
        }

        return count;
    }

    // The session supplies disjoint contiguous runs of data or structural changes in address order.
    private int FindChangedBlock(long start, long endExclusive)
    {
        int low = 0;
        int high = ChangedBlockCount;
        while (low < high)
        {
            int middle = low + ((high - low) / 2);
            if (_changedRanges[middle].EndExclusive <= start)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low < ChangedBlockCount && DisplayBounds(_changedRanges[low]).Start < endExclusive ? low : -1;
    }

    private string CreateChangedBlockReason(RawBinaryEditorChangedRange range)
    {
        List<string> reasons = [];
        long valueChangeCount = range.ValueChanges.Sum(change => change.Length);
        if (valueChangeCount > 0)
        {
            RawBinaryEditorValueChange first = range.ValueChanges[0];
            string address = HexRangeViewModel.FormatAddress(first.Start);
            string before = first.FirstOriginalValue.ToString("X2", CultureInfo.InvariantCulture);
            string after = first.FirstCurrentValue.ToString("X2", CultureInfo.InvariantCulture);
            reasons.Add(valueChangeCount == 1
                ? string.Format(CultureInfo.InvariantCulture, Text.HexEditorChangedBlockValueReasonSingleTemplate, address, before, after)
                : string.Format(CultureInfo.InvariantCulture, Text.HexEditorChangedBlockValueReasonMultipleTemplate, valueChangeCount, address, before, after));
        }

        foreach (RawBinaryEditorStructuralChange change in range.StructuralChanges)
        {
            string template = change.Kind == RawBinaryEditorStructuralChangeKind.Insert
                ? Text.HexEditorChangedBlockInsertReasonTemplate
                : Text.HexEditorChangedBlockDeleteReasonTemplate;
            reasons.Add(string.Format(
                CultureInfo.InvariantCulture,
                template,
                change.Count,
                HexRangeViewModel.FormatAddress(change.Address)));
        }

        return reasons.Count == 0 ? Text.HexEditorChangedBlockReasonFallback : string.Join(Environment.NewLine, reasons);
    }

    [RelayCommand(CanExecute = nameof(HasChangedBlocks))]
    private void SelectNextChangedBlock()
    {
        if (HasChangedBlocks)
        {
            SelectChangedBlockAt((_selectedChangedRangeIndex + 1) % ChangedBlockCount);
        }
    }

    [RelayCommand]
    private void SelectChangedBlock(HexEditorChangedBlockViewModel? block)
    {
        SelectChangedBlockAt(block?.Index);
    }

    [RelayCommand]
    private void GoToChangedBlockStart(HexEditorChangedBlockViewModel? block)
    {
        SelectChangedBlockAt(block?.Index, useEnd: false);
    }

    [RelayCommand]
    private void GoToChangedBlockEnd(HexEditorChangedBlockViewModel? block)
    {
        SelectChangedBlockAt(block?.Index, useEnd: true);
    }

    private void SelectChangedBlockAt(int? blockIndex, bool? useEnd = null)
    {
        if (blockIndex is not int index || (uint)index >= (uint)ChangedBlockCount || _state.WorkingLength == 0)
        {
            return;
        }

        _selectedChangedRangeIndex = index;
        ChangedBlockPage.ShowItemAt(index);
        (long start, long end) = DisplayBounds(_changedRanges[index]);
        long address = useEnd == true ? end : start;
        if (useEnd.HasValue)
        {
            ViewportAddress = HexRangeViewModel.FormatAddress(address);
        }
        else
        {
            RangeStartAddress = HexRangeViewModel.FormatAddress(start);
            RangeEndAddress = HexRangeViewModel.FormatAddress(end);
        }

        NavigateTo(address);
        EditorStatus = string.Format(CultureInfo.InvariantCulture, Text.HexEditorChangedBlockSelectedDetail,
            index + 1, ChangedBlockCount, HexRangeViewModel.FormatAddress(start), HexRangeViewModel.FormatAddress(end));
    }
}

internal sealed record HexEditorChangedBlockViewModel(
    int Index,
    string StartAddress,
    string EndAddress,
    string LengthLabel,
    RawBinaryEditorChangeKind ChangeKind,
    string ReasonTooltip)
{
    public string IndexLabel => FormattableString.Invariant($"{Index + 1:00}");

    /// <summary>Inclusive hexadecimal address span shown in the inspector.</summary>
    public string RangeLabel => $"{StartAddress} - {EndAddress}";

    /// <summary>True when this block includes same-address byte value differences.</summary>
    public bool HasDataChanges => (ChangeKind & RawBinaryEditorChangeKind.Data) != 0;

    /// <summary>True when this block includes insert/delete source-address shifting.</summary>
    public bool HasStructuralChanges => (ChangeKind & RawBinaryEditorChangeKind.Structural) != 0;
}
