// Copyright (c) 2026 Dennis Liu. All rights reserved.
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal enum OutputLayoutNoticeKind { Waiting, Blocked, Unavailable }
internal enum OutputLayoutGroupKind { Write, Kept, NotWritten, Context }

/// <summary>Typed display preparation; pending, available and unavailable geometry share one lifetime.</summary>
internal sealed record OutputLayoutDisplayContext(
    MemoryLayoutSnapshot? Layout = null, MemoryLayoutPendingDisplay? Pending = null, bool IsUnavailable = false,
    MemoryLayoutBankLocator? Viewport = null);

/// <summary>The host owns bank availability, labels and the viewed-bank command in one publication.</summary>
internal sealed record OutputLayoutBankDisplay(bool IsViewingBankB, string BankALabel,
    string BankBLabel, IRelayCommand<bool> SelectBankCommand);

/// <summary>Connects a typed overview row to its original lane members without deriving a region from text.</summary>
internal sealed record OutputLayoutLaneLink(OutputLayoutRowIdentity Row, MemoryFocusLaneViewModel Lane);

/// <summary>Host-owned display state and complete reason; no readiness is inferred by the panel.</summary>
internal sealed record OutputLayoutNotice(OutputLayoutNoticeKind Kind, string Title, string Reason,
    IReadOnlyList<CompositionIssueDetail>? Details = null);

/// <summary>Optional host-owned display coordinates where the old segment has only formatted range text.</summary>
internal sealed record OutputLayoutDisplayRange(string Space, long Start, long EndExclusive)
{
    internal long Length => EndExclusive - Start;
    internal double Center => Start + (Length / 2d);
}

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

/// <summary>One declared slot with its original coverage slices at each display position.</summary>
internal sealed record OutputLayoutArea(MemoryLayoutInputArea Input, long Length,
    IReadOnlyList<(FirmwareAddressedRange Output, long DisplayOffset, IReadOnlyList<MemoryCoverageSegmentViewModel> Members)> Ranges)
{
    internal long DisplayOffset => Ranges[0].DisplayOffset;
}

