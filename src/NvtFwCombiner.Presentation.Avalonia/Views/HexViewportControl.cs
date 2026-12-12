using System.Collections.ObjectModel;
using System.Windows.Input;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Media;
using NvtFwCombiner.Presentation.Avalonia.HexViewport;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Draws one bounded, always-read-only hexadecimal snapshot without source authority.</summary>
public sealed partial class HexViewportControl : Control
{
    private const double MinimumAddressWidth = 112;
    private const double AddressTextStart = 12;
    private const double LabelToByteGap = 8;
    private const double AsciiWidth = 144;
    private const double ColumnGap = 4;
    private const double RowHeight = 25;
    private const int BytesPerRow = 16;

    private double _addressWidth = MinimumAddressWidth;

    internal static readonly StyledProperty<HexViewportSnapshot?> SnapshotProperty =
        AvaloniaProperty.Register<HexViewportControl, HexViewportSnapshot?>(nameof(Snapshot));

    internal static readonly StyledProperty<ICommand?> InteractionCommandProperty =
        AvaloniaProperty.Register<HexViewportControl, ICommand?>(nameof(InteractionCommand));

    internal static readonly StyledProperty<string> ComparisonRowLabelProperty =
        AvaloniaProperty.Register<HexViewportControl, string>(
            nameof(ComparisonRowLabel),
            "orig");

    internal static readonly StyledProperty<bool> IsReducedMotionEnabledProperty =
        AvaloniaProperty.Register<HexViewportControl, bool>(nameof(IsReducedMotionEnabled));

    private FormattedText[] _normalHex = [];
    private FormattedText[] _selectedHex = [];
    private FormattedText[] _changedHex = [];
    private FormattedText[] _structuralHex = [];
    private FormattedText[] _referenceHex = [];
    private FormattedText[] _referenceChangedHex = [];
    private FormattedText[] _searchMatchHex = [];
    private FormattedText[] _normalAscii = [];
    private FormattedText[] _changedAscii = [];
    private FormattedText[] _referenceAscii = [];
    private FormattedText[] _referenceChangedAscii = [];
    private FormattedText[] _structuralAscii = [];
    private FormattedText[] _searchMatchAscii = [];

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
        if (Snapshot is not { } snapshot)
        {
            return;
        }

        RefreshAddressWidth(snapshot);
        if (Bounds.Width <= _addressWidth + AsciiWidth)
        {
            return;
        }

        DrawColumnHeader(context);
        double y = ColumnHeaderHeight;
        var structuralSegments = new Dictionary<int, List<HexViewportStructuralVisualSegment>>();
        foreach (HexViewportRow row in snapshot.Rows)
        {
            if (DrawAbsentRow(context, row, y)) { y += RowHeight; continue; }
            CollectStructuralVisualSegments(structuralSegments, row, y);
            DrawCurrentRow(context, snapshot, row, y);
            y += RowHeight;
            if (IsComparisonRowVisible(snapshot, row))
            {
                DrawReferenceRow(context, row, y);
                y += RowHeight;
            }
        }

