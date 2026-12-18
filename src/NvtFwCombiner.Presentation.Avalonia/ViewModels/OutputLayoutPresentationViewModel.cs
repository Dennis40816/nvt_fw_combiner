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
        OutputLayoutDisplayContext context;
        try
        {
            if (authoring?.ExactCapability is not null)
            {
                (rangeLabel, rows, coverageSegments) = UiCompositionRunner.GetMemoryDisplay(
                    services, authoring, text, out MemoryLayoutSnapshot layout, admission);
                context = new(Layout: layout, DeviceLabel: OutputLayoutPanelText.Device(authoring.SelectedIc, layout));
            }
            else
            {
                (rangeLabel, rows, coverageSegments) = UiCompositionRunner.GetPendingMemoryDisplay(
                    text, currentSlots, fallbackPrerequisite, out MemoryLayoutPendingDisplay pending, authoring, requiredAddressSpaces);
                context = new(Pending: pending);
            }
        }
        catch (MemoryLayoutDisplayProjectionException)
        {
            // A display failure drops only derived preview state; Build keeps its existing admission owner.
            rangeLabel = string.Empty;
            rows = [];
            coverageSegments = [];
            context = new(IsUnavailable: true);
        }

        IReadOnlyList<MemoryCoverageLogicalItemViewModel> items = ReplaceRegionGroupBuilder.CreateLogicalItems(coverageSegments, text);
        Publish(OutputLayoutPanelModel.CreatePublication(context, text, rangeLabel, rows, coverageSegments,
            items.SelectMany(static item => item.Ranges), currentSlots, admission, availability, issues, summaryText,
            MemoryWorkflowDisposition.WillWrite, authoring?.AuthoringRevision,
            mappingNumbers: mappings?.ToDictionary(static mapping => mapping.MappingId, static mapping => mapping.Index,
                StringComparer.Ordinal)), text);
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
    public string StartAddress => OutputLayoutPublication.OuterAddresses(CoverageSegments).Start;

    public string EndAddress => OutputLayoutPublication.OuterAddresses(CoverageSegments).End;
    /// <summary>Outer start and end of the ranged slices of one address space; empty when there is none or several.</summary>
    internal static (string Start, string End) OuterAddresses(IEnumerable<MemoryCoverageSegmentViewModel> slices)
    {
        MemoryCoverageSegmentViewModel[] ranged = [.. slices.Where(static slice => slice.RangeStart.HasValue && slice.RangeEndExclusive > slice.RangeStart)];
        return ranged.Length == 0 || ranged.Select(static slice => slice.AddressSpaceId).OfType<string>().Distinct(StringComparer.Ordinal).Skip(1).Any()
            ? (string.Empty, string.Empty)
            : (OutputLayoutPanelText.Address(ranged.Min(static slice => slice.RangeStart!.Value)),
                OutputLayoutPanelText.Address(ranged.Max(static slice => slice.RangeEndExclusive!.Value) - 1));
    }

}
