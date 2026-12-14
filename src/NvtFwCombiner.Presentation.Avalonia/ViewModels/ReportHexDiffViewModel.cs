using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Presentation.Avalonia.HexViewport;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Range-bound, read-only replay of Report before/output bytes.</summary>
internal sealed partial class ReportHexDiffViewModel : HexRangeViewModel
{
    private readonly CompositionRunInspectionSnapshot? _verifiedSnapshot;
    private readonly ReportHexDiffSource _source;
    private readonly ShellTextResources _text;
    private readonly bool _snapshotWasRejected;
    private OutputDifferenceReplaySegment? _replay;

    internal static ReportHexDiffViewModel Create(
        CompositionRunInspectionSnapshot? snapshot, ReportHexDiffSource source,
        string reportRunId, long reportOutputSize, string reportOutputSha256, ShellLanguage language)
    {
        int size = reportOutputSize is > 0 and <= int.MaxValue && source.HasValidRanges ? (int)reportOutputSize : 0;
        bool verified = snapshot is not null && size > 0 && snapshot.OutputBytes.Length == size &&
            snapshot.RunId == reportRunId && snapshot.OutputSha256.Equals(reportOutputSha256, StringComparison.OrdinalIgnoreCase);
        return new(verified ? snapshot : null, source, language, size, snapshot is not null && !verified);
    }

    private ReportHexDiffViewModel(CompositionRunInspectionSnapshot? verifiedSnapshot, ReportHexDiffSource source,
        ShellLanguage language, int size, bool snapshotWasRejected)
    {
        _verifiedSnapshot = verifiedSnapshot;
        _source = source;
        _text = ShellTextResources.For(language);
        _snapshotWasRejected = snapshotWasRejected;
        TotalByteCount = size;
        if (size > 0 && HasDifferenceWorkspace)
        {
            SelectedRange = Ranges[0];
        }
        else
        {
            ShowReplay(0, null);
        }
    }

