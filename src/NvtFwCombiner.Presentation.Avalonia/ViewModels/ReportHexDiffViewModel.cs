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
    private readonly long _reportOutputSize;
    private readonly string _reportSourceName;
    private OutputDifferenceReplaySegment? _replay;

    private (string Visible, string Diagnostic)? SnapshotMismatchMessages { get; }

    internal static ReportHexDiffViewModel Create(
        CompositionRunInspectionSnapshot? snapshot, ReportHexDiffSource source,
        string reportRunId, long reportOutputSize, string reportOutputSha256, ShellLanguage language,
        string reportSourceName)
    {
        int size = reportOutputSize is > 0 and <= int.MaxValue && source.HasValidRanges ? (int)reportOutputSize : 0;
        // The snapshot holds the composition payload. An appended footer follows it and is not part of the comparison.
        bool verified = snapshot is not null && size > 0 && snapshot.OutputBytes.Length <= size &&
            snapshot.RunId == reportRunId && snapshot.OutputSha256.Equals(reportOutputSha256, StringComparison.OrdinalIgnoreCase);
        (string Visible, string Diagnostic)? mismatchMessages = null;
        if (snapshot is not null && !verified)
        {
            ShellTextResources text = ShellTextResources.For(language);
            mismatchMessages = (
                text.FormatInvariant("ReportHexDiffSessionMismatch", reportOutputSize, snapshot.OutputBytes.Length),
                text.FormatInvariant("ReportHexDiffSessionMismatchDiagnostic", reportRunId, reportOutputSize,
                    ReportReviewViewModel.Shorten(reportOutputSha256, 16), snapshot.RunId, snapshot.OutputBytes.Length,
                    ReportReviewViewModel.Shorten(snapshot.OutputSha256, 16)));
        }

        return new(verified ? snapshot : null, source, language, verified ? snapshot!.OutputBytes.Length : size,
            reportOutputSize, reportSourceName, mismatchMessages);
    }

    private ReportHexDiffViewModel(CompositionRunInspectionSnapshot? verifiedSnapshot, ReportHexDiffSource source,
        ShellLanguage language, int size, long reportOutputSize, string reportSourceName,
        (string Visible, string Diagnostic)? mismatchMessages)
    {
        _verifiedSnapshot = verifiedSnapshot;
        _source = source;
        _text = ShellTextResources.For(language);
        SnapshotMismatchMessages = mismatchMessages;
        _reportOutputSize = reportOutputSize;
        _reportSourceName = reportSourceName;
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
        nameof(AvailabilityTitle), nameof(AvailabilityDetail), nameof(AvailabilitySummary))]
    public partial ReportHexDiffRangeViewModel? SelectedRange { get; set; }

    [ObservableProperty]
    public partial bool ShowOriginalRows { get; set; }

    public bool IsAvailable => _verifiedSnapshot is not null || _replay is not null;
    public bool IsReportedRangeMode => _verifiedSnapshot is null && _replay is not null;
    public bool HasNoViewportBytes => _replay is null;

    public string AvailabilityTitle => _verifiedSnapshot is not null
        ? _text.Get("ReportHexDiffComplete")
        : IsReportedRangeMode
            ? _text.Get("ReportHexDiffReplayable")
            : _text.Get("ReportHexDiffUnavailable");

    public string AvailabilitySummary => HasNoViewportBytes ? AvailabilityTitle : AvailabilityDetail;

    /// <summary>Original report and session identifiers retained for the mismatch tooltip.</summary>
    public string AvailabilityDiagnostic => SnapshotMismatchMessages?.Diagnostic ?? string.Empty;

    public string AvailabilityDetail => _verifiedSnapshot switch
    {
        not null => _text.Format("ReportHexDiffVerified", OutputSpaceId, ReferenceSpaceId),
        _ when IsReportedRangeMode && SnapshotMismatchMessages is { } mismatch => mismatch.Visible,
        _ when IsReportedRangeMode => _text.Get("ReportHexDiffCompleteRange"),
        _ when TotalByteCount == 0 => _text.FormatInvariant("ReportHexDiffInvalidRange", _reportOutputSize, _reportSourceName),
        _ => SelectedRange?.ReplayCoverage ?? _text.Get("ReportHexDiffSelectRange"),
    };

    public override string SelectedByteAccessibleLabel
    {
        get
        {
            if (ViewportSnapshot.SelectedAddress is not long selected ||
                !ViewportSnapshot.TryGetVisibleCell(selected, out HexViewportCell cell))
            {
                return _text.Get("ReportHexDiffNoSelection");
            }

            string address = FormatAddress(selected);
            string output = FormattableString.Invariant($"0x{cell.PrimaryValue:X2}");
            string state = cell.IsDataChanged
                ? _text.Get("ReportHexDiffChanged")
                : _text.Get("ReportHexDiffUnchanged");
            return ShowOriginalRows && cell.ComparisonValue is byte original
                ? _text.Format("ReportHexDiffSelectedByteWithOriginal", address, output, original, state)
                : _text.Format("ReportHexDiffSelectedByte", address, output, state);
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
