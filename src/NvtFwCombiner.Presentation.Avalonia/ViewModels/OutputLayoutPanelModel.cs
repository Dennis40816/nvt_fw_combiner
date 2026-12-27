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
    MemoryLayoutSnapshot? Layout = null, MemoryLayoutPendingDisplay? Pending = null, OutputLayoutNotice? Notice = null,
    MemoryLayoutBankLocator? Viewport = null, string DeviceLabel = "")
{
    internal static OutputLayoutDisplayContext Unavailable(ShellTextResources text)
    {
        return new(Notice: new(OutputLayoutNoticeKind.Unavailable, text.MemoryLayoutUnavailableTitle, text.MemoryLayoutUnavailableDetail));
    }
}

/// <summary>The host owns bank availability, labels and the viewed-bank command in one publication.</summary>
internal sealed record OutputLayoutBankDisplay(bool IsViewingBankB, string BankALabel,
    string BankBLabel, IRelayCommand<bool> SelectBankCommand);

/// <summary>Host-owned display state and complete reason; no readiness is inferred by the panel.</summary>
internal sealed record OutputLayoutNotice(OutputLayoutNoticeKind Kind, string Title, string Reason,
    IReadOnlyList<CompositionIssueDetail>? Details = null)
{
    internal bool AreDetailsListedIn(CompositionIssueSnapshot? snapshot)
    {
        return Details is { Count: > 0 } details && details.All(detail =>
            snapshot?.Occurrences.Any(occurrence =>
                occurrence.Severity is CompositionIssueSeverity.Error or CompositionIssueSeverity.Warning &&
                occurrence.Details.Contains(detail)) == true);
    }
}

/// <summary>A half-open display interval in the published address space.</summary>
internal sealed record OutputLayoutDisplayRange(string Space, long Start, long EndExclusive)
{
    internal long Length => EndExclusive - Start;
}

