// Copyright (c) 2026 Dennis Liu. All rights reserved.
using CommunityToolkit.Mvvm.Input;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal enum OutputLayoutNoticeKind { Waiting, Blocked, Unavailable }
/// <summary>Typed display preparation; pending, available and unavailable geometry share one lifetime.</summary>
internal sealed record OutputLayoutDisplayContext(
    MemoryLayoutSnapshot? Layout = null, MemoryLayoutPendingDisplay? Pending = null, bool IsUnavailable = false,
    MemoryLayoutBankLocator? Viewport = null, string DeviceLabel = "", GeneralAuthoringAdmissionResult? Admission = null);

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

/// <summary>
/// Display-only input for the standalone panel. Pass the old map's segments/coverage rows and formatted
/// capacity/range/endpoints from one publication. Notices and issue counts are explicit host inputs.
/// Replace this snapshot, including localized segment strings, when the shell language changes.
/// </summary>
internal sealed class OutputLayoutPanelModel
{

    internal static OutputLayoutPublication CreatePublication(
        OutputLayoutDisplayContext context, ShellTextResources text, string rangeLabel,
        IEnumerable<MemoryMapRowViewModel> rows, IReadOnlyList<MemoryCoverageSegmentViewModel> segments,
        IEnumerable<MemoryCoverageSegmentViewModel> coverageRows, FirmwareSlotViewModel[] slots,
        GeneralAuthoringAdmissionResult? admission, CapabilityActionAvailability? availability,
        IssueListModel? issues, string summary, MemoryWorkflowDisposition writeDisposition, AuthoringRevision? revision,
        IReadOnlyDictionary<string, int>? mappingNumbers = null, OutputLayoutBankDisplay? bank = null,
        string? sharedInputHint = null,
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
                    string.Join(Environment.NewLine, new[] { blocker.Summary, string.Join(" · ", admission.Issues.SelectMany(static issue => issue.MappingIds).Distinct(StringComparer.Ordinal)) }
                        .Where(static line => line.Length > 0)),
                    [.. admission.Issues.Select(static issue => new CompositionIssueGeneralDetail(issue))])
                : new(OutputLayoutNoticeKind.Blocked, blocker.Subject, blocker.AutomationText);
        }

        IReadOnlyList<MemoryCoverageSegmentViewModel> rail = overview ?? segments;
        (string start, string end) = OutputLayoutPublication.OuterAddresses(rail);
        (int slotErrors, long listedErrors) = MergeIssuePresentationViewModel.CountInputErrors(slots, issues);
        int warnings = merge && slots.Length == 0 ? CountDiagnostics(segments, MemoryDiagnosticSeverity.Warning)
            : slots.Count(static slot => slot.IsInputInspectionWarning);
        int errors = admission is { Issues.Count: > 0 } ? admission.Issues.Count
            : merge && slotErrors == 0 ? CountDiagnostics(segments, MemoryDiagnosticSeverity.Error) : slotErrors;
        var panel = new OutputLayoutPanelModel(rail, string.Empty, rangeLabel, start, end, coverageRows,
            warnings, errors, notice, writeDisposition, text, sharedInputHint,
            summaryText: summary, bank: notice is null ? bank : null,
            rowSegments: rowSegments, contextRows: overview, mappingNumbers: mappingNumbers,
            inputErrors: merge ? slots.Where(static slot => slot.IsSemanticStateError && !slot.IsIssueListed)
                .Select(static slot => slot.OutputLayoutErrorText) : null,
            blockingInputIssueCount: listedErrors,
            blockedInputListed: MergeIssuePresentationViewModel.ListsBlockedInput(context.Pending, slots), context: context with { Admission = admission }, inputSlots: slots)
        {
            // Only a file without its inspection result hides the map; a finished, statusless slot keeps it.
            AwaitingInspection = merge && slots.Any(static slot => slot.HasFile && ((slot.CurrentInspectionProjection is null &&
                !slot.HasInputInspectionStatus) || FirmwareInspectionProjection.RequiresLayoutWithdrawal(slot))),
        };
        if (context.Layout is { } layout)
        {
            IReadOnlyList<MemoryLayoutConflict> conflicts = MemoryLayoutProjector.ProjectAdmissionConflicts(admission, layout.Capacity);
            IReadOnlyDictionary<string, MemoryLayoutNodeProblems> problems = MemoryLayoutProjector.FindNodeProblems(layout, panel.NodeRoots, conflicts);
            var nodes = panel.Nodes.SelectMany(root => root.Children.Prepend(root)).ToDictionary(node => node.Id);
            foreach (OutputLayoutNodeViewModel node in panel.Nodes) { node.ApplyProblems(problems, text, nodes); }
        }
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
        OutputLayoutBankDisplay? bank = null,
        IEnumerable<MemoryCoverageSegmentViewModel>? rowSegments = null,
        IEnumerable<MemoryCoverageSegmentViewModel>? contextRows = null,
        IEnumerable<string>? inputErrors = null,
        IReadOnlyDictionary<string, int>? mappingNumbers = null,
        long blockingInputIssueCount = 0, bool blockedInputListed = false, OutputLayoutDisplayContext? context = null,
        FirmwareSlotViewModel[]? inputSlots = null)
    {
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

        Layout = context?.Layout;
        DeviceLabel = context?.DeviceLabel ?? string.Empty;
        if (Layout is not null)
        {
            IReadOnlyList<MemoryLayoutNode> roots = MemoryLayoutProjector.ProjectDisplayTree(Layout, context?.Viewport, context?.Admission);
            NodeRoots = roots;
            if (Layout.WorkflowId == ExperienceIds.CtrlRamReplace)
            {
                DisplayCapacity = roots.Sum(root => root.Length);
                CapacityLabel = OutputLayoutPanelText.KiB(DisplayCapacity.Value);
            }
            string InputTitle(MemoryLayoutNode node)
            {
                return node.Kind == MemoryLayoutNodeKind.Bank
                    ? Text.Format("OutputLayoutBankName", (char)('A' + Layout.Banks.ToList().FindIndex(bank => bank.BankId == node.BankId)))
                    : OutputLayoutPanelText.BankInputTitle(node, Layout) is { } bankFile ? bankFile
                    : node.SourceSlotId is { } slot && mappingNumbers is not null && mappingNumbers.TryGetValue(slot, out int number)
                    ? $"{new SourceCardTextResources(Text.Language).Source(number)} · {(inputSlots ?? []).FirstOrDefault(input => input.SlotId == slot)?.DisplayName ?? System.IO.Path.GetFileName(context?.Admission?.Draft.Rows.FirstOrDefault(mapping => mapping.MappingId == slot)?.Source.Reference)}"
                    : InputAreas?.Values.FirstOrDefault(input => input.SourceSlotId == node.SourceSlotId) is { } input
                    ? OutputLayoutPanelText.InputTitle(input, Layout.WorkflowId == ExperienceIds.AbMerge)
                    : (inputSlots ?? []).FirstOrDefault(input => node.SourceSlotId is not null &&
                        (input.SlotId == node.SourceSlotId || input.CompiledSlotId == node.SourceSlotId))?.Title
                    ?? Segments.FirstOrDefault(segment => segment.SourceSlotId == node.SourceSlotId)?.SourceLabel
                    ?? Text.Get(node.Coverage.All(segment => segment.IsReferenceContent) ? "MemorySourceBaseFirmware" : "OutputLayoutCtrlRamFile");
            }
            string RegionName(NvtFwCombiner.Domain.Firmware.FirmwareRegion region)
            {
                return Layout.Banks.FirstOrDefault(bank => bank.Range == region.Range) is { } declaredBank
                    ? Text.Format("OutputLayoutBankName", (char)('A' + Layout.Banks.ToList().IndexOf(declaredBank)))
                    : Layout.AfterSegments.FirstOrDefault(segment => segment.ContentRole == MemoryContentRole.CtrlRam &&
                    (segment.BankRegion?.LocalRegion ?? segment.CanonicalRegion) == region) is { } ctrl
                    ? Text.FormatMemoryCtrlRamTitle(ctrl.CtrlRamRegionRole, ctrl.RegionGroup)
                    : Text.Find(region.RegionId) ?? System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(region.RegionId.Replace('-', ' '));
            }
            string? FileFill(MemoryLayoutNode node)
            {
                return node.File is null ? null
                    : mappingNumbers is not null && mappingNumbers.TryGetValue(node.SourceSlotId ?? string.Empty, out int number)
                    ? $"NfcMemory{(MemoryCoverageFillRole)(1 + ((number - 1) % 4))}FillBrush"
                    : Layout.WorkflowId == ExperienceIds.CtrlRamReplace
                    ? $"NfcMemory{UiCompositionRunner.ResolveCtrlRamCoverageFillRole(node.Coverage[0].CtrlRamRegionRole)}FillBrush" : null;
            }
            Nodes = OutputLayoutNodeViewModel.Create(roots, Text, InputTitle, RegionName, layout: Layout, fileFill: FileFill);
            if (Layout.WorkflowId == ExperienceIds.AbMerge && Layout.Banks.Count > 0)
            {
                BankNodes = OutputLayoutNodeViewModel.Create(MemoryLayoutProjector.ProjectBankDisplayTree(Layout, roots),
                    Text, InputTitle, RegionName, layout: Layout);
            }
        }
    }

    internal MemoryLayoutSnapshot? Layout { get; }
    internal IReadOnlyList<MemoryLayoutNode> NodeRoots { get; } = [];
    internal IReadOnlyList<OutputLayoutNodeViewModel> Nodes { get; private set; } = [];
    internal IReadOnlyList<OutputLayoutNodeViewModel> BankNodes { get; } = [];
    internal string HeaderCapacity => DisplayCapacity is { } capacity ? $"{OutputLayoutPanelText.Address(capacity)} · {CapacityLabel}" : CapacityLabel;
    internal string DeviceLabel { get; private set; } = string.Empty;
    public MemoryLayoutFactSet<MemoryLayoutInputArea>? InputAreas { get; }
    internal long? DisplayCapacity { get; }
    public IReadOnlyList<MemoryCoverageSegmentViewModel> Segments { get; }
    public IReadOnlyList<MemoryCoverageSegmentViewModel> RowSegments { get; }
    public IReadOnlyList<MemoryCoverageSegmentViewModel> CoverageRows { get; }
    public IReadOnlyList<MemoryCoverageSegmentViewModel> ContextRows { get; }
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

    internal static OutputLayoutDisplayRange? RangeFor(MemoryCoverageSegmentViewModel segment)
    {
        return segment.RangeStart is { } start && segment.RangeEndExclusive is { } end && segment.AddressSpaceId is { Length: > 0 } space
            ? new(space, start, end) : null;
    }
}
