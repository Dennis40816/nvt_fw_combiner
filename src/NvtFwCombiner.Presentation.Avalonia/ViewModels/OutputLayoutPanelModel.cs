// Copyright (c) 2026 Dennis Liu. All rights reserved.
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Presentation.Avalonia.Views;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal enum OutputLayoutNoticeKind { Waiting, Blocked, Unavailable }
internal enum OutputLayoutGroupKind { Write, Kept, NotWritten, Context }

/// <summary>The host owns bank availability, labels and the viewed-bank command in one publication.</summary>
internal sealed record OutputLayoutBankDisplay(bool IsViewingBankB, string BankALabel,
    string BankBLabel, IRelayCommand<bool> SelectBankCommand);

/// <summary>Connects a typed overview row to its original lane members without deriving a region from text.</summary>
internal sealed record OutputLayoutLaneLink(OutputLayoutRowIdentity Row, MemoryFocusLaneViewModel Lane);

/// <summary>Host-owned display state and complete reason; no readiness is inferred by the panel.</summary>
internal sealed record OutputLayoutNotice(OutputLayoutNoticeKind Kind, string Title, string Reason,
    IReadOnlyList<CompositionIssueDetail>? Details = null);

/// <summary>Optional host-owned display coordinates where the old segment has only formatted range text.</summary>
internal sealed record OutputLayoutDisplayRange(string Space, long Start, long EndExclusive);

/// <summary>Explicit absent-by-default display facts; never inferred from diagnostics or localized labels.</summary>
internal sealed record OutputLayoutRowOptions(OutputLayoutRowIdentity Identity,
    OutputLayoutGroupKind? Group = null, OutputLayoutDisplayRange? Placement = null);

/// <summary>Stable display identity, independent of localization, observed result and input hash.</summary>
internal sealed record OutputLayoutRowIdentity(string? Space, long? Start, long? End,
    string? Region, string? Slot, string? LogicalGroup)
{
    internal static OutputLayoutRowIdentity For(MemoryCoverageSegmentViewModel segment)
    {
        return new(segment.AddressSpaceId, segment.RangeStart, segment.RangeEndExclusive,
            segment.RegionId, segment.SourceSlotId, segment.LogicalCoverageGroupId);
    }
}

/// <summary>A numbered display run. Members retain their original details and physical geometry.</summary>
internal sealed record OutputLayoutPanelRow(int FirstPin, IReadOnlyList<MemoryCoverageSegmentViewModel> Members, OutputLayoutGroupKind Group,
    string? Label = null)
{
    public int LastPin => FirstPin + Members.Count - 1;
    /// <summary>Position of the row in the layout. Automation ids use it.</summary>
    public string Id => FirstPin == LastPin ? FormattableString.Invariant($"{FirstPin}") :
        FormattableString.Invariant($"{FirstPin}–{LastPin}");
    /// <summary>Number shown on the marker. An empty host label means no marker.</summary>
    public string PinLabel => Label ?? Id;
    internal static OutputLayoutGroupKind? GroupFor(MemoryCoverageSegmentViewModel segment)
    {
        return segment.IsSelectedForWrite ? OutputLayoutGroupKind.Write :
        segment.Disposition == MemoryWorkflowDisposition.Kept ? OutputLayoutGroupKind.Kept :
        segment.Disposition == MemoryWorkflowDisposition.Blank ||
        (segment.Disposition == MemoryWorkflowDisposition.Resolved && segment.ContentRole is
            MemoryContentRole.Unmapped or MemoryContentRole.CustomerInformation or MemoryContentRole.Reserved)
            ? OutputLayoutGroupKind.NotWritten : null;
    }
}

/// <summary>
/// Display-only input for the standalone panel. Pass the old map's segments/coverage rows and formatted
/// capacity/range/endpoints from one publication. Notices and issue counts are explicit host inputs.
/// Replace this snapshot, including localized segment strings, when the shell language changes.
/// </summary>
internal sealed class OutputLayoutPanelModel
{
    private readonly IReadOnlyDictionary<OutputLayoutRowIdentity, OutputLayoutRowOptions> _rowOptions;
    private readonly IReadOnlyDictionary<string, int>? _mappingNumbers;