/// <summary>Projects the tree and panel text together for one accepted or pending display.</summary>
internal sealed class OutputLayoutPanelModel
{
    internal static OutputLayoutPublication CreatePublication(
        OutputLayoutDisplayContext context, ShellTextResources text, FirmwareSlotViewModel[] slots,
        IssueListModel? issues, string summary, MemoryWorkflowDisposition writeDisposition, AuthoringRevision? revision,
        GeneralAuthoringAdmissionResult? admission = null, CapabilityActionAvailability? availability = null,
        IReadOnlyDictionary<string, int>? mappingNumbers = null, OutputLayoutBankDisplay? bank = null,
        GeneralMappingDraftState? acceptedMappings = null)
    {
        bool merge = writeDisposition == MemoryWorkflowDisposition.WillWrite;
        IReadOnlyList<MemoryLayoutConflict> conflicts = context.Layout is { } snapshot
            ? MemoryLayoutProjector.ProjectAdmissionConflicts(admission, snapshot.Capacity) : [];
        string rangeLabel = context.Layout is { } output
            ? UiCompositionRunner.FormatMemoryRange(new(0, output.Capacity)).Label
            : context.Pending is null ? string.Empty : context.Notice!.Title;
        OutputLayoutNotice? notice = context.Notice;
        IssueMessage? blocker = null;
        if (notice?.Kind != OutputLayoutNoticeKind.Unavailable &&
            admission is { IsAdmitted: false, Issues.Count: > 0 } && availability is not null)
        {
            // A rejected draft may still have an accepted session with no availability blockers.
            blocker = MergeIssueText.GeneralBlocker(admission, text,
                id => mappingNumbers?.TryGetValue(id, out int number) == true ? MergeIssueText.Mapping(number, text) : null);
            if (conflicts.Count == 0 && context.Pending?.Severity != MemoryDiagnosticSeverity.Error)
            {
                notice = new(OutputLayoutNoticeKind.Blocked, text.BuildBlockedTitle, blocker.Tooltip,
                    [.. admission.Issues.Select(static issue => new CompositionIssueGeneralDetail(issue))]);
            }
        }

        (int slotErrors, long listedErrors) = MergeIssuePresentationViewModel.CountInputErrors(slots, issues);
        int warnings = merge && slots.Length == 0 ? CountDiagnostics(context, MemoryDiagnosticSeverity.Warning)
            : slots.Count(static slot => slot.IsInputInspectionWarning);
        int errors = admission is { Issues.Count: > 0 } ? admission.Issues.Count
            : merge && slotErrors == 0 ? CountDiagnostics(context, MemoryDiagnosticSeverity.Error) : slotErrors;
        var panel = new OutputLayoutPanelModel(context, text, rangeLabel, warnings, errors, notice,
            summaryText: summary, bank: notice is null ? bank : null, mappingNumbers: mappingNumbers,
            inputErrors: merge ? slots.Where(static slot => slot.IsSemanticStateError && !slot.IsIssueListed)
                .Select(static slot => slot.OutputLayoutErrorText) : null,
            blockingInputIssueCount: listedErrors,
            blockedInputListed: MergeIssuePresentationViewModel.ListsBlockedInput(context.Pending, slots), admission: admission, inputSlots: slots, acceptedMappings: acceptedMappings)
        {
            MappingBlocker = blocker,
            // Only a file without its inspection result hides the map; a finished, statusless slot keeps it.
            AwaitingInspection = merge && slots.Any(static slot => slot.HasFile && ((slot.CurrentInspectionProjection is null &&
                !slot.HasInputInspectionStatus) || FirmwareInspectionProjection.RequiresLayoutWithdrawal(slot))),
        };
        if (context.Layout is { } layout)
        {
            IReadOnlyDictionary<string, MemoryLayoutNodeProblems> problems = MemoryLayoutProjector.FindNodeProblems(layout, panel.NodeRoots, conflicts);
            var nodes = panel.Nodes.SelectMany(root => root.Children.Prepend(root)).ToDictionary(node => node.Id);
            foreach (OutputLayoutNodeViewModel node in panel.Nodes) { node.ApplyProblems(problems, text, nodes); }
        }
        return new(rangeLabel, revision, panel, merge ? context.Layout : null);
    }

    private static int CountDiagnostics(OutputLayoutDisplayContext context, MemoryDiagnosticSeverity severity)
    {
        return context.Layout is { } layout
            ? layout.AfterSegments.Where(segment => segment.DiagnosticSeverity == severity)
                .DistinctBy(static segment => segment.SourceSlotId ?? segment.LogicalCoverageGroupId, StringComparer.Ordinal).Count()
            : context.Pending?.Severity == severity ? 1 : 0;
    }

    internal static string? FormatSharedInputHint(IReadOnlyList<MemoryLayoutSegment> segments, ShellTextResources text)
    {
        // Keep the existing source order, including retained prefixes and technical trace segments.
        IEnumerable<MemoryLayoutSegment> ranges = segments
            .Where(static segment => segment.IsPrimaryContent)
            .GroupBy(static segment => segment.LogicalCoverageGroupId, StringComparer.Ordinal)
            .SelectMany(static group => group)
            .Concat(segments.Where(static segment => !segment.IsPrimaryContent));
        string sources = string.Join(" / ", ranges
            .Where(static range => range.IsPlannedWrite && range.SourceSlotId is not null)
            .GroupBy(static range => range.SourceSlotId)
            .Where(static group => group.Select(static range => range.RegionGroup).Distinct().Count() > 1)
            .Select(static group => ShellTextResources.GetMemoryFocusLabel(group.First().CtrlRamRegionRole)).Distinct());
        return sources.Length == 0 ? null : text.FormatMemorySharedInputHint(sources);
    }

