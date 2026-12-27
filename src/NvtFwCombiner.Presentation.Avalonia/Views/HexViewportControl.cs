using System.Collections.ObjectModel;
using System.Windows.Input;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Media;
using NvtFwCombiner.Presentation.Avalonia.HexViewport;
using static NvtFwCombiner.Presentation.Avalonia.ViewModels.HexRangeViewModel;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Draws one bounded, always-read-only hexadecimal snapshot without source authority.</summary>
public sealed partial class HexViewportControl : Control
{
    private const double MinimumAddressWidth = 112;
    private const double AddressTextStart = 12;
    private const double LabelToByteGap = 8;
    private const double AsciiWidth = 144;
    private const double ColumnGap = 4;

    private double _addressWidth = MinimumAddressWidth;

    internal static readonly StyledProperty<HexViewportSnapshot?> SnapshotProperty =
        AvaloniaProperty.Register<HexViewportControl, HexViewportSnapshot?>(nameof(Snapshot));

    internal static readonly StyledProperty<ICommand?> InteractionCommandProperty =
        AvaloniaProperty.Register<HexViewportControl, ICommand?>(nameof(InteractionCommand));

    internal static readonly StyledProperty<string> ComparisonRowLabelProperty =
        AvaloniaProperty.Register<HexViewportControl, string>(nameof(ComparisonRowLabel), "orig");

    internal static readonly StyledProperty<bool> IsReducedMotionEnabledProperty =
        AvaloniaProperty.Register<HexViewportControl, bool>(nameof(IsReducedMotionEnabled));

    internal long? HoveredAddress { get; private set; }

    /// <summary>Creates the low-allocation renderer and its source-neutral interaction surface.</summary>
    public HexViewportControl()
    {
        Focusable = true;
        ClipToBounds = true;
        PointerPressed += OnPointerPressed;
        DoubleTapped += OnDoubleTapped;
        KeyDown += OnKeyDown;
        ActualThemeVariantChanged += OnActualThemeVariantChanged;
        InitializeHistoryFeedback();
    }

    /// <inheritdoc />
    protected override AutomationPeer OnCreateAutomationPeer()
    {
        return new ControlAutomationPeer(this);
    }

    internal HexViewportSnapshot? Snapshot
    {
        get => GetValue(SnapshotProperty);
        set => SetValue(SnapshotProperty, value);
    }

    internal ICommand? InteractionCommand
    {
        get => GetValue(InteractionCommandProperty);
        set => SetValue(InteractionCommandProperty, value);
    }

    internal string ComparisonRowLabel
    {
        get => GetValue(ComparisonRowLabelProperty);
        set => SetValue(ComparisonRowLabelProperty, value);
    }

    internal bool IsReducedMotionEnabled
    {
        get => GetValue(IsReducedMotionEnabledProperty);
        set => SetValue(IsReducedMotionEnabledProperty, value);
    }

    internal event EventHandler<HexViewportInteractionEventArgs>? InteractionRequested;

    /// <summary>Draws the immutable visible window without creating child controls.</summary>
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        base.Render(context);
        EnsureThemePalette();
        if (Snapshot is not { } snapshot) { return; }

        RefreshAddressWidth(snapshot);
        if (Bounds.Width <= _addressWidth + AsciiWidth) { return; }

        DrawColumnHeader(context);
        double y = ColumnHeaderHeight;
        Dictionary<int, List<HexViewportStructuralVisualSegment>> structuralSegments = [];
        foreach (HexViewportRow row in snapshot.Rows)
        {
            if (DrawAbsentRow(context, row, y)) { y += HexViewportSnapshot.RowHeight; continue; }
            CollectStructuralVisualSegments(structuralSegments, snapshot, row, y);
            DrawCurrentRow(context, snapshot, row, y);
            y += HexViewportSnapshot.RowHeight;
            if (IsComparisonRowVisible(snapshot, row))
            {
                DrawReferenceRow(context, row, y);
                y += HexViewportSnapshot.RowHeight;
            }
        }