    internal OutputLayoutPanelModel(IEnumerable<MemoryCoverageSegmentViewModel> segments,
        string capacityLabel = "", string rangeLabel = "", string startAddress = "", string endAddress = "",
        IEnumerable<MemoryCoverageSegmentViewModel>? coverageRows = null,
        int warningCount = 0, int errorCount = 0, OutputLayoutNotice? notice = null,
        MemoryWorkflowDisposition writeDisposition = MemoryWorkflowDisposition.WillWrite,
        ShellTextResources? text = null, string? sharedInputHint = null,
        IEnumerable<OutputLayoutRowOptions>? rowOptions = null,
        string summaryText = "", bool canRequestIssue = false,
        OutputLayoutBankDisplay? bank = null, IEnumerable<OutputLayoutLaneLink>? laneLinks = null,
        IEnumerable<MemoryCoverageSegmentViewModel>? rowSegments = null,
        IEnumerable<MemoryCoverageSegmentViewModel>? contextRows = null,
        IEnumerable<string>? inputErrors = null, IEnumerable<string>? inputErrorSlotIds = null,
        IReadOnlyDictionary<string, int>? mappingNumbers = null, IssueListModel? issues = null)
    {
        _mappingNumbers = mappingNumbers;
        ArgumentNullException.ThrowIfNull(segments);
        ArgumentOutOfRangeException.ThrowIfNegative(warningCount);
        ArgumentOutOfRangeException.ThrowIfNegative(errorCount);
        if (notice is not null && !Enum.IsDefined(notice.Kind)) { throw new ArgumentOutOfRangeException(nameof(notice)); }
        if (writeDisposition is not (MemoryWorkflowDisposition.WillWrite or MemoryWorkflowDisposition.WillReplace))
        {
            throw new ArgumentOutOfRangeException(nameof(writeDisposition));
        }
        Segments = Array.AsReadOnly(segments.ToArray());
        RowSegments = Array.AsReadOnly((rowSegments ?? Segments).ToArray());
        CoverageRows = Array.AsReadOnly((coverageRows ?? []).ToArray());
        ContextRows = Array.AsReadOnly((contextRows ?? []).ToArray());
        CapacityLabel = capacityLabel;
        Issues = issues;
        BlockingInputIssueCount = issues?.ErrorCount ?? 0;
        bool listedInputBlock = BlockingInputIssueCount > 0 && notice?.Kind == OutputLayoutNoticeKind.Blocked;
        RangeLabel = listedInputBlock ? string.Empty : rangeLabel;
        StartAddress = startAddress;
        EndAddress = endAddress;
        WarningCount = warningCount;
        ErrorCount = issues is null ? errorCount : checked((int)issues.ErrorCount);
        Notice = listedInputBlock ? null : notice;
        WriteDisposition = writeDisposition;
        SharedInputHint = sharedInputHint;
        SummaryText = summaryText;
        CanRequestIssue = canRequestIssue;
        Bank = bank;
        InputErrors = Array.AsReadOnly((inputErrors ?? []).ToArray());
        InputErrorSlotIds = Array.AsReadOnly((inputErrorSlotIds ?? []).ToArray());
        Text = text ?? ShellTextResources.For(ShellLanguage.English);
        OutputLayoutLaneLink[] links = [.. laneLinks ?? []];
        var zoomByLane = new Dictionary<MemoryFocusLaneViewModel, CtrlRamZoomData?>(ReferenceEqualityComparer.Instance);
        foreach (OutputLayoutLaneLink link in links)
        {
            if (!zoomByLane.ContainsKey(link.Lane))
            {
                zoomByLane.Add(link.Lane, CtrlRamZoomDisplay.FromLane(link.Lane));
            }
        }
        LaneLinks = Array.AsReadOnly(links.Select(link => new OutputLayoutPreparedLaneLink(
            link.Row, link.Lane, zoomByLane[link.Lane])).ToArray());
        _rowOptions = (rowOptions ?? []).ToDictionary(static option => option.Identity);
        foreach (OutputLayoutRowOptions option in _rowOptions.Values)
        {
            if (option.Group is { } group && !Enum.IsDefined(group)) { throw new ArgumentOutOfRangeException(nameof(rowOptions)); }
            if (option.Placement is { } range && (string.IsNullOrWhiteSpace(range.Space) || range.Start < 0 || range.EndExclusive <= range.Start))
            {
                throw new ArgumentOutOfRangeException(nameof(rowOptions));
            }
        }
        Rows = CreateRows(Text);
    }

