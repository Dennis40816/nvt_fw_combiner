using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.HexViewport;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Range-local navigation for the two read-only Hex views. Only present bytes are selectable.</summary>
internal abstract partial class HexRangeViewModel : ObservableObject
{
    private ByteRange? _selectable;
    private int _scrollRow;

    protected HexRangeViewModel()
    {
        ViewportInteractionCommand = new RelayCommand<HexViewportInteractionIntent>(HandleViewportIntent);
    }

    public IRelayCommand<HexViewportInteractionIntent> ViewportInteractionCommand { get; }
    public abstract string SelectedByteAccessibleLabel { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedByteAccessibleLabel))]
    [NotifyPropertyChangedFor(nameof(FirstVisibleOffset))]
    public partial HexViewportSnapshot ViewportSnapshot { get; private set; } = null;

    public long FirstVisibleOffset => ViewportSnapshot.StartAddress;

    [ObservableProperty]
    public partial int RangeScrollMaximum { get; private set; }

    public int RangeScrollRow
    {
        get => _scrollRow;
        set
        {
            if (SetProperty(ref _scrollRow, Math.Clamp(value, 0, RangeScrollMaximum)))
            {
                ViewportSnapshot = Project(_scrollRow, ViewportSnapshot.SelectedAddress);
            }
        }
    }

    internal static int RowCount(long bytes)
    {
        return checked((int)((bytes + HexViewportSnapshot.BytesPerRow - 1) / HexViewportSnapshot.BytesPerRow));
    }

    internal static string FormatAddress(long address)
    {
        return FormattableString.Invariant($"0x{address:X6}");
    }

    protected abstract HexViewportSnapshot Project(int firstRow, long? selectedAddress);

    protected void ShowRange(ByteRange? selectable, int maximum, int firstRow, long? selectedAddress)
    {
        _selectable = selectable;
        RangeScrollMaximum = Math.Max(0, maximum);
        _ = SetProperty(ref _scrollRow, Math.Clamp(firstRow, 0, RangeScrollMaximum), nameof(RangeScrollRow));
        ViewportSnapshot = Project(_scrollRow, selectedAddress);
    }

    protected static int FirstRowForSelection(int firstRow, ByteRange range, long selected, int visibleRows)
    {
        int row = checked((int)((selected - range.Start) / HexViewportSnapshot.BytesPerRow));
        return Math.Clamp(firstRow, row - visibleRows + 1, row);
    }

    internal void HandleViewportIntent(HexViewportInteractionIntent intent)
    {
        if (intent.Trigger == HexViewportInteractionTrigger.Scroll)
        {
            RangeScrollRow = checked(RangeScrollRow + intent.Delta);
        }
        else if (intent.Trigger == HexViewportInteractionTrigger.Select && intent.Address is long address &&
            _selectable?.Contains(address) == true)
        {
            ViewportSnapshot = ViewportSnapshot with { SelectedAddress = address };
        }
        else if (intent.Trigger == HexViewportInteractionTrigger.MoveSelection)
        {
            if (_selectable is not { } range)
            {
                RangeScrollRow += Math.Sign(intent.Delta);
                return;
            }

            long selected = Math.Clamp(checked((ViewportSnapshot.SelectedAddress ?? range.Start) + intent.Delta),
                range.Start, range.EndExclusive - 1);
            int first = FirstRowForSelection(RangeScrollRow, range, selected, ViewportSnapshot.Rows.Count);
            ViewportSnapshot = SetProperty(ref _scrollRow, first, nameof(RangeScrollRow))
                ? Project(first, selected)
                : ViewportSnapshot with { SelectedAddress = selected };
        }
    }
}
