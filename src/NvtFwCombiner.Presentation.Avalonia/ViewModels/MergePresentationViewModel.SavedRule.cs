using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Presentation.Avalonia.Behaviors;
using static NvtFwCombiner.Application.Authoring.AuthoringByteRangeCodec;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class MergePresentationViewModel
{
    private readonly ILocalFileStore _localFiles;
    private GeneralMergeDraftState? _saveDraft;
    private string? _rulePath;
    private string? _ruleIc;
    private int _layoutReplacements;
    private int _saveRequests;
    private int _appliedSave;
    private readonly ScriptSkipChoice _scriptSkips = new();
    private readonly PendingOperations _ruleSaves = new();

    internal Task WhenRuleSavesIdleAsync()
    {
        return _ruleSaves.WhenIdleAsync();
    }

    public string? CurrentRuleName { get; private set; }
    // The view pads empty addresses to the width of the output size, so compare values, not text.
    public bool WouldDiscardRuleRows => GeneralMergeMappings.Any(row => row.HasCopy ||
        !IsZeroAddress(row.SourceStartAddress) || !IsZeroAddress(row.TargetStartAddress) || !IsZeroAddress(row.Length));
    private static bool IsZeroAddress(string text)
    {
        return HexTextInputBehavior.KeepsAddressValue(text, "0x00000");
    }

    public bool CanOpenRule => IsGeneralMergeModeSelected && HasSelectedIc && !_stateBindings.IsRunInProgress();
    public bool CanSaveRule => _rulePath is not null && CanSaveRuleAs;
    public bool CanSaveRuleAs => CanOpenRule && _saveDraft is not null;
    internal GeneralMergeMappingViewModel? IncompleteMapping => IsGeneralMergeModeSelected
        ? GeneralMergeMappings.FirstOrDefault(static row => row.HasAuthoringIssue && !row.NeedsSlotFile) : null;
    public string RuleSaveHint => Issues.HasGeneralMergeInitializerIssue ? Issues.GeneralMergeInitializerIssueMessage
        : IncompleteMapping is { } row
            ? Text.Format("RuleRangesIncomplete", MergeIssueText.Mapping(row.Index, Text))
            : Text.Get("RuleRangesRequired");
    internal string SuggestedRuleFileName => CurrentRuleName is null ? $"{SelectedIc}-rule.json" : $"{CurrentRuleName}.json";

    public async Task<bool> OpenRuleAsync(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string fullPath = FirmwarePathDisplay.Normalize(path);
        GeneralMergeDraftState? previous = _saveDraft;
        SavedRuleInspection inspection = await Task.Run(() => _compositionServices.SavedRuleAuthoring.InspectSavedRule(fullPath));
        if (!_stateBindings.IsMergePageActive() || !IsGeneralMergeModeSelected ||
            !ReferenceEquals(previous, _saveDraft) || _stateBindings.IsRunInProgress())
        {
            return false;
        }
        string fileName = Path.GetFileName(fullPath);
        if (inspection.Issues is [{ Code: SavedRuleIssueCodes.V2Retired }])
        {
            return RefuseRule(SavedRuleIssueCodes.V2Retired, text => text.Format("RuleVersionTwo", fileName));
        }
        if (inspection.V3 is not { } rule)
        {
            return RefuseRule(inspection.Issues[0], fileName);
        }
        if (!rule.Scripts.IsEmpty)
        {
            return RefuseRule("saved-rule.scripts.unsupported",
                text => text.Format("RuleScriptsUnsupported", fileName, string.Join(", ", rule.Scripts.Select(script => script.Name))));
        }
        if (rule.Ic != SelectedIc)
        {
            return RefuseRule("saved-rule.ic.mismatch", text => text.Format("RuleSelectIc", fileName, rule.Ic, SelectedIc));
        }

        foreach (GeneralMergeMappingViewModel row in GeneralMergeMappings)
        {
            row.PropertyChanged -= GeneralMergeMappingPropertyChanged;
        }
        GeneralMergeMappings.Clear();
        foreach (GeneralMappingDraftRow copy in rule.Layout.Mappings.Rows)
        {
            AddGeneralMergeRow(copy);
        }
        _layoutReplacements++;
        SetCurrentRule(fullPath, rule.Name);
        (_scriptSkips.Ic, _scriptSkips.Skipped) = (rule.Ic, rule.SkippedGlobalScripts);
        ApplyGeneralMergeOutputInitializer(FormatHex(rule.Layout.OutputInitializer.Capacity, 5),
            FormatHex(rule.Layout.OutputInitializer.FillByte, 2), publishChanges: true);
        return true;
    }

    private void AddGeneralMergeRow(GeneralMappingDraftRow? copy)
    {
        // The names are always 1 to n, so a new row takes the next one.
        int ordinal = GeneralMergeMappings.Count + 1;
        var row = new GeneralMergeMappingViewModel(GeneralMergeIds.MappingId(ordinal), ordinal, Text);
        if (copy is not null)
        {
            row.SlotName = copy.SourceReference;
            row.SourceStartAddress = FormatHex(copy.SourceRange.Start, 5);
            row.TargetStartAddress = FormatHex(copy.TargetRange.Start, 5);
            row.Length = FormatHex(copy.TargetRange.Length, 5);
        }
        row.PropertyChanged += GeneralMergeMappingPropertyChanged;
        GeneralMergeMappings.Add(row);
    }

    public Task<bool> SaveRuleAsync()
    {
        return CanSaveRule ? SaveRuleCoreAsync(_rulePath!, CurrentRuleName!) : Task.FromResult(false);
    }

    public Task<bool> SaveRuleAsAsync(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return CanSaveRuleAs
            ? SaveRuleCoreAsync(FirmwarePathDisplay.Normalize(path), Path.GetFileNameWithoutExtension(path))
            : Task.FromResult(false);
    }

    private async Task<bool> SaveRuleCoreAsync(string path, string name)
    {
        using IDisposable save = _ruleSaves.Begin();
        GeneralMergeDraftState draft = _saveDraft!;
        GeneralMergeMappingViewModel[] rows = [.. GeneralMergeMappings.Where(row => row.HasCopy)];
        HashSet<string> used = new(rows.Select(row => row.SlotName).OfType<string>(), StringComparer.Ordinal);
        Dictionary<string, string> byFile = new(FirmwarePathDisplay.PathComparer);
        List<GeneralMappingDraftRow> copies = [];
        foreach (GeneralMergeMappingViewModel row in rows)
        {
            string? slot = row.SlotName;
            if (slot is null)
            {
                string file = FirmwarePathDisplay.Normalize(row.FilePath!);
                if (!byFile.TryGetValue(file, out slot))
                {
                    slot = SavedRuleV3.AllocateSlot(Path.GetFileNameWithoutExtension(file), used);
                    byFile.Add(file, slot);
                }
            }
            copies.Add(draft.Mappings.Rows[copies.Count].RebindSelectedFile(slot));
        }

        SavedRuleV3 rule = new(name, SelectedIc, new(draft.OutputInitializer, new GeneralMappingDraftState(copies)), [])
        {
            SkippedGlobalScripts = _scriptSkips.Skipped,
        };
        string[] selected = [.. rows.Where(row => row.HasFile).Select(row => row.FilePath!),
            .. StandardMergeSlots.Concat(AbMergeSlots).Where(slot => slot.HasFile).Select(slot => slot.FilePath!)];
        int layout = _layoutReplacements;
        int request = ++_saveRequests;
        SavedRuleValidationIssue? issue = await rule.SaveAsync(
            _compositionServices.SavedRuleAuthoring, _localFiles, path, selected, CancellationToken.None);
        // Edits made while writing do not change which file was written; only a replaced layout or IC does.
        if (layout != _layoutReplacements || SelectedIc != rule.Ic)
        {
            return issue is null;
        }
        if (issue is not null)
        {
            return RefuseRule(issue, Path.GetFileName(path));
        }
        // A later request decides the destination, even when an earlier write finishes after it.
        if (request < _appliedSave)
        {
            return true;
        }
        _appliedSave = request;
        // Manual rows stay unlinked: a BIN chosen later for one row must not change another row.
        SetCurrentRule(path, name);
        NotifyRuleState();
        return true;
    }

    private void SetCurrentRule(string? path, string? name)
    {
        _rulePath = path;
        _ruleIc = path is null ? null : SelectedIc;
        CurrentRuleName = name;
        if (path is null)
        {
            _scriptSkips.Skipped = [];
        }
        Issues.SetRuleMessage(null, null);
        OnPropertyChanged(nameof(CurrentRuleName));
    }

    private void NotifyRuleState()
    {
        OnPropertyChanged(nameof(CanOpenRule));
        OnPropertyChanged(nameof(CanSaveRule));
        OnPropertyChanged(nameof(CanSaveRuleAs));
        OnPropertyChanged(nameof(RuleSaveHint));
        OnPropertyChanged(nameof(WouldDiscardRuleRows));
    }

    private bool RefuseRule(SavedRuleValidationIssue issue, string fileName)
    {
        string key = issue.Code switch
        {
            SavedRuleIssueCodes.DestinationInput => "RuleDestinationInput",
            SavedRuleIssueCodes.WriteFailed => "RuleWriteFailed",
            _ => "RuleInvalid",
        };
        return RefuseRule(issue.Code, text => text.Format(key, fileName), issue.Path);
    }

    private bool RefuseRule(string code, Func<ShellTextResources, string> message, string? location = null)
    {
        Issues.SetRuleMessage(code, message, location);
        return false;
    }

    internal void ShareSlotFile(GeneralMergeMappingViewModel selected)
    {
        ArgumentNullException.ThrowIfNull(selected);
        _isApplyingGeneralMergePreparation = true;
        try
        {
            foreach (GeneralMergeMappingViewModel row in GeneralMergeMappings)
            {
                if (row == selected || row.SlotName != selected.SlotName) { continue; }
                // Reselecting the same path must recapture every copy of this slot.
                if (row.FilePath == selected.FilePath) { row.InvalidateFileInspection(); }
                else { row.FilePath = selected.FilePath; }
            }
        }
        finally
        {
            _isApplyingGeneralMergePreparation = false;
        }
    }
}
