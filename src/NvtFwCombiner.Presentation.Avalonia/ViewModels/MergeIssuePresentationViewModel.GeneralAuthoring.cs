// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class MergeIssuePresentationViewModel
{
    public string? RuleIssueCode { get; private set; }
    private Func<ShellTextResources, string>? _ruleMessage;
    private string? InitializerCode { get; set; }
    public string RuleIssueMessage => _ruleMessage?.Invoke(Text) ?? string.Empty;
    public bool HasRuleIssue => _ruleMessage is not null;
    public string GeneralMergeInitializerIssueMessage => InitializerCode switch
    {
        null => string.Empty,
        GeneralMergeInitializerIssueCodes.CapacityInvalid => Text.Format("InitializerCapacityInvalid", _merge?.GeneralMergeOutputLength),
        GeneralMergeInitializerIssueCodes.CapacityUnsupported => Text.Format("InitializerCapacityUnsupported", _merge?.GeneralMergeOutputLength, GeneralMergeOutputInitializer.MaximumCapacity),
        GeneralMergeInitializerIssueCodes.FillByteInvalid => Text.Format("InitializerFillByteInvalid", _merge?.GeneralMergeOutputFillByte),
        _ => Text.Format("InitializerCapacityInvalid", _merge?.GeneralMergeOutputLength),
    };

    public bool HasGeneralMergeInitializerIssue => !string.IsNullOrEmpty(GeneralMergeInitializerIssueMessage);

    internal void SetRuleMessage(string? code, Func<ShellTextResources, string>? message)
    {
        RuleIssueCode = code;
        _ruleMessage = message;
        NotifyRuleMessage();
    }

    private void NotifyRuleMessage()
    {
        OnPropertyChanged(nameof(RuleIssueMessage));
        OnPropertyChanged(nameof(RuleIssueCode));
        OnPropertyChanged(nameof(HasRuleIssue));
    }

    internal void RefreshRuleText()
    {
        NotifyRuleMessage();
        OnPropertyChanged(nameof(GeneralMergeInitializerIssueMessage));
        foreach (GeneralMergeMappingViewModel mapping in _merge?.GeneralMergeMappings ?? [])
        {
            if (mapping.NeedsSlotFile) { ApplyMissingSlot(mapping); }
        }
    }

    private void ApplyMissingSlot(GeneralMergeMappingViewModel mapping)
    {
        mapping.ApplyAuthoringIssue(Text.Format("RuleMissingBin", mapping.SlotName));
    }

    internal void AcceptGeneralDraft(GeneralMergeDraftPreparation? preparation)
    {
        InitializerCode = preparation?.Initializer.Issue?.Code;
        OnPropertyChanged(nameof(GeneralMergeInitializerIssueMessage));
        OnPropertyChanged(nameof(HasGeneralMergeInitializerIssue));
        SetRuleMessage(null, null);
        foreach (GeneralMergeMappingViewModel mapping in _merge?.GeneralMergeMappings ?? [])
        {
            if (mapping.NeedsSlotFile)
            {
                ApplyMissingSlot(mapping);
                continue;
            }
            mapping.ApplyAuthoringIssue(preparation?.DraftIssues.FirstOrDefault(issue =>
                StringComparer.Ordinal.Equals(issue.OperationId, mapping.MappingId))?.Message);
        }
    }
}