    internal OutputLayoutPanelModel(OutputLayoutDisplayContext context, ShellTextResources text,
        string rangeLabel = "", int warningCount = 0, int errorCount = 0, OutputLayoutNotice? notice = null,
        string summaryText = "", bool canRequestIssue = false, OutputLayoutBankDisplay? bank = null,
        IEnumerable<string>? inputErrors = null, IReadOnlyDictionary<string, int>? mappingNumbers = null,
        long blockingInputIssueCount = 0, bool blockedInputListed = false, GeneralAuthoringAdmissionResult? admission = null,
        FirmwareSlotViewModel[]? inputSlots = null, GeneralMappingDraftState? acceptedMappings = null)
    {
        Context = context;
        Text = text;
        BlockingInputIssueCount = blockingInputIssueCount;
        // Issues already names the input that blocks this layout, so the notice is not repeated.
        bool listedInputBlock = blockedInputListed &&
            notice?.Kind == OutputLayoutNoticeKind.Blocked;
        RangeLabel = listedInputBlock ? string.Empty : rangeLabel;
        WarningCount = warningCount;
        ErrorCount = errorCount;
        Notice = listedInputBlock ? null : notice;
        SummaryText = summaryText;
        CanRequestIssue = canRequestIssue;
        Bank = bank;
        InputErrors = Array.AsReadOnly((inputErrors ?? []).ToArray());
        if (context.Layout is { } layout)
        {
            ByteRange extent = context.Viewport?.Range ?? new ByteRange(0, layout.Capacity);
            StartAddress = OutputLayoutPanelText.Address(extent.Start);
            EndAddress = OutputLayoutPanelText.Address(extent.EndExclusive - 1);
            NodeRoots = MemoryLayoutProjector.ProjectDisplayTree(layout, context.Viewport, admission);
            bool replace = layout.WorkflowId == ExperienceIds.CtrlRamReplace;
            DisplayCapacity = replace ? NodeRoots.Sum(root => root.Length) : extent.Length;
            CapacityLabel = OutputLayoutPanelText.KiB(DisplayCapacity.Value);
            SharedInputHint = replace ? FormatSharedInputHint(layout.AfterSegments, text) : null;

            // A range is named from the row it is drawn from: the rejected draft after an overlap, else the accepted one.
            string? MappingFileName(string slot)
            {
                GeneralMappingDraftRow? drawn = admission?.OverlapRow(slot) ??
                    acceptedMappings?.Rows.FirstOrDefault(mapping => mapping.MappingId == slot);
                return System.IO.Path.GetFileName(drawn?.SourceReference);
            }
            string InputTitle(MemoryLayoutNode node)
            {
                return node.Kind == MemoryLayoutNodeKind.Bank ||
                    node is { Kind: MemoryLayoutNodeKind.Region, File: MemoryArtifactKind.Ldc, BankId: not null }
                    ? Text.Format("OutputLayoutBankName", (char)('A' + layout.Banks.ToList().FindIndex(bank => bank.BankId == node.BankId)))
                    : OutputLayoutPanelText.BankInputTitle(node, layout) is { } bankFile ? bankFile
                    : node.SourceSlotId is { } slot && mappingNumbers is not null && mappingNumbers.TryGetValue(slot, out int number)
                    ? $"{new SourceCardTextResources(Text.Language).Source(number)} · {(inputSlots ?? []).FirstOrDefault(input => input.SlotId == slot)?.DisplayName ?? MappingFileName(slot)}"
                    : InputAreas?.Values.FirstOrDefault(input => input.SourceSlotId == node.SourceSlotId) is { } input
                    ? OutputLayoutPanelText.InputTitle(input, layout.WorkflowId == ExperienceIds.AbMerge)
                    : (inputSlots ?? []).FirstOrDefault(input => node.SourceSlotId is not null &&
                        (input.SlotId == node.SourceSlotId || input.CompiledSlotId == node.SourceSlotId))?.Title
                    ?? (!replace && layout.AfterSegments.FirstOrDefault(segment => segment.SourceSlotId == node.SourceSlotId) is { } source
                        ? Text.GetMemorySourceLabel(source) : null)
                    ?? Text.Get(node.Coverage.All(segment => segment.IsReferenceContent) ? "MemorySourceBaseFirmware" : "OutputLayoutCtrlRamFile");
            }
            string RegionName(NvtFwCombiner.Domain.Firmware.FirmwareRegion region)
            {
                return layout.Banks.FirstOrDefault(bank => bank.Range == region.Range) is { } declaredBank
                    ? Text.Format("OutputLayoutBankName", (char)('A' + layout.Banks.ToList().IndexOf(declaredBank)))
                    : layout.AfterSegments.FirstOrDefault(segment => segment.ContentRole == MemoryContentRole.CtrlRam &&
                    (segment.BankRegion?.LocalRegion ?? segment.CanonicalRegion) == region) is { } ctrl
                    ? Text.FormatMemoryCtrlRamTitle(ctrl.CtrlRamRegionRole, ctrl.RegionGroup)
                    : Text.Find(region.RegionId) ?? System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(region.RegionId.Replace('-', ' '));
            }
            string? FileFill(MemoryLayoutNode node)
            {
                return node.File is null ? null
                    : mappingNumbers is not null && mappingNumbers.TryGetValue(node.SourceSlotId ?? string.Empty, out int number)
                    ? $"NfcMemory{(MemoryCoverageFillRole)(1 + ((number - 1) % 4))}FillBrush"
                    : layout.WorkflowId == ExperienceIds.CtrlRamReplace
                    ? $"NfcMemory{UiCompositionRunner.ResolveCtrlRamCoverageFillRole(node.Coverage[0].CtrlRamRegionRole)}FillBrush" : null;
            }
            Nodes = OutputLayoutNodeViewModel.Create(NodeRoots, Text, InputTitle, RegionName, layout: layout, fileFill: FileFill);
            if (layout.WorkflowId == ExperienceIds.AbMerge && layout.Banks.Count > 0)
            {
                BankNodes = OutputLayoutNodeViewModel.Create(MemoryLayoutProjector.ProjectBankDisplayTree(layout, NodeRoots),
                    Text, InputTitle, RegionName, layout: layout);
            }
        }
    }