    public string OutputSpaceId => _verifiedSnapshot?.OutputSpaceId ?? _source.OutputSpaceId;
    public string ReferenceSpaceId => _verifiedSnapshot?.ReferenceSpaceId ?? "reported-reference";
    public int TotalByteCount { get; }
    public int TotalRowCount => RowCount(TotalByteCount);
    public bool HasDifferenceWorkspace => Ranges.Count > 0;
    public IReadOnlyList<ReportHexDiffRangeViewModel> Ranges => _source.NavigatorRows;
    internal int MaterializedRangeCount => _source.MaterializedCount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAvailable), nameof(IsReportedRangeMode), nameof(HasNoViewportBytes),
        nameof(AvailabilityTitle), nameof(AvailabilityDetail))]
    public partial ReportHexDiffRangeViewModel? SelectedRange { get; set; }

    [ObservableProperty]
    public partial bool ShowOriginalRows { get; set; }

    public bool IsAvailable => _verifiedSnapshot is not null || _replay is not null;
    public bool IsReportedRangeMode => _verifiedSnapshot is null && _replay is not null;
    public bool HasNoViewportBytes => _replay is null;

    public string AvailabilityTitle => _verifiedSnapshot is not null
        ? _text.SelectLanguage("Complete Hex Diff", "完整 Hex Diff")
        : IsReportedRangeMode
            ? _text.SelectLanguage("Replayable Report Hex Diff", "可重播的報告 Hex Diff")
            : _text.SelectLanguage("Hex Diff unavailable", "無法使用 Hex Diff");

    public string AvailabilityDetail => _verifiedSnapshot switch
    {
        not null => _text.SelectLanguage(
            $"Verified {OutputSpaceId} output against {ReferenceSpaceId} from the same run.",
            $"已用同一次執行的 {ReferenceSpaceId} 驗證 {OutputSpaceId} output。"),
        _ when IsReportedRangeMode && _snapshotWasRejected => _text.SelectLanguage(
            "The in-session bytes do not match this report; the exact persisted range replay is shown.",
            "目前 session bytes 與此報告不相符；顯示報告保留的完整 range replay。"),
        _ when IsReportedRangeMode => _text.SelectLanguage(
            "The persisted range contains complete before/output bytes and aligned context.",
            "報告 range 已保留完整變更前／輸出 bytes 與對齊 context。"),
        _ when TotalByteCount == 0 => _text.SelectLanguage(
            "The reported ranges do not fit the declared output bounds.",
            "已報告區段不符合宣告的 output 範圍。"),
        _ => SelectedRange?.ReplayCoverage ?? _text.SelectLanguage(
            "Select a reported range to inspect its bytes.",
            "選擇一個報告 range 以檢視 bytes。"),
    };

    public override string SelectedByteAccessibleLabel
    {
        get
        {
            if (ViewportSnapshot.SelectedAddress is not long selected ||
                !ViewportSnapshot.TryGetVisibleCell(selected, out HexViewportCell cell))
            {
                return _text.SelectLanguage("No Hex Diff byte selected.", "尚未選取 Hex Diff 位元組。");
            }

            string address = FormatAddress(selected);
            string output = FormattableString.Invariant($"0x{cell.PrimaryValue:X2}");
            string state = cell.IsDataChanged
                ? _text.SelectLanguage("changed", "已變更")
                : _text.SelectLanguage("unchanged context", "未變更的 context");
            return ShowOriginalRows && cell.ComparisonValue is byte original
                ? _text.SelectLanguage(
                    $"Address {address}, output {output}, original 0x{original:X2}, {state}.",
                    $"位址 {address}，輸出 {output}，原始值 0x{original:X2}，{state}。")
                : _text.SelectLanguage(
                    $"Address {address}, output {output}, {state}.",
                    $"位址 {address}，輸出 {output}，{state}。");
        }
    }

    private bool CanSelectRange(ReportHexDiffRangeViewModel? range)
    {
        return TotalByteCount > 0 && range?.OutputSpaceId == OutputSpaceId && _source.Contains(range);
    }

    [RelayCommand(CanExecute = nameof(CanSelectRange))]
    private void SelectRange(ReportHexDiffRangeViewModel? range)
    {
        if (CanSelectRange(range)) { SelectedRange = range; }
    }

    partial void OnSelectedRangeChanging(ReportHexDiffRangeViewModel? value)
    {
        if (value is not null && !CanSelectRange(value))
        {
            throw new ArgumentOutOfRangeException(nameof(value), "The selected Report Diff range is not owned by this report.");
        }

        if (SelectedRange is not null) { SelectedRange.IsSelected = false; }
    }

    partial void OnSelectedRangeChanged(ReportHexDiffRangeViewModel? value)
    {
        if (value is not null) { value.IsSelected = true; }
        _replay = value is not null && _verifiedSnapshot is not null
            ? OutputDifferenceReplaySegment.CreateWithAlignedContext(
                _verifiedSnapshot.ReferenceBytes, _verifiedSnapshot.OutputBytes, value.Start, value.Length)
            : value?.Replay;
        ShowReplay(0, value?.Start);
    }

    partial void OnShowOriginalRowsChanged(bool value) => ShowReplay(RangeScrollRow, ViewportSnapshot.SelectedAddress);

    private void ShowReplay(int firstRow, long? selectedAddress)
    {
        int visibleRows = ReportHexDiffViewportAdapter.GetLogicalRowBudget(ShowOriginalRows);
        if (_replay is not null && selectedAddress is long address)
        {
            firstRow = FirstRowForSelection(firstRow, _replay.Range, address, visibleRows);
        }

        ShowRange(_replay?.Range, RowCount(_replay?.Range.Length ?? 0) - visibleRows, firstRow, selectedAddress);
    }

    protected override HexViewportSnapshot Project(int firstRow, long? selectedAddress)
    {
        return _replay is not null && SelectedRange is { } range
            ? ReportHexDiffViewportAdapter.Create(OutputSpaceId, TotalByteCount, range.Start, range.Length,
                _replay, firstRow, selectedAddress, ShowOriginalRows)
            : HexViewportSnapshot.Empty(HexViewportCapabilityProfile.ReportDiff, OutputSpaceId);
    }
}
