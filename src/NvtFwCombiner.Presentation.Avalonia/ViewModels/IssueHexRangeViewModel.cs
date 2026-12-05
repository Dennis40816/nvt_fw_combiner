using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.HexViewport;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Range-only navigation over the immutable inspection capture; no file access or Build authority.</summary>
internal sealed class IssueHexRangeViewModel : ObservableObject
{
    private readonly string _addressSpace;
    private long? _selectedAddress;
    private int _scrollRow;

    internal IssueHexRangeViewModel(string fileName, string addressSpace, ByteRange range,
        FirmwareInspectionCapture capture, ShellTextResources text, Action close)
    {
        FileName = fileName;
        Range = range;
        Capture = capture;
        Text = text;
        _addressSpace = addressSpace;
        CloseCommand = new RelayCommand(close);
        ViewportInteractionCommand = new RelayCommand<HexViewportInteractionIntent>(HandleIntent);
        RangeScrollMaximum = Math.Max(0, BinInspectorViewportAdapter.RangeRows(range, capture.Bytes.Length) -
            HexViewportCapabilityProfile.BinInspector.InitialRows);
        long presentEnd = Math.Min(range.EndExclusive, capture.Bytes.Length);
        PresentBytes = Math.Max(0, presentEnd - range.Start);
        _selectedAddress = PresentBytes > 0 ? range.Start : null;
        if (range.EndExclusive > capture.Bytes.Length)
        {
            _scrollRow = Math.Clamp(BinInspectorViewportAdapter.PresentRows(range, capture.Bytes.Length) - 3,
                0, RangeScrollMaximum);
            _selectedAddress = PresentBytes > 0 ? presentEnd - 1 : null;
        }
        ViewportSnapshot = Project();
    }

    public string FileName { get; }
    public ByteRange Range { get; }
    public FirmwareInspectionCapture Capture { get; }
    public ShellTextResources Text { get; }
    public long PresentBytes { get; }
    public string RangeLabel => MergeIssueText.Range(Range);
    public string SourceRangeLabel => MergeIssueText.SourceRange(Range, Text);
    public bool HasMissingBytes => PresentBytes < Range.Length;
    public string MissingBytesMessage
    {
        get
        {
            if (!HasMissingBytes) { return string.Empty; }
            string missing = MergeIssueText.Range(new ByteRange(Math.Max(Range.Start, Capture.Bytes.Length), Range.Length - PresentBytes));
            return Text.Language == ShellLanguage.ChineseTraditional
                ? FormattableString.Invariant($"{missing} 缺少：{Range.Length - PresentBytes:N0} bytes 超出檔案結尾。")
                : FormattableString.Invariant($"{missing} is missing: {Range.Length - PresentBytes:N0} bytes past the end of the file.");
        }
    }
    public string Summary => Text.Language == ShellLanguage.ChineseTraditional
        ? FormattableString.Invariant($"唯讀 · {PresentBytes:N0} / {Range.Length:N0} bytes")
        : FormattableString.Invariant($"Read-only · {PresentBytes:N0} of {Range.Length:N0} bytes");
    public string EndOfFileLabel => Text.Language == ShellLanguage.ChineseTraditional ? "檔案結尾" : "End of file";
    public string SelectedByteAccessibleLabel
    {
        get
        {
            string selected = _selectedAddress is { } address
                ? FormattableString.Invariant($"0x{address:X6}: 0x{Capture.Bytes.Span[(int)address]:X2}") : string.Empty;
            string absent = PresentBytes < Range.Length
                ? Text.Language == ShellLanguage.ChineseTraditional
                    ? FormattableString.Invariant($"{EndOfFileLabel} 0x{Capture.Bytes.Length:X6} · 缺少 {Range.Length - PresentBytes:N0} bytes")
                    : FormattableString.Invariant($"{EndOfFileLabel} 0x{Capture.Bytes.Length:X6} · {Range.Length - PresentBytes:N0} missing bytes")
                : string.Empty;
            return string.Join(" · ", new[] { selected, absent }.Where(static value => value.Length > 0));
        }
    }

    public int RangeScrollMaximum { get; }
    public int RangeScrollRow
    {
        get => _scrollRow;
        set
        {
            if (SetProperty(ref _scrollRow, Math.Clamp(value, 0, RangeScrollMaximum))) { Publish(); }
        }
    }
    public IRelayCommand CloseCommand { get; }
    public IRelayCommand<HexViewportInteractionIntent> ViewportInteractionCommand { get; }
    public HexViewportSnapshot ViewportSnapshot { get; private set; }

    private HexViewportSnapshot Project()
    {
        return BinInspectorViewportAdapter.CreateRange(
            _addressSpace, Range, Capture.Bytes, RangeScrollRow, _selectedAddress);
    }

    private void Publish()
    {
        ViewportSnapshot = Project();
        OnPropertyChanged(nameof(ViewportSnapshot));
        OnPropertyChanged(nameof(SelectedByteAccessibleLabel));
    }

    private void HandleIntent(HexViewportInteractionIntent intent)
    {
        if (intent.Trigger == HexViewportInteractionTrigger.Scroll)
        {
            RangeScrollRow += intent.Delta;
        }
        else if (intent.Trigger == HexViewportInteractionTrigger.Select && intent.Address is { } address &&
            Range.Contains(address) && address < Capture.Bytes.Length)
        {
            _selectedAddress = address;
            Publish();
        }
        else if (intent.Trigger == HexViewportInteractionTrigger.MoveSelection)
        {
            if (PresentBytes == 0) { RangeScrollRow += Math.Sign(intent.Delta); return; }
            long nextAddress = Math.Clamp((_selectedAddress ?? Range.Start) + intent.Delta,
                Range.Start, Math.Min(Range.EndExclusive, Capture.Bytes.Length) - 1);
            _selectedAddress = nextAddress;
            int row = checked((int)((nextAddress - Range.Start) / HexViewportSnapshot.BytesPerRow));
            int lastVisibleRow = RangeScrollRow + HexViewportCapabilityProfile.BinInspector.InitialRows - 1;
            if (row < RangeScrollRow) { RangeScrollRow = row; }
            else if (row > lastVisibleRow) { RangeScrollRow = row - HexViewportCapabilityProfile.BinInspector.InitialRows + 1; }
            Publish();
        }
    }
}
