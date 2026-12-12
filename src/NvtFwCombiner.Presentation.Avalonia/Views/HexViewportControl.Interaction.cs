using Avalonia;
using Avalonia.Input;
using NvtFwCombiner.Presentation.Avalonia.HexViewport;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

public sealed partial class HexViewportControl
{
    internal void UpdateHoveredCell(Point point)
    {
        long? nextAddress = (TryGetCellAt(point, out HexViewportCell cell, out _) ||
                             TryHitTestAscii(point, out cell, out _) ||
                             TryHitTestStructuralAscii(point, out cell, out _))
            ? cell.Address
            : null;
        SetHoveredAddress(nextAddress);
    }

    internal void ClearHoveredCell()
    {
        SetHoveredAddress(null);
    }

    private void SetHoveredAddress(long? address)
    {
        if (HoveredAddress == address)
        {
            return;
        }

        HoveredAddress = address;
        InvalidateVisual();
    }

    /// <inheritdoc />
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerWheelChanged(e);
        if (Snapshot is null || e.Delta.Y == 0)
        {
            return;
        }

        const int rowsPerWheelStep = 3;
        int delta = e.Delta.Y < 0 ? rowsPerWheelStep : -rowsPerWheelStep;
        RaiseIntent(new(HexViewportInteractionTrigger.Scroll, null, default, delta));
        e.Handled = true;
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        Point point = e.GetPosition(this);
        bool isRightButton = e.GetCurrentPoint(this).Properties.IsRightButtonPressed;
        if (isRightButton && TryHitTestStructuralAscii(point, out HexViewportCell structuralCell, out Rect structuralBounds))
        {
            _ = Focus();
            RaiseIntent(new(HexViewportInteractionTrigger.StructuralContext, structuralCell.Address,
                structuralBounds, StructuralBlockIndex: structuralCell.StructuralBlockIndex));
            e.Handled = true;
            return;
        }

        if (!TryGetCellAt(point, out HexViewportCell cell, out Rect bounds) &&
            !TryHitTestAscii(point, out cell, out bounds))
        {
            return;
        }

        _ = Focus();
        RaiseIntent(new(HexViewportInteractionTrigger.Select, cell.Address, bounds));
        if (isRightButton)
        {
            RaiseIntent(new(HexViewportInteractionTrigger.Context, cell.Address, bounds));
        }

        e.Handled = true;
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (TryGetCellAt(e.GetPosition(this), out HexViewportCell cell, out Rect bounds))
        {
            RaiseIntent(new(HexViewportInteractionTrigger.Activate, cell.Address, bounds));
            e.Handled = true;
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (Snapshot is not { } snapshot)
        {
            return;
        }

        int delta = e.Key == Key.Left ? -1
            : e.Key == Key.Right ? 1
            : e.Key == Key.Up ? -BytesPerRow
            : e.Key == Key.Down ? BytesPerRow
            : 0;
        if (delta != 0)
        {
            RaiseIntent(new(HexViewportInteractionTrigger.MoveSelection, snapshot.SelectedAddress, default, delta));
            e.Handled = true;
            return;
        }

        if (e.Key is Key.Enter or Key.F2 &&
            snapshot.SelectedAddress is long selected &&
            TryGetCellBounds(selected, out Rect bounds))
        {
            RaiseIntent(new(HexViewportInteractionTrigger.Activate, selected, bounds));
            e.Handled = true;
        }
    }

    internal bool TryGetCellAt(Point point, out HexViewportCell cell, out Rect bounds)
    {
        return TryHitTest(point, GetCellRect(0, 0), out cell, out bounds);
    }

    private bool TryHitTestAscii(Point point, out HexViewportCell cell, out Rect bounds)
    {
        return TryHitTest(point, GetAsciiCellRect(0, 0), out cell, out bounds);
    }

    private bool TryHitTest(Point point, Rect first, out HexViewportCell cell, out Rect bounds)
    {
        cell = default;
        bounds = default;
        if (Snapshot is not { } snapshot)
        {
            return false;
        }

        double y = ColumnHeaderHeight;
        foreach (HexViewportRow row in snapshot.Rows)
        {
            int index = ResolveCellIndex(point, first.X, first.Width, row.Cells.Count, y, RowHeight);
            if (index >= 0)
            {
                cell = row.Cells[index];
                bounds = new Rect(first.X + (index * first.Width), y, first.Width, RowHeight);
                return true;
            }

            y += IsComparisonRowVisible(snapshot, row) ? RowHeight * 2 : RowHeight;
        }

        return false;
    }

    internal static int ResolveCellIndex(
        Point point,
        double cellStart,
        double cellWidth,
        int cellCount,
        double rowTop,
        double rowHeight)
    {
        return point.Y < rowTop || point.Y >= rowTop + rowHeight ||
            point.X < cellStart || point.X >= cellStart + (cellWidth * cellCount)
            ? -1
            : (int)((point.X - cellStart) / cellWidth);
    }

    private void RaiseIntent(HexViewportInteractionIntent intent)
    {
        InteractionRequested?.Invoke(this, new HexViewportInteractionEventArgs(intent));
        if (InteractionCommand?.CanExecute(intent) == true)
        {
            InteractionCommand.Execute(intent);
        }
    }
}
