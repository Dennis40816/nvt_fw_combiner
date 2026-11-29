// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Formats Application groups without manufacturing findings or changing their membership.</summary>
internal sealed class MergeIssueProjection : ObservableObject
{
    private readonly Dictionary<CompositionIssueGroupKey, string> _keys = [];
    private readonly Dictionary<string, CompositionIssueOccurrence[]> _rows = new(StringComparer.Ordinal);
    private CompositionIssueOccurrenceId? _selectedOccurrence;
    private string? _selectedKey;
    private int _nextKey;

    public CompositionIssueSnapshot? Snapshot { get; private set; }
    public IssueListModel? Model { get; private set; }

    public string? SelectedKey
    {
        get => _selectedKey;
        set
        {
            _selectedOccurrence = value is not null && _rows.TryGetValue(value, out CompositionIssueOccurrence[]? row)
                ? row[0].OccurrenceId : null;
            _ = SetProperty(ref _selectedKey, _selectedOccurrence is null ? null : value);
        }
    }

    internal void Publish(CompositionIssueSnapshot? snapshot, ShellTextResources text,
        Func<string, string?>? locationName = null)
    {
        if (Snapshot?.Identity != snapshot?.Identity)
        {
            _selectedOccurrence = null;
            _keys.Clear();
        }
        Snapshot = snapshot;
        _rows.Clear();
        List<IssueListItem> items = [];
        foreach (CompositionIssueGroup group in snapshot?.Groups ?? [])
        {
            CompositionIssueOccurrence[] members = [.. group.Members.Select(id =>
                snapshot!.Occurrences.Single(occurrence => occurrence.OccurrenceId == id))];
            if (!_keys.TryGetValue(group.Key, out string? key))
            {
                key = (++_nextKey).ToString(CultureInfo.InvariantCulture);
                _keys.Add(group.Key, key);
            }
            _rows.Add(key, members);
            items.Add(MergeIssueText.Format(key, members, text, locationName));
        }
        Model = items.Count == 0 ? null : new IssueListModel(items.OrderBy(static item => item.Severity));
        string? selection = _rows.FirstOrDefault(pair => pair.Value.Any(occurrence =>
            occurrence.OccurrenceId == _selectedOccurrence)).Key;
        if (selection is null) { _selectedOccurrence = null; }
        // Publish the surviving key before replacing rows so the control can retain its selection.
        _ = SetProperty(ref _selectedKey, selection, nameof(SelectedKey));
        OnPropertyChanged(nameof(Model));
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
        if (key is null) { return false; }
        _selectedOccurrence = _rows[key].FirstOrDefault(matches)?.OccurrenceId ?? _rows[key][0].OccurrenceId;
        _ = SetProperty(ref _selectedKey, key, nameof(SelectedKey));
        return true;
    }
}
