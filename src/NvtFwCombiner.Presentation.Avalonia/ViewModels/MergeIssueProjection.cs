// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Formats existing Application groups for the shared Issues list.</summary>
internal sealed partial class MergeIssueProjection : ObservableObject
{
    private readonly Dictionary<CompositionIssueGroupKey, string> _keys = [];
    private readonly Dictionary<string, CompositionIssueOccurrence[]> _rows = new(StringComparer.Ordinal);
    // A finding row keeps its key while the same finding is listed, so an open row survives a refresh.
    private Dictionary<object, string> _findingKeys = [];
    private CompositionIssueOccurrenceId? _selectedOccurrence;
    private string? _selectedKey;
    private int _nextKey;
    private readonly Dictionary<string, IssueMessage> _inputMessages = [];
    internal IssueMessage? MessageForInput(string slotId)
    {
        return _inputMessages.GetValueOrDefault(slotId);
    }

    public CompositionIssueSnapshot? Snapshot { get; private set; }
    public IssueListModel? Model { get; private set; }

    public string? SelectedKey
    {
        get => _selectedKey;
        set
        {
            CloseHex();
            _selectedOccurrence = value is not null && _rows.TryGetValue(value, out CompositionIssueOccurrence[]? row)
                ? row[0].OccurrenceId : null;
            _ = SetProperty(ref _selectedKey, _selectedOccurrence is not null ||
                (Snapshot is null && Model?.Issues.Any(item => item.Key == value) == true) ? value : null);
            OnPropertyChanged(nameof(SelectedOutputRanges));
        }
    }

    internal IReadOnlyList<CompositionIssueOccurrence> SelectedOccurrences =>
        _selectedKey is not null && _rows.TryGetValue(_selectedKey, out CompositionIssueOccurrence[]? row) ? row : [];

