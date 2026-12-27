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
    private OutputLayoutPublication _current = new(string.Empty, null);
    // One check per rejected source: true withdraws, null keeps it while another page is shown, false ends it.
    private readonly Dictionary<string, (Func<bool?> Check, string Names)> _rejections = new(StringComparer.Ordinal);
    private ShellTextResources? _withdrawalText;

    /// <summary>Gets the complete display; consumers observe one replacement after preparation finishes.</summary>
    public OutputLayoutPublication Current => _current;

    /// <summary>Adopts one complete display after the page has prepared every dependent fact.</summary>
    internal void Publish(OutputLayoutPublication publication, ShellTextResources? text = null)
    {
        ArgumentNullException.ThrowIfNull(publication);
        _withdrawalText = text ?? _withdrawalText;
        string? rejected = null;
        foreach ((string source, (Func<bool?> check, string names)) in _rejections.ToArray())
        {
            bool? state = check();
            if (state == true) { rejected = names; }
            if (state == false) { _ = _rejections.Remove(source); }
        }

        if (rejected is not null)
        {
            ShellTextResources currentText = _withdrawalText!;
            var notice = new OutputLayoutNotice(OutputLayoutNoticeKind.Unavailable,
                currentText.Get("MemoryLayoutInputBlocked"),
                ShellTextResources.FactsAndAction(currentText.FileFact(rejected), currentText.Get("MemoryReselectInput")));
            // Keep the Issues count only when Issues lists the block; otherwise the notice explains it as one error.
            OutputLayoutPanelModel? listed = publication.Panel is { BlockingInputIssueCount: > 0 } panel ? panel : null;
            publication = new(string.Empty, null,
                new(new(), currentText, errorCount: listed?.ErrorCount ?? 1, notice: listed is null ? notice : null,
                    inputErrors: listed?.InputErrors,
                    blockingInputIssueCount: listed?.BlockingInputIssueCount ?? 0));
        }
        _ = SetProperty(ref _current, publication, nameof(Current));
    }

    /// <summary>Withdraws geometry until the current rejected input state has been left or accepted.</summary>
    internal void WithdrawWhile(string source, Func<bool?> check, ShellTextResources text, string names)
    {
        if (check() != true) { return; }
        _rejections[source] = (check, names);
        Publish(Current, text);
    }

    internal void AcceptInputs(string source)
    {
        _ = _rejections.Remove(source);
    }

    internal void Publish(
        ActiveSessionSnapshot? authoring,
        ShellTextResources text,
        IEnumerable<FirmwareSlotViewModel> slots,
        MemoryPendingPrerequisite fallbackPrerequisite,
        GeneralAuthoringAdmissionResult? admission = null,
        IReadOnlyList<string>? requiredAddressSpaces = null,
        string summaryText = "",
        CapabilityActionAvailability? availability = null,
        IEnumerable<GeneralMergeMappingViewModel>? mappings = null, IssueListModel? issues = null)
    {
        FirmwareSlotViewModel[] currentSlots = [.. slots];
        // A rejected edit keeps the accepted session. Its layout stays only while its ranges are still on the cards'
        // files; after an overlap the rows are drawn from the rejected draft instead.
        GeneralMappingDraftState? accepted = (authoring?.DraftState as GeneralMergeDraftState)?.Mappings;
        bool stale = accepted is not null && mappings is not null && accepted.Rows.Any(row =>
            admission?.OverlapRow(row.MappingId) is null &&
            !mappings.Any(card => card.MappingId == row.MappingId && card.FilePath == row.SourceReference));
        OutputLayoutDisplayContext context = authoring?.ExactCapability is not null && !stale
            ? UiCompositionRunner.GetMemoryDisplay(authoring, text)
            : UiCompositionRunner.GetPendingMemoryDisplay(text, currentSlots, fallbackPrerequisite, authoring, requiredAddressSpaces);
        Publish(OutputLayoutPanelModel.CreatePublication(context, text, currentSlots, issues, summaryText,
            MemoryWorkflowDisposition.WillWrite, authoring?.AuthoringRevision, admission, availability,
            mappingNumbers: mappings?.ToDictionary(static mapping => mapping.MappingId, static mapping => mapping.Index,
                StringComparer.Ordinal), acceptedMappings: accepted), text);
    }
}

/// <summary>One prepared display, including pending or blocked details when geometry is unavailable.</summary>
internal sealed record OutputLayoutPublication(
    string RangeLabel,
    AuthoringRevision? Revision,
    OutputLayoutPanelModel? Panel = null, MemoryLayoutSnapshot? Layout = null)
{
    public string StartAddress => Panel?.Layout is null ? string.Empty : OutputLayoutPanelText.Address(0);
    public string EndAddress => Panel?.Layout is { } layout ? OutputLayoutPanelText.Address(layout.Capacity - 1) : string.Empty;
}
