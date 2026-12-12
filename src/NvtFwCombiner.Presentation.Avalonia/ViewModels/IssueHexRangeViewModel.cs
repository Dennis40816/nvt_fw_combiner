using CommunityToolkit.Mvvm.Input;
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
        FirmwareInspectionCapture capture, ShellTextResources text, Action close)
    {
        FileName = fileName;
        Range = range;
        Capture = capture;
        Text = text;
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
    public ByteRange Range { get; }
    public FirmwareInspectionCapture Capture { get; }
    public ShellTextResources Text { get; }
    public IRelayCommand CloseCommand { get; }
    public long PresentBytes { get; }
    private long MissingBytes => Range.Length - PresentBytes;
    public string RangeLabel => MergeIssueText.Range(Range);
    public string SourceRangeLabel => MergeIssueText.SourceRange(Range, Text);
    public bool HasMissingBytes => MissingBytes > 0;

    public string MissingBytesMessage
    {
        get
        {
            if (!HasMissingBytes) { return string.Empty; }
            string missing = MergeIssueText.Range(new ByteRange(checked(Range.Start + PresentBytes), MissingBytes));
            return Text.Language == ShellLanguage.ChineseTraditional
                ? FormattableString.Invariant($"{missing} 缺少：{MissingBytes:N0} bytes 超出檔案結尾。")
                : FormattableString.Invariant($"{missing} is missing: {MissingBytes:N0} bytes past the end of the file.");
        }
    }

    public string Summary => Text.Language == ShellLanguage.ChineseTraditional
        ? FormattableString.Invariant($"唯讀 · {PresentBytes:N0} / {Range.Length:N0} bytes")
        : FormattableString.Invariant($"Read-only · {PresentBytes:N0} of {Range.Length:N0} bytes");

    public string EndOfFileLabel => Text.SelectLanguage("End of file", "檔案結尾");

    public override string SelectedByteAccessibleLabel
    {
        get
        {
            string selected = ViewportSnapshot.SelectedAddress is long address
                ? FormattableString.Invariant($"{FormatAddress(address)}: 0x{Capture.Bytes.Span[(int)address]:X2}") : string.Empty;
            if (!HasMissingBytes) { return selected; }

            string absent = Text.Language == ShellLanguage.ChineseTraditional
                ? FormattableString.Invariant($"缺少 {MissingBytes:N0} bytes")
                : FormattableString.Invariant($"{MissingBytes:N0} missing bytes");
            string eof = $"{EndOfFileLabel} {FormatAddress(Capture.Bytes.Length)} · {absent}";
            return selected.Length == 0 ? eof : $"{selected} · {eof}";
        }
    }

    protected override HexViewportSnapshot Project(int firstRow, long? selectedAddress)
    {
        return BinInspectorViewportAdapter.CreateRange(_addressSpace, Range, Capture.Bytes, _presentRows, _totalRows,
            firstRow, selectedAddress);
    }
}