        DrawAsciiStructuralBlocks(context, structuralSegments);
    }

    internal bool TryGetCellBounds(long address, out Rect bounds)
    {
        bounds = default;
        if (Snapshot is not { } snapshot)
        {
            return false;
        }

        double y = ColumnHeaderHeight;
        foreach (HexViewportRow row in snapshot.Rows)
        {
            int index = row.CellIndex(address);
            if (index >= 0)
            {
                bounds = GetCellRect(index, y);
                return true;
            }

            y += IsComparisonRowVisible(snapshot, row) ? RowHeight * 2 : RowHeight;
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
        int displayRows = Snapshot is { } snapshot
            ? snapshot.Rows.Sum(row => IsComparisonRowVisible(snapshot, row) ? 2 : 1)
            : 1;
        return new Size(width, ColumnHeaderHeight + Math.Max(RowHeight, displayRows * RowHeight));
    }

    private void RefreshAddressWidth(HexViewportSnapshot snapshot)
    {
        _addressWidth = MinimumAddressWidth;
        if (snapshot.Rows.Count == 0)
        {
            return;
        }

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
            DrawRoundedRectangle(context, rowBrush, null, new Rect(0, y, Bounds.Width, RowHeight), 0);
        }

        if (isSelected)
        {
            DrawRoundedRectangle(context, SelectedBrush, null, new Rect(0, y, _addressWidth, RowHeight), 3);
        }

        DrawText(context, FormatAddress(row.Address), isSelected ? SelectedTextBrush : NormalTextBrush, StrongTypeface, AddressTextStart, y);
        if (row.HasDataChanges || row.HasStructuralBoundary)
        {
            DrawRoundedRectangle(context, ChangedMarkerBrush, null,
                new Rect(_addressWidth - 10, y + ((RowHeight - 5) / 2), 5, 5), 3);
        }

        DrawCells(context, row.Cells, y, selectedIndex, isReference: false);
    }

    private void DrawReferenceRow(DrawingContext context, HexViewportRow row, double y)
    {
        DrawRoundedRectangle(context, ReferenceRowBrush, null, new Rect(0, y, Bounds.Width, RowHeight), 0);
        DrawRoundedRectangle(context, ReferenceMarkerBrush, null, new Rect(2, y + 2, 3, RowHeight - 4), 2);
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

        if (!isReference)
        {
            DrawAsciiSearchRanges(context, cells, y);
        }

        for (int index = 0; index < cells.Count; index++)
        {
            DrawAscii(context, cells[index], GetAsciiCellRect(index, y).Deflate(1), isReference);
        }
    }

    private void DrawByte(DrawingContext context, HexViewportCell cell, Rect rect, bool selected, bool isReference)
    {
        HexViewportCellVisualState state = GetVisualState(cell, selected, isReference);
        (IBrush? background, IPen? pen, FormattedText[] cache) = state switch
        {
            HexViewportCellVisualState.Selected => (SelectedBrush, SelectedPen, _selectedHex),
            HexViewportCellVisualState.SearchMatch => (SearchMatchBrush, SearchMatchPen, _searchMatchHex),
            HexViewportCellVisualState.Changed when isReference =>
                (ReferenceChangedBrush, ReferenceChangedPen, _referenceChangedHex),
            HexViewportCellVisualState.Changed => (ChangedBrush, ChangedPen, _changedHex),
            HexViewportCellVisualState.Structural => (null, null, _structuralHex),
            HexViewportCellVisualState.Normal => (null, null, isReference ? _referenceHex : _normalHex),
            _ => throw new InvalidOperationException($"Unknown Hex cell state {state}."),
        };
        if (background is not null)
        {
            DrawRoundedRectangle(context, background, pen, rect, 3);
        }

        DrawHoverOutline(context, rect, isReference, HoveredAddress == cell.Address, state);
        DrawHistoryFeedback(context, cell, rect, isReference);
        byte? value = isReference ? cell.ComparisonValue : cell.PrimaryValue;
        DrawCenteredText(context, rect, value is byte index
            ? cache[index]
            : CreateText("--", ReferenceTextBrush, NormalTypeface));
    }

    private void DrawAscii(DrawingContext context, HexViewportCell cell, Rect rect, bool isReference)
    {
        // Selection colors the hex cell only. Search ranges already have a continuous background.
        HexViewportCellVisualState state = GetVisualState(cell, selected: false, isReference);
        if (state == HexViewportCellVisualState.Changed)
        {
            DrawRoundedRectangle(context, isReference ? ReferenceChangedBrush : ChangedBrush,
                isReference ? ReferenceChangedPen : ChangedPen, rect, 3);
        }

        DrawHoverOutline(context, rect, isReference, HoveredAddress == cell.Address, state);
        DrawHistoryFeedback(context, cell, rect, isReference);
        FormattedText[] cache = state switch
        {
            HexViewportCellVisualState.SearchMatch => _searchMatchAscii,
            HexViewportCellVisualState.Changed => isReference ? _referenceChangedAscii : _changedAscii,
            HexViewportCellVisualState.Structural => _structuralAscii,
            HexViewportCellVisualState.Normal or HexViewportCellVisualState.Selected =>
                isReference ? _referenceAscii : _normalAscii,
            _ => throw new InvalidOperationException($"Unknown Hex cell state {state}."),
        };
        char value = ResolveAsciiCharacter(isReference ? cell.ComparisonValue : cell.PrimaryValue, isReference);
        DrawCenteredText(context, rect, cache[value]);
    }

    private static void DrawCenteredText(DrawingContext context, Rect rect, FormattedText text)
    {
        context.DrawText(text, new Point(
            rect.X + ((rect.Width - text.Width) / 2),
            rect.Y + ((rect.Height - text.Height) / 2)));
    }

    private static HexViewportCellVisualState GetVisualState(HexViewportCell cell, bool selected, bool isReference)
    {
        return cell switch
        {
            _ when selected => HexViewportCellVisualState.Selected,
            { IsSearchMatch: true } when !isReference => HexViewportCellVisualState.SearchMatch,
            { IsDataChanged: true } => HexViewportCellVisualState.Changed,
            { IsStructuralChanged: true } => HexViewportCellVisualState.Structural,
            _ => HexViewportCellVisualState.Normal,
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
            DrawRoundedRectangle(
                context,
                SearchMatchBrush,
                SearchMatchPen,
                new Rect(first.X, first.Y, last.Right - first.X, first.Height),
                3);
            start = end;
        }
    }

    private Rect GetCellRect(int index, double y)
    {
        double width = GetCellWidth();
        return new Rect(GetByteStart() + (index * width), y, width, RowHeight);
    }

    private Rect GetAsciiCellRect(int index, double y)
    {
        double width = Math.Max(1, (AsciiWidth - 4) / BytesPerRow);
        return new Rect(GetAsciiStart() + 2 + (index * width), y, width, RowHeight);
    }

    private double GetByteStart()
    {
        return _addressWidth + ColumnGap;
    }

    private double GetAsciiStart()
    {
        return Bounds.Width - AsciiWidth;
    }

    private double GetCellWidth()
    {
        return Math.Max(1, (GetAsciiStart() - ColumnGap - GetByteStart()) / BytesPerRow);
    }

    private static bool IsComparisonRowVisible(HexViewportSnapshot snapshot, HexViewportRow row)
    {
        return snapshot.ShowComparisonRows && row.HasComparison;
    }

    private static string FormatAddress(long address)
    {
        return FormattableString.Invariant($"0x{address:X6}");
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