    internal OutputLayoutDisplayContext Context { get; }
    internal MemoryLayoutSnapshot? Layout => Context.Layout;
    internal IReadOnlyList<MemoryLayoutNode> NodeRoots { get; } = [];
    internal IReadOnlyList<OutputLayoutNodeViewModel> Nodes { get; private set; } = [];
    internal IReadOnlyList<OutputLayoutNodeViewModel> BankNodes { get; } = [];
    internal string HeaderCapacity => DisplayCapacity is { } capacity ? $"{OutputLayoutPanelText.Address(capacity)} · {CapacityLabel}" : CapacityLabel;
    internal string DeviceLabel => Context.DeviceLabel;
    public MemoryLayoutFactSet<MemoryLayoutInputArea>? InputAreas => Layout?.InputAreas;
    internal long? DisplayCapacity { get; }
    public string CapacityLabel { get; } = string.Empty;
    public string RangeLabel { get; }
    public string StartAddress { get; } = string.Empty;
    public string EndAddress { get; } = string.Empty;
    public int WarningCount { get; }
    public int ErrorCount { get; }
    /// <summary>Issues error count of the same publication; zero without an Issues list.</summary>
    public long BlockingInputIssueCount { get; }
    public OutputLayoutNotice? Notice { get; }
    internal IssueMessage? MappingBlocker { get; private init; }
    internal bool AwaitingInspection { get; private init; }
    internal bool CanShowMap => Notice is null && BlockingInputIssueCount == 0 && !AwaitingInspection;
    public string? SharedInputHint { get; }
    public string SummaryText { get; }
    public bool CanRequestIssue { get; }
    /// <summary>Localized input errors that Issues does not list, counted in ErrorCount.</summary>
    public IReadOnlyList<string> InputErrors { get; }
    public ShellTextResources Text { get; }
    public OutputLayoutBankDisplay? Bank { get; }
}