    public IReadOnlyList<OutputLayoutDisplayRange> SelectedOutputRanges =>
        [.. SelectedOccurrences.SelectMany(static occurrence => occurrence.Locations)
            .Select(static location => location.OutputRange is { } range
                ? new OutputLayoutDisplayRange(location.AddressSpaceId!, range.Start, range.EndExclusive)
                : location.OutputWriteKey is { } key
                    ? new OutputLayoutDisplayRange(key.OutputRange.AddressSpaceId,
                        key.OutputRange.Range.Start, key.OutputRange.Range.EndExclusive) : null)
            .OfType<OutputLayoutDisplayRange>().Distinct()];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHexDialogOpen))]
    public partial IssueHexRangeViewModel? HexDialog { get; private set; }
    public bool IsHexDialogOpen => HexDialog is not null;

    internal void CloseHex()
    {
        HexDialog = null;
    }

    internal IssueHexRangeViewModel? HexRange(string fileName, CompositionIssueLocation location,
        FirmwareInspectionSnapshot inspection, ShellTextResources text)
    {
        return location.SourceRange is { } range
            ? HexRange(fileName, location.AddressSpaceId!, range, inspection, text) : null;
    }

    private IssueHexRangeViewModel? HexRange(string fileName, string addressSpace, ByteRange range,
        FirmwareInspectionSnapshot inspection, ShellTextResources text, IReadOnlyList<IssueHexMark>? marks = null)
    {
        return inspection.Capture is { } capture && capture.FileStamp == inspection.FileStamp
            ? new(fileName, addressSpace, range, capture, text, CloseHex, marks) : null;
    }

    internal void Publish(CompositionIssueSnapshot? snapshot, ShellTextResources text,
        Func<string, string?>? locationName = null,
        Func<CompositionIssueLocation, IssueHexRangeViewModel?>? hexRange = null,
        GeneralAuthoringAdmissionResult? general = null, Func<string, string?>? fileName = null)
    {
        CloseHex();
        if (Snapshot?.Identity != snapshot?.Identity)
        {
            _selectedOccurrence = null;
            _keys.Clear();
        }
        Snapshot = snapshot;
        _rows.Clear();
        _inputMessages.Clear();
        List<IssueListItem> items = [];
        bool blockedInput = snapshot?.Occurrences.Any(static occurrence => occurrence.Severity == CompositionIssueSeverity.Error &&
            occurrence.Details.OfType<CompositionIssueInputDetail>().Any()) == true;
        foreach (CompositionIssueGroup group in (snapshot?.Groups ?? []).Where(static group =>
            group.Key.Severity is CompositionIssueSeverity.Error or CompositionIssueSeverity.Warning))
        {
            CompositionIssueOccurrence[] members = [.. group.Members.Select(id =>
                snapshot!.Occurrences.Single(occurrence => occurrence.OccurrenceId == id))];
            // A specific input error already explains the generic execution refusal.
            if (blockedInput && members.All(static occurrence => occurrence.Details.All(static detail =>
                detail is CompositionIssueBlockerDetail { Blocker.Code: CapabilityActionReadinessIssueCodes.ExecutionNotAdmitted }))) { continue; }
            if (!_keys.TryGetValue(group.Key, out string? key))
            {
                key = (++_nextKey).ToString(CultureInfo.InvariantCulture);
                _keys.Add(group.Key, key);
            }
            _rows.Add(key, members);
            IssueListItem item = MergeIssueText.Format(key, members, text, locationName, general, fileName);
            item.HexLocations = [.. members.SelectMany(static member => member.Locations).Distinct()
                .Select(location => hexRange?.Invoke(location)).OfType<IssueHexRangeViewModel>()
                .Select(HexLocation)];
            items.Add(item);
        }
        Model = items.Count == 0 ? null : new(items);
        string? selection = _rows.FirstOrDefault(pair => pair.Value.Any(occurrence =>
            occurrence.OccurrenceId == _selectedOccurrence)).Key;
        if (selection is null) { _selectedOccurrence = null; }
        // Publish the surviving key before replacing rows so the control can retain its selection.
        _ = SetProperty(ref _selectedKey, selection, nameof(SelectedKey));
        OnPropertyChanged(nameof(Model));
        OnPropertyChanged(nameof(Snapshot));
        OnPropertyChanged(nameof(SelectedOutputRanges));
    }

    internal void PublishFindings(IEnumerable<(string FileName, FirmwareInspectionSnapshot? Inspection)> inputs,
        ShellTextResources text, Func<string, string?> locationName,
        IEnumerable<CompositionIssue>? compilationIssues = null,
        Func<CompositionIssue, IEnumerable<string>>? affectedInputs = null, string? selectedTopology = null,
        Func<string, (string FileName, FirmwareInspectionSnapshot? Inspection)?>? inputForSpace = null)
    {
        string? selected = _selectedKey;
        Publish(null, text);
        Dictionary<object, string> previous = _findingKeys;
        _findingKeys = [];
        List<IssueListItem> items = [];
        (string FileName, FirmwareInspectionSnapshot? Inspection)[] inspected = [.. inputs];
        // A compilation refusal may precede per-input findings. Keep it unless a finding already owns it.
        CompositionIssue[] unlisted = [.. inspected.SelectMany(static input =>
            input.Inspection?.AuthoringCompilationIssues ?? []).Where(issue => !inspected.Any(input =>
                input.Inspection?.AuthoringCompilationFindings.Any(finding => ReferenceEquals(finding.Issue, issue)) == true))];
        CompositionIssue[] refusals = [.. (compilationIssues ?? []).Concat(unlisted).DistinctBy(static issue =>
            (issue.Code, issue.OperationId, issue.Severity, issue.Message))];
        foreach (CompositionIssue issue in refusals)
        {
            if (issue.Severity is not (CompositionIssueSeverity.Error or CompositionIssueSeverity.Warning)) { continue; }
            CompiledInputArtifactInspectionFinding[] findings = [.. inspected.SelectMany(static input =>
                input.Inspection?.AuthoringCompilationFindings ?? []).Where(finding => ReferenceEquals(finding.Issue, issue))];
            IssueListItem item = MergeIssueText.Format(FindingKey((issue.Code, issue.OperationId, issue.Severity, issue.Message)),
                issue, text, locationName, affectedInputs?.Invoke(issue), inputRefusal: compilationIssues is null && unlisted.Contains(issue),
                // A finding carries the refusal's operation id, which can name the other TP; the slot names its file.
                locations: findings.Select(static finding => finding.ToLocation(finding.Identity.SlotId)));
            item.HexLocations = [.. inspected.SelectMany(input => findings
                .Where(finding => input.Inspection?.AuthoringCompilationFindings.Contains(finding) == true)
                .Select(finding => HexRange(input.FileName, finding.ToLocation(), input.Inspection!, text)))
                .OfType<IssueHexRangeViewModel>().Select(HexLocation)];
            if (item.Message is { } message)
            {
                item.Message = MergeIssueText.FindingMessage(message, issue, inspected, findings, text, selectedTopology, inputForSpace);
            }
            if (issue.Code == "AB_FORMAT_PRIMARY_INVALID")
            {
                CompiledInputArtifactInspectionFinding? finding = findings.FirstOrDefault();
                (string fileName, FirmwareInspectionSnapshot? inspection) = inspected.FirstOrDefault(input => input.Inspection?.AuthoringCompilationFindings.Contains(finding!) == true);
                string name = finding is null ? "TPA / TPB" : locationName(finding.Identity.SlotId)!.Replace(" BIN", "", StringComparison.Ordinal);
                string? prefix = null, value = null, suffix = null;
                IssueListHexLocation? eye = null;
                string? location = fileName;
                if (finding?.VersionComplement is { } facts)
                {
                    (prefix, value, suffix) = (text.FormatInvariant("AbPrimaryValuePrefix", facts.Version, facts.ExpectedComplement),
                        facts.Complement.ToString("X2", CultureInfo.InvariantCulture), text.UseOriginalEnglishText ? "." : null);
                    string rangeLabel = FormattableString.Invariant($"0x{Math.Min(facts.VersionAddress, facts.ComplementAddress):X}–0x{Math.Max(facts.VersionAddress, facts.ComplementAddress):X}");
                    location = $"{fileName} · {rangeLabel}";
                    long start = Math.Min(facts.VersionAddress, facts.ComplementAddress) / 16 * 16;
                    long end = Math.Min(inspection?.Capture?.Bytes.Length ?? long.MaxValue,
                        ((Math.Max(facts.VersionAddress, facts.ComplementAddress) / 16) + 1) * 16);
                    IssueHexMark[] marks = [new(facts.VersionAddress, false, text.FormatInvariant("AbPrimaryVersionMark", facts.VersionAddress, facts.Version)),
                        new(facts.ComplementAddress, true, text.FormatInvariant("AbPrimaryComplementMark", facts.ComplementAddress, facts.Complement, facts.ExpectedComplement))];
                    if (inspection is not null && HexRange(fileName, finding.Identity.AddressSpaceId,
                        new(start, end - start), inspection, text, marks) is { } hex)
                    {
                        eye = HexLocation(hex) with { Label = location };
                    }
                }
                item.Message = new(finding is null ? text.Get("AbPrimaryUnreadableNoInput") : text.FormatInvariant(
                    finding.VersionComplement is null ? "AbPrimaryUnreadable" : "AbPrimaryMismatch", name), prefix, value, suffix,
                    location, eye, text.Get("AbPrimaryAction"), issue.Code);
                item = new(item.Key, item.Severity, item.Message.Headline, [], 1, [issue.Code]) { Message = item.Message };
                if (finding is not null) { _inputMessages[finding.Identity.SlotId] = item.Message!; }
            }
            items.Add(item);
        }
        foreach ((string fileName, FirmwareInspectionSnapshot? inspection) in inspected)
        {
            foreach (CompiledInputArtifactInspectionFinding finding in inspection?.AuthoringCompilationFindings ?? [])
            {
                if (finding.Severity is not (CompositionIssueSeverity.Error or CompositionIssueSeverity.Warning) ||
                    refusals.Contains(finding.Issue)) { continue; }
                IssueListItem item = MergeIssueText.Format(FindingKey(finding.Identity), finding, text, locationName);
                if (item.Message is { ValueSentence: not null } message)
                {
                    item.Message = message with
                    {
                        LocationText = fileName + " · " + finding.Identity.AddressSpaceId +
                            (finding.Identity.SourceRange is { } source ? " " + MergeIssueText.SourceRange(source, text) : string.Empty),
                    };
                }
                if (HexRange(fileName, finding.ToLocation(), inspection!, text) is { } range)
                {
                    item.HexLocations = [HexLocation(range)];
                }
                items.Add(item);
            }
        }
        Model = items.Count == 0 ? null : new(items);
        // A refresh that still lists the open finding keeps it open, as Publish keeps a surviving occurrence.
        _ = SetProperty(ref _selectedKey, items.Any(item => item.Key == selected) ? selected : null, nameof(SelectedKey));
        OnPropertyChanged(nameof(Model));

        string FindingKey(object identity)
        {
            if (!_findingKeys.TryGetValue(identity, out string? key))
            {
                key = previous.TryGetValue(identity, out string? kept) ? kept : (++_nextKey).ToString(CultureInfo.InvariantCulture);
                _findingKeys.Add(identity, key);
            }
            return key;
        }
    }

    private IssueListHexLocation HexLocation(IssueHexRangeViewModel range)
    {
        return new($"{range.FileName} · {range.RangeLabel}", range.Text.Get("ViewInHex"),
            () => HexDialog = range);
    }

    internal static IReadOnlyList<OutputConfirmationWarningRow> FormatWarningRows(
        CompositionIssueSnapshot snapshot, ShellTextResources text, Func<string, string?>? locationName)
    {
        MergeIssueProjection projection = new();
        projection.Publish(snapshot, text, locationName);
        // Keep the list's group sentence, but show each occurrence so rows and the badge count agree.
        return [.. (projection.Model?.Issues ?? []).Where(static item => item.Severity == IssueListSeverity.Warning)
            .SelectMany(item => projection._rows[item.Key].Select(occurrence => new OutputConfirmationWarningRow(
                string.Join(" · ", MergeIssueText.LocationChips([occurrence], text, locationName)),
                occurrence.Details.OfType<CompositionIssueSelectedFileDetail>().FirstOrDefault() is { } selected
                    ? text.FormatGeneralSelectedFileWarning(selected.Issue) : item.Sentence)))];
    }

    /// <summary>An error stays on its own surface until the list carries an error for that input.</summary>
    internal static bool ContainsInputDetail(CompositionIssueSnapshot? snapshot, string slotId, bool requireError)
    {
        return snapshot?.Occurrences.Any(occurrence =>
            (occurrence.Severity == CompositionIssueSeverity.Error ||
                (!requireError && occurrence.Severity == CompositionIssueSeverity.Warning)) &&
            occurrence.Details.OfType<CompositionIssueInputDetail>().Any() &&
            occurrence.Locations.Any(location => location.SlotId == slotId)) == true;
    }

    internal string? SlotKey(string slotId)
    {
        CompositionIssueOccurrence? target = SlotOccurrence(slotId);
        return target is null ? null : FindKey(occurrence => occurrence.OccurrenceId == target.OccurrenceId);
    }

    private CompositionIssueOccurrence? SlotOccurrence(string slotId)
    {
        return _rows.Values.SelectMany(static members => members)
            .Where(occurrence => occurrence.Locations.Any(location => location.SlotId == slotId) ||
                (occurrence.NavigationTarget is CompositionIssueSlotTarget target && target.SlotId == slotId))
            .OrderByDescending(static occurrence => occurrence.Details.OfType<CompositionIssueBlockerDetail>().Any())
            .ThenBy(static occurrence => occurrence.Severity == CompositionIssueSeverity.Error ? 0 : 1).FirstOrDefault();
    }

    internal string? BlockerKey(CapabilityActionBlocker? blocker)
    {
        return blocker is null ? null : FindKey(occurrence => occurrence.Details
            .OfType<CompositionIssueBlockerDetail>().Any(detail => detail.Blocker == blocker));
    }

    internal bool SelectSlot(string slotId)
    {
        CompositionIssueOccurrence? target = SlotOccurrence(slotId);
        return Select(SlotKey(slotId), occurrence => occurrence.OccurrenceId == target?.OccurrenceId);
    }

    internal bool SelectBlocker(CapabilityActionBlocker? blocker)
    {
        return Select(BlockerKey(blocker), occurrence => occurrence.Details.OfType<CompositionIssueBlockerDetail>()
            .Any(detail => detail.Blocker == blocker));
    }

    private string? FindKey(Func<CompositionIssueOccurrence, bool> matches)
    {
        return _rows.OrderBy(static pair => pair.Value[0].Severity == CompositionIssueSeverity.Error ? 0 : 1)
            .FirstOrDefault(pair => pair.Value.Any(matches)).Key;
    }

    private bool Select(string? key, Func<CompositionIssueOccurrence, bool> matches)
    {
        CloseHex();
        if (key is null) { return false; }
        _selectedOccurrence = _rows[key].FirstOrDefault(matches)?.OccurrenceId ?? _rows[key][0].OccurrenceId;
        _ = SetProperty(ref _selectedKey, key, nameof(SelectedKey));
        OnPropertyChanged(nameof(SelectedOutputRanges));
        return true;
    }
}