        DrawAsciiStructuralBlocks(context, structuralSegments);
    }

    internal bool TryGetCellBounds(long address, out Rect bounds)
    {
        bounds = default;
        if (Snapshot is not { } snapshot) { return false; }

        double y = ColumnHeaderHeight;
        foreach (HexViewportRow row in snapshot.Rows)
        {
            int index = row.CellIndex(address);
            if (index >= 0)
            {
                bounds = GetCellRect(index, y);
                return true;
            }

            y += GetRowHeight(snapshot, row);
        }

        return false;
    }

    internal bool TryGetAsciiCellAt(Point point, out HexViewportCell cell, out Rect bounds)
    {
        return TryHitTestAscii(point, out cell, out bounds);
    }

    internal bool TryGetStructuralBlockAt(Point point, out HexViewportCell cell, out Rect bounds)
    {
        return TryHitTestStructuralAscii(point, out cell, out bounds);
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsInfinity(availableSize.Width) ? 1080 : availableSize.Width;
        double height = Snapshot is { } snapshot ? snapshot.Rows.Sum(row => GetRowHeight(snapshot, row)) : 0;
        return new Size(width, ColumnHeaderHeight + Math.Max(HexViewportSnapshot.RowHeight, height));
    }

    private void RefreshAddressWidth(HexViewportSnapshot snapshot)
    {
        _addressWidth = MinimumAddressWidth;
        if (snapshot.Rows.Count == 0) { return; }

        long largestVisibleAddress = snapshot.Rows.Max(static row => row.Address);
        string longestLabel = snapshot.ShowComparisonRows && snapshot.Rows.Any(static row => row.HasComparison)
            ? FormatReferenceLabel(largestVisibleAddress)
            : FormatAddress(largestVisibleAddress);
        double labelWidth = CreateText(longestLabel, NormalTextBrush, StrongTypeface).Width;
        _addressWidth = Math.Max(
            MinimumAddressWidth,
            Math.Ceiling(AddressTextStart + labelWidth + LabelToByteGap - ColumnGap));
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        ArgumentNullException.ThrowIfNull(change);
        base.OnPropertyChanged(change);
        if (change.Property == SnapshotProperty || change.Property == ColumnHeaderLabelProperty)
        {
            HoveredAddress = null;
            StartHistoryFeedback();
            InvalidateMeasure();
            InvalidateVisual();
        }
        else if (change.Property == ComparisonRowLabelProperty)
        {
            InvalidateVisual();
        }
        else if (change.Property == IsReducedMotionEnabledProperty)
        {
            RefreshHistoryFeedbackMotion();
        }
    }

    private void DrawCurrentRow(DrawingContext context, HexViewportSnapshot snapshot, HexViewportRow row, double y)
    {
        int selectedIndex = snapshot.SelectedAddress is long selected ? row.CellIndex(selected) : -1;
        bool isSelected = selectedIndex >= 0;
        IBrush? rowBrush = isSelected ? SelectedRowBrush : row.HasDataChanges ? ChangedRowBrush : null;
        if (rowBrush is not null)
        {
            DrawRoundedRectangle(context, rowBrush, null, new Rect(0, y, Bounds.Width, HexViewportSnapshot.RowHeight), 0);
        }

        if (isSelected)
        {
            DrawRoundedRectangle(context, SelectedBrush, null, new Rect(0, y, _addressWidth, HexViewportSnapshot.RowHeight), 3);
        }

        DrawText(context, FormatAddress(row.Address), isSelected ? SelectedTextBrush : NormalTextBrush, StrongTypeface, AddressTextStart, y);
        if (row.HasDataChanges || row.HasStructuralBoundary)
        {
            DrawRoundedRectangle(context, ChangedMarkerBrush, null,
                new Rect(_addressWidth - 10, y + ((HexViewportSnapshot.RowHeight - 5) / 2), 5, 5), 3);
        }

        DrawCells(context, row.Cells, y, selectedIndex, isReference: false);
    }

    private void DrawReferenceRow(DrawingContext context, HexViewportRow row, double y)
    {
        DrawRoundedRectangle(context, ReferenceRowBrush, null, new Rect(0, y, Bounds.Width, HexViewportSnapshot.RowHeight), 0);
        DrawRoundedRectangle(context, ReferenceMarkerBrush, null, new Rect(2, y + 2, 3, HexViewportSnapshot.RowHeight - 4), 2);
        DrawText(context, FormatReferenceLabel(row.Address), ReferenceTextBrush, StrongTypeface, AddressTextStart, y);
        DrawCells(context, row.Cells, y, selectedIndex: -1, isReference: true);
    }

    private void DrawCells(DrawingContext context, ReadOnlyCollection<HexViewportCell> cells,
        double y, int selectedIndex, bool isReference)
    {
        for (int index = 0; index < cells.Count; index++)
        {
            DrawByte(context, cells[index], GetCellRect(index, y).Deflate(1), index == selectedIndex, isReference);
        }

        if (!isReference) { DrawAsciiSearchRanges(context, cells, y); }

        for (int index = 0; index < cells.Count; index++)
        {
            DrawAscii(context, cells[index], GetAsciiCellRect(index, y).Deflate(1), isReference);
        }
    }

    private void DrawByte(DrawingContext context, HexViewportCell cell, Rect rect, bool selected, bool isReference)
    {
        CellStyle style = GetCellStyle(cell, selected, isReference);
        if (style.Background is not null)
        {
            DrawRoundedRectangle(context, style.Background, style.Pen, rect, 3);
        }

        DrawHoverOutline(context, rect, isReference, HoveredAddress == cell.Address, style.State);
        DrawHistoryFeedback(context, cell, rect, isReference);
        byte? value = isReference ? cell.ComparisonValue : cell.PrimaryValue;
        DrawCenteredText(context, rect, value is byte index ? style.Text.Hex[index] : MissingByteText);
    }

    private void DrawAscii(DrawingContext context, HexViewportCell cell, Rect rect, bool isReference)
    {
        // Selection colors the hex cell only. Search ranges already have a continuous background.
        CellStyle style = GetCellStyle(cell, selected: false, isReference);
        if (style.State == HexViewportCellVisualState.Changed)
        {
            DrawRoundedRectangle(context, style.Background, style.Pen, rect, 3);
        }

        DrawHoverOutline(context, rect, isReference, HoveredAddress == cell.Address, style.State);
        DrawHistoryFeedback(context, cell, rect, isReference);
        char value = ResolveAsciiCharacter(isReference ? cell.ComparisonValue : cell.PrimaryValue, isReference);
        DrawCenteredText(context, rect, style.Text.Ascii[value]);
    }

    private static void DrawCenteredText(DrawingContext context, Rect rect, FormattedText text)
    {
        context.DrawText(text, new Point(
            rect.X + ((rect.Width - text.Width) / 2),
            rect.Y + ((rect.Height - text.Height) / 2)));
    }

    private readonly record struct CellStyle(HexViewportCellVisualState State, CellText Text, IBrush? Background, IPen? Pen);

    private CellStyle GetCellStyle(HexViewportCell cell, bool selected, bool isReference)
    {
        return cell switch
        {
            _ when cell.Decorations.HasFlag(HexViewportCellDecoration.DiagnosticError) => new(HexViewportCellVisualState.Changed, _diagnosticError, DiagnosticErrorBrush, DiagnosticErrorPen),
            _ when cell.Decorations.HasFlag(HexViewportCellDecoration.DiagnosticReference) => new(HexViewportCellVisualState.Selected, _selected, SelectedBrush, SelectedPen),
            _ when selected => new(HexViewportCellVisualState.Selected, _selected, SelectedBrush, SelectedPen),
            { IsSearchMatch: true } when !isReference =>
                new(HexViewportCellVisualState.SearchMatch, _searchMatch, SearchMatchBrush, SearchMatchPen),
            { IsDataChanged: true } when isReference =>
                new(HexViewportCellVisualState.Changed, _referenceChanged, ReferenceChangedBrush, ReferenceChangedPen),
            { IsDataChanged: true } => new(HexViewportCellVisualState.Changed, _changed, ChangedBrush, ChangedPen),
            { IsStructuralChanged: true } => new(HexViewportCellVisualState.Structural, _structural, null, null),
            _ => new(HexViewportCellVisualState.Normal, isReference ? _reference : _normal, null, null),
        };
    }

    internal static bool ShouldDrawHoverOutline(bool isReference, bool isHovered, HexViewportCellVisualState _)
    {
        return !isReference && isHovered;
    }

    private void DrawHoverOutline(DrawingContext context, Rect rect, bool isReference, bool isHovered,
        HexViewportCellVisualState state)
    {
        if (ShouldDrawHoverOutline(isReference, isHovered, state))
        {
            DrawRoundedRectangle(context, null, HoverPen, rect, 3);
        }
    }

    internal static char ResolveAsciiCharacter(byte? value, bool isReference)
    {
        return isReference && value is null
            ? ' '
            : value is >= 0x20 and <= 0x7E ? (char)value.Value : '.';
    }

    private void DrawAsciiSearchRanges(DrawingContext context, ReadOnlyCollection<HexViewportCell> cells, double y)
    {
        int start = 0;
        while (start < cells.Count)
        {
            if (!cells[start].IsSearchMatch)
            {
                start++;
                continue;
            }

            int end = start + 1;
            while (end < cells.Count && cells[end].IsSearchMatch)
            {
                end++;
            }

            Rect first = GetAsciiCellRect(start, y).Deflate(1);
            Rect last = GetAsciiCellRect(end - 1, y).Deflate(1);
            DrawRoundedRectangle(context, SearchMatchBrush, SearchMatchPen,
                new Rect(first.X, first.Y, last.Right - first.X, first.Height), 3);
            start = end;
        }
    }

    private Rect GetCellRect(int index, double y)
    {
        return GetCellRect(index, y, ByteStart, GetCellWidth());
    }

    private Rect GetAsciiCellRect(int index, double y)
    {
        return GetCellRect(index, y, AsciiStart + 2, (AsciiWidth - 4) / HexViewportSnapshot.BytesPerRow);
    }

    private static Rect GetCellRect(int index, double y, double start, double width)
    {
        return new Rect(start + (index * width), y, width, HexViewportSnapshot.RowHeight);
    }

    private double ByteStart => _addressWidth + ColumnGap;
    private double AsciiStart => Bounds.Width - AsciiWidth;

    private double GetCellWidth()
    {
        return Math.Max(1, (AsciiStart - ColumnGap - ByteStart) / HexViewportSnapshot.BytesPerRow);
    }

    private static double GetRowHeight(HexViewportSnapshot snapshot, HexViewportRow row)
    {
        return IsComparisonRowVisible(snapshot, row) ? HexViewportSnapshot.RowHeight * 2 : HexViewportSnapshot.RowHeight;
    }

    private static bool IsComparisonRowVisible(HexViewportSnapshot snapshot, HexViewportRow row)
    {
        return snapshot.ShowComparisonRows && row.HasComparison;
    }
}

internal enum HexViewportCellVisualState
{
    Normal,
    Selected,
    Changed,
    SearchMatch,
    Structural,
}
