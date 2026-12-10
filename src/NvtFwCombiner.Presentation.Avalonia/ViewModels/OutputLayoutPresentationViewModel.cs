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
    private OutputLayoutPublication _current = new(string.Empty, [], [], [], null);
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
                currentText.MemoryLayoutUnavailableTitle, currentText.BlockedInputDetail);
            // Keep the Issues count only when Issues lists the block; otherwise the notice explains it as one error.
            OutputLayoutPanelModel? listed = publication.Panel is { BlockingInputIssueCount: > 0 } panel ? panel : null;
            publication = new(string.Empty, [], [], [], null,
                new([], errorCount: listed?.ErrorCount ?? 1, notice: listed is null ? notice : null,
                    text: currentText, inputErrors: listed?.InputErrors,
                    blockingInputIssueCount: listed?.BlockingInputIssueCount ?? 0));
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

    internal void Publish(
        PresentationCompositionServices services,
        ActiveSessionSnapshot? authoring,
        ShellTextResources text,
        IEnumerable<FirmwareSlotViewModel> slots,
        MemoryPendingPrerequisite fallbackPrerequisite,
        GeneralAuthoringAdmissionResult? admission = null,
        IReadOnlyList<string>? requiredAddressSpaces = null,
        string summaryText = "",
        CapabilityActionAvailability? availability = null,
        IEnumerable<GeneralMappingRowViewModel>? mappings = null, IssueListModel? issues = null)
    {
        FirmwareSlotViewModel[] currentSlots = [.. slots];
        string rangeLabel;
        IReadOnlyList<MemoryMapRowViewModel> rows;
        IReadOnlyList<MemoryCoverageSegmentViewModel> coverageSegments;
        OutputLayoutNotice? notice = null;
        string capacityLabel = string.Empty;
        MemoryLayoutSnapshot? memoryLayout = null;
        bool blockedInputListed = false;
        try
        {
            if (authoring?.ExactCapability is not null)
            {
                (rangeLabel, rows, coverageSegments) = UiCompositionRunner.GetMemoryDisplay(
                    services, authoring, text, out _, out MemoryLayoutSnapshot layout, admission);
                memoryLayout = layout;
                capacityLabel = FormattableString.Invariant($"{layout.Capacity / 1024d:0.###} KiB");
            }
            else
            {
                (rangeLabel, rows, coverageSegments) = UiCompositionRunner.GetPendingMemoryDisplay(
                    text, currentSlots, fallbackPrerequisite, out MemoryLayoutPendingDisplay pending, authoring, requiredAddressSpaces);
                notice = new(pending.Readiness == MemoryLayoutReadiness.Blocked
                    ? OutputLayoutNoticeKind.Blocked : OutputLayoutNoticeKind.Waiting,
                    rangeLabel, rows[0].Detail);
                blockedInputListed =
                    MergeIssuePresentationViewModel.ListsBlockedInput(pending, currentSlots);
            }
        }
        catch (MemoryLayoutDisplayProjectionException)
        {
            // A display failure drops only derived preview state; Build keeps its existing admission owner.
            rangeLabel = string.Empty;
            rows = [];
            coverageSegments = [];
            notice = new(OutputLayoutNoticeKind.Unavailable, text.MemoryLayoutUnavailableTitle, text.MemoryLayoutUnavailableDetail);
        }

        if (notice?.Kind != OutputLayoutNoticeKind.Unavailable && admission is { IsAdmitted: false } &&
            availability is not null && !coverageSegments.Any(static segment => segment.FillRole == MemoryCoverageFillRole.Conflict))
        {
            // Rejected drafts can retain an accepted session whose availability has no blockers.
            IssueCardViewModel blocker = IssueCardViewModel.FromBuildAvailability(availability, currentSlots, text, false, string.Empty, admission);
            notice = new(OutputLayoutNoticeKind.Blocked, blocker.Subject,
                string.Join(" ", new[] { blocker.Summary, blocker.DiagnosticCode }.Where(static value => !string.IsNullOrWhiteSpace(value))),
                [.. admission.Issues.Select(static issue => new CompositionIssueGeneralDetail(issue))]);
        }

        // Logical items retain the supporting detail ranges for the same publication.
        IReadOnlyList<MemoryCoverageLogicalItemViewModel> logicalItems =
            ReplaceRegionGroupBuilder.CreateLogicalItems(coverageSegments, text);
        IReadOnlyList<MemoryCoverageSegmentViewModel> coverageRows =
            Array.AsReadOnly([.. logicalItems.SelectMany(static item => item.Ranges)]);
        (string start, string end) = MemoryCoverageBarProjection.OuterAddresses(coverageSegments);
        (int slotErrors, long listedErrors) =
            MergeIssuePresentationViewModel.CountInputErrors(currentSlots, issues);
        OutputLayoutPanelModel panel = new(coverageSegments, capacityLabel, rangeLabel, start, end,
            coverageRows, currentSlots.Length > 0 ? currentSlots.Count(static slot => slot.IsInputInspectionWarning)
                : CountDiagnostics(coverageSegments, MemoryDiagnosticSeverity.Warning),
            admission is { Issues.Count: > 0 } ? admission.Issues.Count : slotErrors > 0 ? slotErrors
                : CountDiagnostics(coverageSegments, MemoryDiagnosticSeverity.Error),
            notice, text: text,
            rowOptions: coverageSegments.Where(static segment => segment.FillRole == MemoryCoverageFillRole.Conflict)
                .Select(static segment => new OutputLayoutRowOptions(OutputLayoutRowIdentity.For(segment),
                    OutputLayoutGroupKind.Write)),
            summaryText: summaryText,
            inputErrors: currentSlots
                .Where(static slot => slot.IsSemanticStateError && !slot.IsIssueListed)
                .Select(static slot => slot.OutputLayoutErrorText),
            mappingNumbers: mappings?.ToDictionary(static mapping => mapping.MappingId, static mapping => mapping.Index,
                StringComparer.Ordinal), blockingInputIssueCount: listedErrors,
            blockedInputListed: blockedInputListed);
        var publication = new OutputLayoutPublication(
            rangeLabel,
            Array.AsReadOnly([.. rows]),
            Array.AsReadOnly([.. coverageSegments]),
            coverageRows,
            authoring?.AuthoringRevision,
            panel, memoryLayout);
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
    AuthoringRevision? Revision,
    OutputLayoutPanelModel? Panel = null, MemoryLayoutSnapshot? Layout = null)
{
    public string StartAddress => MemoryCoverageBarProjection.OuterAddresses(CoverageSegments).Start;

    public string EndAddress => MemoryCoverageBarProjection.OuterAddresses(CoverageSegments).End;
}