    private System.Collections.ObjectModel.ReadOnlyCollection<OutputLayoutPanelRow> CreateRows(ShellTextResources text)
    {
        // Reuse the old rail's content runs and tiny-range policy, including diagnostic exceptions.
        MemoryCoverageSegmentViewModel[] ordered = [.. RowSegments.Where(segment => RangeFor(segment) is not null)
            .OrderBy(segment => RangeFor(segment)?.Space, StringComparer.Ordinal).ThenBy(segment => RangeFor(segment)?.Start)];
        // CtrlRAM rows keep their unlisted neighbours here, so hiding those cannot fold named rows into one.
        IReadOnlyList<MemoryCoverageSegmentViewModel> display = LaneLinks.Count > 0
            ? ordered : MemoryCoverageBarProjection.CoalesceContent([.. ordered.Where(IsListed)], text);
        var rows = new List<OutputLayoutPanelRow>();
        int pin = 1;
        // Unlisted base context still counts toward the scale, so listing less cannot change what is tiny.
        double scale = RowSegments.Where(segment => RangeFor(segment) is not null).Sum(static segment => segment.BarWidth);
        foreach (MemoryCoverageBarItem item in MemoryCoverageBarProjection.Create(display, scale))
        {
            MemoryCoverageSegmentViewModel[] primary = [.. item.Slices.Where(static slice => slice.IsPrimaryContent)];
            if (primary.Length == 0 || GroupFor(primary[0]) is not { } commonGroup) { continue; }
            bool uniform = primary.Length == item.Slices.Count && primary.All(slice => GroupFor(slice) == commonGroup);
            foreach (MemoryCoverageSegmentViewModel[] run in ListedRuns(primary, uniform))
            {
                OutputLayoutGroupKind group = GroupFor(run[0]) ?? OutputLayoutGroupKind.Context;
                rows.Add(new(pin, Array.AsReadOnly(run), group));
                pin += run.Length;
            }
        }
        // An overview can contain a listed detail. Number their markers by physical centre,
        // so the bar still reads left to right without changing either range or its facts.
        OutputLayoutPanelRow[] numbered = [.. rows.OrderBy(row => RangeFor(row.Members[0])!.Space, StringComparer.Ordinal)
            .ThenBy(row => RangeFor(row.Members[0])!.Start +
                ((RangeFor(row.Members[^1])!.EndExclusive - RangeFor(row.Members[0])!.Start) / 2d))];
        pin = 1;
        for (int index = 0; index < numbered.Length; index++)
        {
            numbered[index] = numbered[index] with
            {
                FirstPin = pin,
                Label = MappingLabel(numbered[index].Members),
            };
            pin += numbered[index].Members.Count;
        }
        return Array.AsReadOnly(numbered);
    }

    /// <summary>True when markers carry the host's mapping numbers instead of layout positions.</summary>
    internal bool MarksMappings => _mappingNumbers is not null;

    // Existing slot colors keep each mapping consistent between the bar and the list.
    private static readonly string[] MappingFillBrushKeys =
    [
        "NfcMemoryDpFillBrush", "NfcMemoryTpFillBrush", "NfcMemoryLdcFillBrush",
        "NfcMemoryTpBackupFillBrush", "NfcMemoryCtrlRamVnFillBrush", "NfcMemoryCtrlRamNormalFillBrush",
    ];

    /// <summary>Brush of a written mapping block; null retains the segment's fill role.</summary>
    internal string? MappingFillBrushKey(MemoryCoverageSegmentViewModel segment)
    {
        return segment.FillRole == MemoryCoverageFillRole.Source && segment.SourceSlotId is { } id &&
            _mappingNumbers is not null && _mappingNumbers.TryGetValue(id, out int number)
                ? MappingFillBrushKeys[(number - 1) % MappingFillBrushKeys.Length]
                : null;
    }

    internal string? MappingTitle(MemoryCoverageSegmentViewModel segment)
    {
        if (segment.IsSelectedForWrite && segment.SourceSlotId is { } id &&
            _mappingNumbers is not null && _mappingNumbers.TryGetValue(id, out int number))
        {
            SourceCardTextResources text = new(Text.Language);
            return $"{text.Source(number)} · {segment.DisplayTitle}";
        }
        return null;
    }

