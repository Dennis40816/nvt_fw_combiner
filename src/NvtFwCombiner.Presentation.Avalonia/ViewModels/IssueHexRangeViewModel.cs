using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.HexViewport;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Displays only the source range and bytes from the same inspection.</summary>
internal sealed class IssueHexRangeViewModel : HexRangeViewModel
{
    private readonly string _addressSpace;
    private readonly int _presentRows;
    private readonly int _totalRows;

    internal IssueHexRangeViewModel(string fileName, string addressSpace, ByteRange range,
        FirmwareInspectionCapture capture, ShellTextResources text, Action close, IReadOnlyList<IssueHexMark>? marks = null)
    {
        FileName = fileName;
        Range = range;
        Capture = capture;
        Text = text;
        Marks = marks ?? [];
        _addressSpace = addressSpace;
        CloseCommand = new RelayCommand(close);

        long end = Math.Min(range.EndExclusive, capture.Bytes.Length);
        PresentBytes = Math.Max(0, end - range.Start);
        _presentRows = RowCount(PresentBytes);
        _totalRows = checked(_presentRows + (HasMissingBytes ? 1 + RowCount(MissingBytes) : 0));
        ByteRange? present = PresentBytes > 0 ? new ByteRange(range.Start, PresentBytes) : null;
        ShowRange(present, _totalRows - HexViewportCapabilityProfile.BinInspector.InitialRows,
            HasMissingBytes ? _presentRows - 3 : 0, HasMissingBytes ? present?.EndExclusive - 1 : present?.Start);
    }

    public string FileName { get; }
    public IReadOnlyList<IssueHexMark> Marks { get; }
    public bool HasMarks => Marks.Count > 0;
    public ByteRange Range { get; }
    public FirmwareInspectionCapture Capture { get; }
    public ShellTextResources Text { get; }
    public IRelayCommand CloseCommand { get; }
    public long PresentBytes { get; }
    private long MissingBytes => Range.Length - PresentBytes;
    public string RangeLabel => AuthoringByteRangeCodec.FormatHalfOpenRange(Range);
    public string SourceRangeLabel => !HasMarks ? MergeIssueText.SourceRange(Range, Text)
        : FormattableString.Invariant($"{Text.Get("IssueHexReadOnly")} · 0x{Marks.Min(mark => mark.Address):X}–0x{Marks.Max(mark => mark.Address):X}");
    public bool HasMissingBytes => MissingBytes > 0;

    public string MissingBytesMessage
    {
        get
        {
            if (!HasMissingBytes) { return string.Empty; }
            string missing = AuthoringByteRangeCodec.FormatHalfOpenRange(new ByteRange(checked(Range.Start + PresentBytes), MissingBytes));
            return Text.FormatInvariant("IssueHexMissingBytes", missing, MissingBytes, FileName);
        }
    }

    public string Summary => Text.FormatInvariant("IssueHexSummary", PresentBytes, Range.Length);

    public string EndOfFileLabel => Text.Get("IssueHexEndOfFile");

    public override string SelectedByteAccessibleLabel
    {
        get
        {
            string selected = ViewportSnapshot.SelectedAddress is long address
                ? FormattableString.Invariant($"{FormatAddress(address)}: 0x{Capture.Bytes.Span[(int)address]:X2}") : string.Empty;
            if (!HasMissingBytes) { return selected; }

            string absent = Text.FormatInvariant("IssueHexMissingByteCount", MissingBytes);
            string eof = $"{EndOfFileLabel} {FormatAddress(Capture.Bytes.Length)} · {absent}";
            return selected.Length == 0 ? eof : $"{selected} · {eof}";
        }
    }

    protected override HexViewportSnapshot Project(int firstRow, long? selectedAddress)
    {
        HexViewportSnapshot snapshot = BinInspectorViewportAdapter.CreateRange(_addressSpace, Range, Capture.Bytes, _presentRows, _totalRows,
            firstRow, selectedAddress);
        if (Marks.Count == 0) { return snapshot; }
        HexViewportRow[] rows = [.. snapshot.Rows.Select(row => new HexViewportRow(row.Address, row.Cells.Select(cell =>
            Marks.FirstOrDefault(mark => mark.Address == cell.Address) is { } mark ? cell with
            { Decorations = mark.IsError ? HexViewportCellDecoration.DiagnosticError : HexViewportCellDecoration.DiagnosticReference } : cell)))];
        return new(snapshot.Profile, snapshot.AddressSpaceId, snapshot.DocumentLength, snapshot.StartAddress,
            rows, selectedAddress, false);
    }
}

internal sealed record IssueHexMark(long Address, bool IsError, string Label);