/// <summary>A numbered display run. Members retain their original details and physical geometry.</summary>
internal sealed record OutputLayoutPanelRow(int FirstPin, IReadOnlyList<MemoryCoverageSegmentViewModel> Members,
    OutputLayoutGroupKind Group, OutputLayoutDisplayRange Range, string? Label)
{
    internal string AddressLabel => Members.Count == 1 ? Members[0].AddressRangeLabel
        : OutputLayoutPanelText.AddressRange(Range.Start, Range.EndExclusive);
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

    internal static OutputLayoutPublication CreatePublication(
        OutputLayoutDisplayContext context, ShellTextResources text, string rangeLabel,
        IEnumerable<MemoryMapRowViewModel> rows, IReadOnlyList<MemoryCoverageSegmentViewModel> segments,
        IEnumerable<MemoryCoverageSegmentViewModel> coverageRows, FirmwareSlotViewModel[] slots,
        GeneralAuthoringAdmissionResult? admission, CapabilityActionAvailability? availability,
        IssueListModel? issues, string summary, MemoryWorkflowDisposition writeDisposition, AuthoringRevision? revision,
        IReadOnlyDictionary<string, int>? mappingNumbers = null, OutputLayoutBankDisplay? bank = null,
        string? sharedInputHint = null, IEnumerable<OutputLayoutLaneLink>? laneLinks = null,
        IReadOnlyList<MemoryCoverageSegmentViewModel>? rowSegments = null,
        IReadOnlyList<MemoryCoverageSegmentViewModel>? overview = null)
    {
        bool merge = writeDisposition == MemoryWorkflowDisposition.WillWrite;
        MemoryMapRowViewModel[] currentRows = [.. rows];
        OutputLayoutNotice? notice = context.IsUnavailable
            ? new(OutputLayoutNoticeKind.Unavailable, text.MemoryLayoutUnavailableTitle, text.MemoryLayoutUnavailableDetail)
            : context.Pending is { } pending ? new(
                pending.Readiness == MemoryLayoutReadiness.Blocked ? OutputLayoutNoticeKind.Blocked : OutputLayoutNoticeKind.Waiting,
                rangeLabel, currentRows.FirstOrDefault()?.Detail ?? string.Empty) : null;
        if (!context.IsUnavailable && admission is { IsAdmitted: false } && availability is not null &&
            !segments.Any(static segment => segment.FillRole == MemoryCoverageFillRole.Conflict))
        {
            // A rejected draft may still have an accepted session with no availability blockers.
            var blocker = IssueCardViewModel.FromBuildAvailability(availability, slots, text, false, string.Empty, admission);
            notice = merge
                ? new(OutputLayoutNoticeKind.Blocked, blocker.Subject,
                    string.Join(" ", new[] { blocker.Summary, blocker.DiagnosticCode }.Where(static value => !string.IsNullOrWhiteSpace(value))),
                    [.. admission.Issues.Select(static issue => new CompositionIssueGeneralDetail(issue))])
                : new(OutputLayoutNoticeKind.Blocked, blocker.Subject, blocker.AutomationText);
        }

        IReadOnlyList<MemoryCoverageSegmentViewModel> rail = overview ?? segments;
        (string start, string end) = MemoryCoverageBarProjection.OuterAddresses(rail);
        (int slotErrors, long listedErrors) = MergeIssuePresentationViewModel.CountInputErrors(slots, issues);
        int warnings = merge && slots.Length == 0 ? CountDiagnostics(segments, MemoryDiagnosticSeverity.Warning)
            : slots.Count(static slot => slot.IsInputInspectionWarning);
        int errors = admission is { Issues.Count: > 0 } ? admission.Issues.Count
            : merge && slotErrors == 0 ? CountDiagnostics(segments, MemoryDiagnosticSeverity.Error) : slotErrors;
        var panel = new OutputLayoutPanelModel(rail, string.Empty, rangeLabel, start, end, coverageRows,
            warnings, errors, notice, writeDisposition, text, sharedInputHint,
            rowOptions: (rowSegments ?? segments).Where(static segment => segment.FillRole == MemoryCoverageFillRole.Conflict)
                .Select(static segment => new OutputLayoutRowOptions(OutputLayoutRowIdentity.For(segment), OutputLayoutGroupKind.Write)),
            summaryText: summary, bank: notice is null ? bank : null, laneLinks: laneLinks,
            rowSegments: rowSegments, contextRows: overview, mappingNumbers: mappingNumbers,
            inputErrors: merge ? slots.Where(static slot => slot.IsSemanticStateError && !slot.IsIssueListed)
                .Select(static slot => slot.OutputLayoutErrorText) : null,
            blockingInputIssueCount: listedErrors,
            blockedInputListed: MergeIssuePresentationViewModel.ListsBlockedInput(context.Pending, slots), context: context)
        {
            // Only a file without its inspection result hides the map; a finished, statusless slot keeps it.
            AwaitingInspection = merge && slots.Any(static slot => slot.HasFile && ((slot.CurrentInspectionProjection is null &&
                !slot.HasInputInspectionStatus) || FirmwareInspectionProjection.RequiresLayoutWithdrawal(slot))),
        };
        return new(rangeLabel, Array.AsReadOnly(currentRows), overview is null ? panel.Segments : Array.AsReadOnly(segments.ToArray()),
            panel.CoverageRows, revision, panel, merge ? context.Layout : null);
    }

    private static int CountDiagnostics(IEnumerable<MemoryCoverageSegmentViewModel> segments, MemoryDiagnosticSeverity severity)
    {
        return segments.Where(segment => segment.DiagnosticSeverity == severity)
            .DistinctBy(static segment => segment.SourceSlotId ?? segment.LogicalCoverageGroupId, StringComparer.Ordinal).Count();
    }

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
        IEnumerable<string>? inputErrors = null,
        IReadOnlyDictionary<string, int>? mappingNumbers = null,
        long blockingInputIssueCount = 0, bool blockedInputListed = false, OutputLayoutDisplayContext? context = null)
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
        RowSegments = rowSegments is null || ReferenceEquals(rowSegments, segments) ? Segments : Array.AsReadOnly(rowSegments.ToArray());
        CoverageRows = Array.AsReadOnly((coverageRows ?? []).ToArray());
        ContextRows = ReferenceEquals(contextRows, segments) ? Segments : Array.AsReadOnly((contextRows ?? []).ToArray());
        InputAreas = context?.Layout?.InputAreas;
        DisplayCapacity = context?.Viewport?.Range.Length ?? context?.Layout?.Capacity;
        CapacityLabel = DisplayCapacity is { } capacity ? OutputLayoutPanelText.KiB(capacity) : capacityLabel;
        BlockingInputIssueCount = blockingInputIssueCount;
        // Issues already names the input that blocks this layout, so the notice is not repeated.
        bool listedInputBlock = blockedInputListed &&
            notice?.Kind == OutputLayoutNoticeKind.Blocked;
        RangeLabel = listedInputBlock ? string.Empty : rangeLabel;
        StartAddress = startAddress;
        EndAddress = endAddress;
        WarningCount = warningCount;
        ErrorCount = errorCount;
        Notice = listedInputBlock ? null : notice;
        WriteDisposition = writeDisposition;
        SharedInputHint = sharedInputHint;
        SummaryText = summaryText;
        CanRequestIssue = canRequestIssue;
        Bank = bank;
        InputErrors = Array.AsReadOnly((inputErrors ?? []).ToArray());
        Text = text ?? ShellTextResources.For(ShellLanguage.English);
        LaneLinks = Array.AsReadOnly((laneLinks ?? []).ToArray());
        _rowOptions = (rowOptions ?? []).ToDictionary(static option => option.Identity);
        foreach (OutputLayoutRowOptions option in _rowOptions.Values)
        {
            if (option.Group is { } group && !Enum.IsDefined(group)) { throw new ArgumentOutOfRangeException(nameof(rowOptions)); }
            if (option.Placement is { } range && (string.IsNullOrWhiteSpace(range.Space) || range.Start < 0 || range.EndExclusive <= range.Start))
            {
                throw new ArgumentOutOfRangeException(nameof(rowOptions));
            }
        }
        DisplayAreas = context?.Layout?.WorkflowId is ExperienceIds.StandardMerge or ExperienceIds.AbMerge
            ? CreateDisplayAreas(InputAreas!.Values) : [];
        Rows = CreateRows(Text);
    }

    private System.Collections.ObjectModel.ReadOnlyCollection<OutputLayoutArea> CreateDisplayAreas(IReadOnlyList<MemoryLayoutInputArea> inputs)
    {
        // Keep physical gaps for unmapped bytes and initialization without an input.
        bool packed = inputs.Sum(static input => input.OutputRanges.Sum(static output => output.Range.Length)) == DisplayCapacity;
        var areas = new List<OutputLayoutArea>(inputs.Count);
        long offset = 0;
        foreach (MemoryLayoutInputArea input in inputs)
        {
            var ranges = new List<(FirmwareAddressedRange, long, IReadOnlyList<MemoryCoverageSegmentViewModel>)>();
            long start = offset;
            foreach (FirmwareAddressedRange output in input.OutputRanges)
            {
                // The application splits shared writes at each input window boundary.
                List<MemoryCoverageSegmentViewModel> members = [.. Segments.Where(segment => segment.IsWithin(output.AddressSpaceId, output.Range))];
                ranges.Add((output, packed ? offset : output.Range.Start, members.AsReadOnly()));
                offset = checked(offset + output.Range.Length);
            }
            areas.Add(new(input, offset - start, ranges.AsReadOnly()));
        }
        return areas.AsReadOnly();
    }

    private System.Collections.ObjectModel.ReadOnlyCollection<OutputLayoutPanelRow> CreateRows(ShellTextResources text)
    {
        // Reuse the old rail's content runs and tiny-range policy, including diagnostic exceptions.
        (MemoryCoverageSegmentViewModel Segment, OutputLayoutDisplayRange? Range)[] ranged =
            [.. RowSegments.Select(segment => (Segment: segment, Range: RangeFor(segment))).Where(static item => item.Range is not null)];
        MemoryCoverageSegmentViewModel[] ordered = [.. ranged.OrderBy(static item => item.Range!.Space, StringComparer.Ordinal)
            .ThenBy(static item => item.Range!.Start).Select(static item => item.Segment)];
        // CtrlRAM rows keep their unlisted neighbours here, so hiding those cannot fold named rows into one.
        IReadOnlyList<MemoryCoverageSegmentViewModel> display = LaneLinks.Count > 0
            ? ordered : MemoryCoverageBarProjection.CoalesceContent([.. ordered.Where(IsListed)], text);
        // Unlisted base context still counts toward the scale, so listing less cannot change what is tiny.
        double scale = ranged.Sum(static item => item.Segment.BarWidth);
        // Number by physical centre only after sorting. An overview can contain a listed detail.
        var rows = new List<OutputLayoutPanelRow>();
        int pin = 1;
        foreach ((List<MemoryCoverageSegmentViewModel> run, OutputLayoutDisplayRange range) in MemoryCoverageBarProjection.Create(display, scale)
            .SelectMany(ListedRuns)
            .Select(run => (Run: run, Range: RunRange(run)))
            .OrderBy(static item => item.Range.Space, StringComparer.Ordinal)
            .ThenBy(static item => item.Range.Center))
        {
            rows.Add(new(pin, run.AsReadOnly(), GroupFor(run[0]), range, MappingLabel(run)));
            pin += run.Count;
        }
        return rows.AsReadOnly();
    }

    // Listed runs are continuous in one address space and all members have display coordinates.
    private OutputLayoutDisplayRange RunRange(List<MemoryCoverageSegmentViewModel> run)
    {
        OutputLayoutDisplayRange first = RangeFor(run[0])!;
        return run.Count == 1 ? first : first with { EndExclusive = RangeFor(run[^1])!.EndExclusive };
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
    private IEnumerable<List<MemoryCoverageSegmentViewModel>> ListedRuns(MemoryCoverageBarItem item)
    {
        OutputLayoutGroupKind group = GroupFor(item.Slices[0]);
        bool uniform = item.Slices.All(slice => slice.IsPrimaryContent && GroupFor(slice) == group);
        return MemoryCoverageBarProjection.AdjacentRuns(
            item.Slices.Where(static slice => slice.IsPrimaryContent && IsListed(slice)), (_, _) => uniform);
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

    public MemoryLayoutFactSet<MemoryLayoutInputArea>? InputAreas { get; }
    internal long? DisplayCapacity { get; }
    internal IReadOnlyList<OutputLayoutArea> DisplayAreas { get; }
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
    /// <summary>Issues error count of the same publication; zero without an Issues list.</summary>
    public long BlockingInputIssueCount { get; }
    public OutputLayoutNotice? Notice { get; }
    internal bool AwaitingInspection { get; private init; }
    internal bool CanShowMap => Notice is null && BlockingInputIssueCount == 0 && !AwaitingInspection;
    public MemoryWorkflowDisposition WriteDisposition { get; }
    public string? SharedInputHint { get; }
    public string SummaryText { get; }
    public bool CanRequestIssue { get; }
    /// <summary>Localized input errors that Issues does not list, counted in ErrorCount.</summary>
    public IReadOnlyList<string> InputErrors { get; }
    public ShellTextResources Text { get; }
    public OutputLayoutBankDisplay? Bank { get; }
    public IReadOnlyList<OutputLayoutLaneLink> LaneLinks { get; }

    private OutputLayoutGroupKind GroupFor(MemoryCoverageSegmentViewModel segment)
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