    internal string? MappingLabel(IEnumerable<MemoryCoverageSegmentViewModel> members)
    {
        if (_mappingNumbers is null) { return null; }
        int[] numbers = [.. members.Select(member => _mappingNumbers.GetValueOrDefault(member.SourceSlotId ?? string.Empty))
            .Where(static number => number > 0).Distinct().Order()];
        return numbers.Length > 1 && numbers[^1] - numbers[0] == numbers.Length - 1
            ? FormattableString.Invariant($"{numbers[0]}–{numbers[^1]}")
            : string.Join(", ", numbers);
    }

    /// <summary>Listed slices of one tiny-range item. A uniform item joins only slices that still touch.</summary>
    private static List<MemoryCoverageSegmentViewModel[]> ListedRuns(MemoryCoverageSegmentViewModel[] slices, bool uniform)
    {
        var runs = new List<MemoryCoverageSegmentViewModel[]>();
        foreach (MemoryCoverageSegmentViewModel slice in slices.Where(IsListed))
        {
            if (uniform && runs.Count > 0 && slice.ImmediatelyFollows(runs[^1][^1]))
            {
                runs[^1] = [.. runs[^1], slice];
            }
            else
            {
                runs.Add([slice]);
            }
        }
        return runs;
    }

    internal static bool IsListed(MemoryCoverageSegmentViewModel segment)
    {
        // Reference-colored context has no region heading; named content roles retain theirs.
        // Inspect original parts too, so a display run cannot hide a named region or an exception.
        return segment.Disposition != MemoryWorkflowDisposition.Kept ||
            segment.HasAttentionDiagnostic || OutputLayoutPanelText.HasBadge(segment) ||
            segment.ContentRole is MemoryContentRole.CtrlRam or MemoryContentRole.Reserved or MemoryContentRole.CustomerInformation ||
            (segment.RegionId is not null && segment.FillRole != MemoryCoverageFillRole.Kept) ||
            segment.DisplayParts.Any(IsListed);
    }

    public IReadOnlyList<MemoryCoverageSegmentViewModel> Segments { get; }
    public IReadOnlyList<MemoryCoverageSegmentViewModel> RowSegments { get; }
    public IReadOnlyList<MemoryCoverageSegmentViewModel> CoverageRows { get; }
    public IReadOnlyList<MemoryCoverageSegmentViewModel> ContextRows { get; }
    public IReadOnlyList<OutputLayoutPanelRow> Rows { get; }
    public string CapacityLabel { get; }
    public string RangeLabel { get; }
    public string StartAddress { get; }
    public string EndAddress { get; }
    public int WarningCount { get; }
    public int ErrorCount { get; }
    internal IssueListModel? Issues { get; }
    public long BlockingInputIssueCount { get; }
    public OutputLayoutNotice? Notice { get; }
    public MemoryWorkflowDisposition WriteDisposition { get; }
    public string? SharedInputHint { get; }
    public string SummaryText { get; }
    public bool CanRequestIssue { get; }
    /// <summary>Existing localized slot diagnostics from the same publication as the error count.</summary>
    public IReadOnlyList<string> InputErrors { get; }
    public IReadOnlyList<string> InputErrorSlotIds { get; }
    public ShellTextResources Text { get; }
    public OutputLayoutBankDisplay? Bank { get; }
    public IReadOnlyList<OutputLayoutPreparedLaneLink> LaneLinks { get; }

    private OutputLayoutGroupKind? GroupFor(MemoryCoverageSegmentViewModel segment)
    {
        return _rowOptions.GetValueOrDefault(OutputLayoutRowIdentity.For(segment))?.Group ??
            OutputLayoutPanelRow.GroupFor(segment) ?? OutputLayoutGroupKind.Context;
    }

    internal OutputLayoutDisplayRange? RangeFor(MemoryCoverageSegmentViewModel segment)
    {
        return segment.RangeStart is { } start && segment.RangeEndExclusive is { } end && segment.AddressSpaceId is { Length: > 0 } space
            ? new(space, start, end) : _rowOptions.GetValueOrDefault(OutputLayoutRowIdentity.For(segment))?.Placement;
    }
}

/// <summary>Zoom geometry is copied once with its original lane for the published panel snapshot.</summary>
internal sealed record OutputLayoutPreparedLaneLink(OutputLayoutRowIdentity Row,
    MemoryFocusLaneViewModel Lane, CtrlRamZoomData? Zoom);
