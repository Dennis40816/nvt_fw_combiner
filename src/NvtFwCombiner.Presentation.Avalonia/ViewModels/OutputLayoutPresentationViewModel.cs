// Copyright (c) 2026 Dennis Liu. All rights reserved.
using CommunityToolkit.Mvvm.ComponentModel;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.MemoryLayout;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Publishes the panel and supporting display facts together from one memory-layout revision.</summary>
internal sealed class OutputLayoutPresentationViewModel : ObservableObject
{
    // Merge serializes preparation with its gate; Replace publishes on the UI thread.
    private OutputLayoutPublication _current = new(string.Empty, [], [], [], null, null);
    // One check per rejected source: true withdraws, null keeps it while another page is shown, false ends it.
    private readonly Dictionary<string, Func<bool?>> _rejections = new(StringComparer.Ordinal);
    private ShellTextResources? _withdrawalText;

    /// <summary>Gets the complete display; consumers observe one replacement after preparation finishes.</summary>
    public OutputLayoutPublication Current => _current;

    /// <summary>Adopts one complete display after the page has prepared every dependent fact.</summary>
    internal void Publish(OutputLayoutPublication publication, ShellTextResources? text = null)
    {
        ArgumentNullException.ThrowIfNull(publication);
        _withdrawalText = text ?? _withdrawalText;
        bool rejected = false;
        foreach ((string source, Func<bool?> check) in _rejections.ToArray())
        {
            bool? state = check();
            rejected |= state == true;
            if (state == false) { _ = _rejections.Remove(source); }
        }

        if (rejected)
        {
            ShellTextResources currentText = _withdrawalText!;
            var notice = new OutputLayoutNotice(OutputLayoutNoticeKind.Unavailable,
                currentText.MemoryLayoutUnavailableTitle, currentText.MemoryLayoutUnavailableDetail);
            publication = new(string.Empty, [], [], [], null, null,
                new([], errorCount: 1, notice: notice, text: currentText));
        }
        _ = SetProperty(ref _current, publication, nameof(Current));
    }

    /// <summary>Withdraws geometry until the current rejected input state has been left or accepted.</summary>
    internal void WithdrawWhile(string source, Func<bool?> check, ShellTextResources text)
    {
        if (check() != true) { return; }
        _rejections[source] = check;
        Publish(Current, text);
    }

    internal void AcceptInputs(string source)
    {
        _ = _rejections.Remove(source);
    }

    internal void PublishPreparationFailure(GeneralAuthoringSessionPreparation failure, ShellTextResources text)
    {
        string code = failure.Issues is [var issue, ..] ? issue.Code : nameof(WorkflowInspectionOperationResult);
        var notice = new OutputLayoutNotice(OutputLayoutNoticeKind.Unavailable,
            text.FirmwareInspectionFailedTitle, text.GetFirmwareInspectionFailureDetail(code));
        Publish(new(string.Empty, [], [], [], null, null,
            new([], errorCount: failure.Issues.Count, notice: notice, text: text)), text);
    }

