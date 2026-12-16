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

/// <summary>Host-owned display state and complete reason; no readiness is inferred by the panel.</summary>
internal sealed record OutputLayoutNotice(OutputLayoutNoticeKind Kind, string Title, string Reason,
    IReadOnlyList<CompositionIssueDetail>? Details = null);

/// <summary>A half-open display interval in the published address space.</summary>
internal sealed record OutputLayoutDisplayRange(string Space, long Start, long EndExclusive)
{
    internal long Length => EndExclusive - Start;
}

/// <summary>Stable display identity, independent of localization, observed result and input hash.</summary>
internal sealed record OutputLayoutRowIdentity(string? Space, long? Start, long? End,
    string? Region, string? Slot, string? LogicalGroup)
{
    internal static OutputLayoutRowIdentity For(MemoryCoverageSegmentViewModel segment)
    {
        return segment.IsDeclaredRegion
            ? new(segment.AddressSpaceId, segment.RangeStart, segment.RangeEndExclusive, segment.RegionId, null, null)
            : new(segment.AddressSpaceId, segment.RangeStart, segment.RangeEndExclusive,
                segment.RegionId, segment.SourceSlotId, segment.LogicalCoverageGroupId);
    }
}

/// <summary>One declared slot with its original coverage slices at each display position.</summary>
internal sealed record OutputLayoutArea(MemoryLayoutInputArea Input, long Length,
    IReadOnlyList<(FirmwareAddressedRange Output, long DisplayOffset, IReadOnlyList<MemoryCoverageSegmentViewModel> Members)> Ranges)
{
    internal long DisplayOffset => Ranges[0].DisplayOffset;
}

/// <summary>Passive mapping. Disjoint bands retain the original output coordinates and coverage facts.</summary>
internal sealed record OutputLayoutPanelRow(string Title, IReadOnlyList<MemoryCoverageSegmentViewModel> Members,
    IReadOnlyList<MemoryFocusLaneViewModel> Bands, OutputLayoutArea? Area = null)
{
    internal IReadOnlyList<MemoryCoverageSegmentViewModel> Children => Area is not null
        ? [.. Bands.SelectMany(static band => band.Ranges)] : Primary.ExpandableParts;
    internal MemoryCoverageSegmentViewModel Primary => MemoryCoverageBarProjection.Primary(Members);
    internal OutputLayoutGroupKind Group => GroupFor(Primary) ?? OutputLayoutGroupKind.Context;
    internal string AddressLabel => Area is null ? Primary.AddressRangeLabel :
        string.Join(", ", Bands.Select(static band => band.RangeLabel));
    internal string Size => Area is null ? Primary.SizeValue : OutputLayoutPanelText.KiB(Area.Length);

    internal bool Contains(MemoryCoverageSegmentViewModel segment)
    {
        return Members.Any(member => Matches(member, OutputLayoutRowIdentity.For(segment)));

        static bool Matches(MemoryCoverageSegmentViewModel member, OutputLayoutRowIdentity identity)
        {
            return OutputLayoutRowIdentity.For(member) == identity || member.DisplayParts.Any(part => Matches(part, identity));
        }
    }

    internal static OutputLayoutGroupKind? GroupFor(MemoryCoverageSegmentViewModel segment)
    {
        return segment.IsSelectedForWrite || segment.FillRole == MemoryCoverageFillRole.Conflict ? OutputLayoutGroupKind.Write :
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
    private readonly IReadOnlyDictionary<string, int>? _mappingNumbers;

    internal static OutputLayoutPublication CreatePublication(
        OutputLayoutDisplayContext context, ShellTextResources text, string rangeLabel,
        IEnumerable<MemoryMapRowViewModel> rows, IReadOnlyList<MemoryCoverageSegmentViewModel> segments,
        IEnumerable<MemoryCoverageSegmentViewModel> coverageRows, FirmwareSlotViewModel[] slots,
        GeneralAuthoringAdmissionResult? admission, CapabilityActionAvailability? availability,
        IssueListModel? issues, string summary, MemoryWorkflowDisposition writeDisposition, AuthoringRevision? revision,
        IReadOnlyDictionary<string, int>? mappingNumbers = null, OutputLayoutBankDisplay? bank = null,
        string? sharedInputHint = null, IEnumerable<MemoryFocusLaneViewModel>? focusLanes = null,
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
            summaryText: summary, bank: notice is null ? bank : null, focusLanes: focusLanes,
            rowSegments: rowSegments, contextRows: overview, mappingNumbers: mappingNumbers,
            inputErrors: merge ? slots.Where(static slot => slot.IsSemanticStateError && !slot.IsIssueListed)
                .Select(static slot => slot.OutputLayoutErrorText) : null,
            blockingInputIssueCount: listedErrors,
            blockedInputListed: MergeIssuePresentationViewModel.ListsBlockedInput(context.Pending, slots), context: context)
        {
            // Only a file without its inspection result hides the map; a finished, statusless slot keeps it.
            AwaitingInspection = slots.Any(static slot => slot.HasFile && ((slot.CurrentInspectionProjection is null &&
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
        string summaryText = "", bool canRequestIssue = false,
        OutputLayoutBankDisplay? bank = null, IEnumerable<MemoryFocusLaneViewModel>? focusLanes = null,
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
        FocusLanes = Array.AsReadOnly((focusLanes ?? []).ToArray());
        IReadOnlyList<MemoryLayoutInputArea> inputs = context?.Layout?.WorkflowId is ExperienceIds.StandardMerge or ExperienceIds.AbMerge
            ? InputAreas!.Values : [];
        ByFile = inputs.Count > 0 && inputs.Sum(static input => input.OutputRanges.Sum(static output => output.Range.Length)) == DisplayCapacity;
        DisplayAreas = CreateDisplayAreas(inputs);
        Rows = CreateRows(context?.Layout?.WorkflowId);
    }

    private System.Collections.ObjectModel.ReadOnlyCollection<OutputLayoutArea> CreateDisplayAreas(IReadOnlyList<MemoryLayoutInputArea> inputs)
    {
        // Keep physical gaps for unmapped bytes and initialization without an input.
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
                ranges.Add((output, ByFile ? offset : output.Range.Start, members.AsReadOnly()));
                offset = checked(offset + output.Range.Length);
            }
            areas.Add(new(input, offset - start, ranges.AsReadOnly()));
        }
        return areas.AsReadOnly();
    }

    private System.Collections.ObjectModel.ReadOnlyCollection<OutputLayoutPanelRow> CreateRows(string? workflow)
    {
        var rows = new List<OutputLayoutPanelRow>();
        var assigned = new HashSet<MemoryCoverageSegmentViewModel>();
        foreach (OutputLayoutArea area in DisplayAreas)
        {
            string title = OutputLayoutPanelText.InputTitle(area.Input, workflow == ExperienceIds.AbMerge);
            MemoryFocusLaneViewModel[] bands = [.. area.Ranges.Select(part => new MemoryFocusLaneViewModel(part.Members, Text, title))];
            MemoryCoverageSegmentViewModel[] members = [.. bands.SelectMany(static band => band.Ranges)];
            assigned.UnionWith(members);
            rows.Add(new(title, members, bands, area));
        }

        MemoryCoverageSegmentViewModel[] remaining = [.. RowSegments
            .Where(segment => segment.IsPrimaryContent && IsListed(segment) && RangeFor(segment) is not null && !assigned.Contains(segment))
            .OrderBy(static segment => segment.AddressSpaceId, StringComparer.Ordinal).ThenBy(static segment => segment.RangeStart)];
        bool fixedMerge = workflow is ExperienceIds.StandardMerge or ExperienceIds.AbMerge;
        bool focus = workflow == ExperienceIds.CtrlRamReplace || FocusLanes.Count > 0;
        // Mapping ids and published endpoint boundaries take precedence over adjacent artifact runs.
        IReadOnlyList<MemoryCoverageSegmentViewModel> physical = focus || _mappingNumbers is not null
            ? remaining : MemoryCoverageBarProjection.CoalesceContent(remaining, Text);
        foreach (MemoryCoverageSegmentViewModel segment in physical)
        {
            string title = MappingTitle(segment) ?? segment.DisplayTitle;
            MemoryFocusLaneViewModel? lane = focus ? FocusLanes.FirstOrDefault(candidate =>
                candidate.Ranges.Any(range => OutputLayoutRowIdentity.For(range) == OutputLayoutRowIdentity.For(segment))) : null;
            if (!focus && !fixedMerge && segment.IsSelectedForWrite && segment.FillRole != MemoryCoverageFillRole.Conflict)
            {
                lane = new([segment], Text, title);
            }
            rows.Add(new(title, [segment], lane is null ? [] : [lane]));
        }
        if (!ByFile) { rows.Sort(static (a, b) => Nullable.Compare(a.Members[0].RangeStart, b.Members[0].RangeStart)); }
        return rows.AsReadOnly();
    }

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

    internal string? MappingNumber(MemoryCoverageSegmentViewModel segment)
    {
        return segment.SourceSlotId is { } id && _mappingNumbers is not null && _mappingNumbers.TryGetValue(id, out int number)
            ? FormattableString.Invariant($"{number}") : null;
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

    internal bool HasProblem(MemoryCoverageSegmentViewModel segment)
    {
        return segment.HasAttentionDiagnostic || segment.FillRole == MemoryCoverageFillRole.Conflict ||
            Segments.Any(other => other.FillRole == MemoryCoverageFillRole.Conflict &&
                other.AddressSpaceId == segment.AddressSpaceId && other.RangeStart < segment.RangeEndExclusive &&
                segment.RangeStart < other.RangeEndExclusive &&
                (segment.DisplayRanges is null || segment.DisplayRanges.Any(range =>
                    range.Start < other.RangeEndExclusive && other.RangeStart < range.EndExclusive)));
    }

    internal static bool IsListed(MemoryCoverageSegmentViewModel segment)
    {
        // Reference-colored context has no region heading; named content roles retain theirs.
        // Inspect original parts too, so a display run cannot hide a named region or an exception.
        return segment.ContentRole != MemoryContentRole.Unmapped && (segment.Disposition != MemoryWorkflowDisposition.Kept ||
            segment.HasAttentionDiagnostic || OutputLayoutPanelText.HasBadge(segment) ||
            segment.ContentRole is MemoryContentRole.CtrlRam or MemoryContentRole.Reserved or MemoryContentRole.CustomerInformation ||
            (segment.RegionId is not null && segment.FillRole != MemoryCoverageFillRole.Kept) ||
            segment.DisplayParts.Any(IsListed));
    }

    public MemoryLayoutFactSet<MemoryLayoutInputArea>? InputAreas { get; }
    internal bool ByFile { get; }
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
    public IReadOnlyList<MemoryFocusLaneViewModel> FocusLanes { get; }

    internal static OutputLayoutDisplayRange? RangeFor(MemoryCoverageSegmentViewModel segment)
    {
        return segment.RangeStart is { } start && segment.RangeEndExclusive is { } end && segment.AddressSpaceId is { Length: > 0 } space
            ? new(space, start, end) : null;
    }
}