    internal void Publish(
        PresentationCompositionServices services,
        ActiveSessionSnapshot? authoring,
        ShellTextResources text,
        IEnumerable<FirmwareSlotViewModel> slots,
        MemoryPendingPrerequisite fallbackPrerequisite,
        GeneralAuthoringAdmissionResult? admission = null,
        IReadOnlyList<string>? requiredAddressSpaces = null,
        string summaryText = "",
        CapabilityActionAvailability? availability = null)
    {
        FirmwareSlotViewModel[] currentSlots = [.. slots];
        string rangeLabel;
        IReadOnlyList<MemoryMapRowViewModel> rows;
        IReadOnlyList<MemoryCoverageSegmentViewModel> coverageSegments;
        OutputMapModel? map = null;
        OutputLayoutNotice? notice = null;
        string capacityLabel = string.Empty;
        try
        {
            if (authoring?.ExactCapability is { } capability)
            {
                (rangeLabel, rows, coverageSegments) = UiCompositionRunner.GetMemoryDisplay(
                    services, authoring, text, out _, out MemoryLayoutSnapshot layout, admission);
                map = OutputMapProjection.Create(layout, authoring, capability.CompiledComposition.Plan.OutputSpaceId, text);
                capacityLabel = FormattableString.Invariant($"{layout.Capacity / 1024d:0.###} KiB");
            }
            else
            {
                (rangeLabel, rows, coverageSegments) = UiCompositionRunner.GetPendingMemoryDisplay(
                    text, currentSlots, fallbackPrerequisite, out MemoryLayoutPendingDisplay pending, authoring, requiredAddressSpaces);
                notice = new(pending.Readiness == MemoryLayoutReadiness.Blocked
                    ? OutputLayoutNoticeKind.Blocked : OutputLayoutNoticeKind.Waiting,
                    rangeLabel, rows[0].Detail);
            }
        }
        catch (MemoryLayoutDisplayProjectionException)
        {
            // A display failure drops only derived preview state; Build keeps its existing admission owner.
            rangeLabel = string.Empty;
            rows = [];
            coverageSegments = [];
            map = null;
            notice = new(OutputLayoutNoticeKind.Unavailable, text.MemoryLayoutUnavailableTitle, text.MemoryLayoutUnavailableDetail);
        }

        if (notice?.Kind != OutputLayoutNoticeKind.Unavailable && admission is { IsAdmitted: false } &&
            availability is not null && !coverageSegments.Any(static segment => segment.FillRole == MemoryCoverageFillRole.Conflict))
        {
            // Rejected drafts can retain an accepted session whose availability has no blockers.
            IssueCardViewModel blocker = IssueCardViewModel.FromBuildAvailability(availability, currentSlots, text, false, string.Empty, admission);
            notice = new(OutputLayoutNoticeKind.Blocked, blocker.Subject,
                string.Join(" ", new[] { blocker.Summary, blocker.DiagnosticCode }.Where(static value => !string.IsNullOrWhiteSpace(value))));
        }

        // Logical items assign the interaction shared by the rail and legend before either can bind it.
        IReadOnlyList<MemoryCoverageLogicalItemViewModel> logicalItems =
            ReplaceRegionGroupBuilder.CreateLogicalItems(coverageSegments, text);
        IReadOnlyList<MemoryCoverageSegmentViewModel> coverageRows =
            Array.AsReadOnly([.. logicalItems.SelectMany(static item => item.Ranges)]);
        (string start, string end) = MemoryCoverageBarProjection.OuterAddresses(coverageSegments);
        int slotErrors = currentSlots.Count(static slot => slot.IsSemanticStateError);
        var panel = new OutputLayoutPanelModel(coverageSegments, capacityLabel, rangeLabel, start, end,
            coverageRows, currentSlots.Length > 0 ? currentSlots.Count(static slot => slot.IsInputInspectionWarning)
                : CountDiagnostics(coverageSegments, MemoryDiagnosticSeverity.Warning),
            admission is { Issues.Count: > 0 } ? admission.Issues.Count : slotErrors > 0 ? slotErrors
                : CountDiagnostics(coverageSegments, MemoryDiagnosticSeverity.Error),
            notice, text: text,
            rowOptions: coverageSegments.Where(static segment => segment.FillRole == MemoryCoverageFillRole.Conflict)
                .Select(static segment => new OutputLayoutRowOptions(OutputLayoutRowIdentity.For(segment),
                    OutputLayoutGroupKind.Write)),
            summaryText: summaryText,
            inputErrors: currentSlots.Where(static slot => slot.IsSemanticStateError)
                .Select(static slot => slot.SemanticStateAutomationText));
        var publication = new OutputLayoutPublication(
            rangeLabel,
            Array.AsReadOnly([.. rows]),
            Array.AsReadOnly([.. coverageSegments]),
            coverageRows,
            map,
            authoring?.AuthoringRevision,
            panel);
        Publish(publication, text);
    }

    private static int CountDiagnostics(IEnumerable<MemoryCoverageSegmentViewModel> segments, MemoryDiagnosticSeverity severity)
    {
        return segments.Where(segment => segment.DiagnosticSeverity == severity)
            .DistinctBy(static segment => segment.SourceSlotId ?? segment.LogicalCoverageGroupId, StringComparer.Ordinal).Count();
    }
}

/// <summary>One prepared display, including pending or blocked details when geometry is unavailable.</summary>
internal sealed record OutputLayoutPublication(
    string RangeLabel,
    IReadOnlyList<MemoryMapRowViewModel> Rows,
    IReadOnlyList<MemoryCoverageSegmentViewModel> CoverageSegments,
    IReadOnlyList<MemoryCoverageSegmentViewModel> CoverageRows,
    OutputMapModel? Map,
    AuthoringRevision? Revision,
    OutputLayoutPanelModel? Panel = null)
{
    public string StartAddress => MemoryCoverageBarProjection.OuterAddresses(CoverageSegments).Start;

    public string EndAddress => MemoryCoverageBarProjection.OuterAddresses(CoverageSegments).End;
}
