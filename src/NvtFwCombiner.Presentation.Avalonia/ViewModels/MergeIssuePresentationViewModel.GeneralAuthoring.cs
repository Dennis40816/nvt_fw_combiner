// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class MergeIssuePresentationViewModel
{
    internal string? RuleIssueCode { get; private set; }
    private Func<ShellTextResources, string>? _ruleMessage;
    private string? InitializerMessage { get; set; }
    public string GeneralMergeInitializerIssueMessage => _ruleMessage?.Invoke(Text) ?? InitializerMessage ?? string.Empty;

    public bool HasGeneralMergeInitializerIssue => !string.IsNullOrEmpty(GeneralMergeInitializerIssueMessage);

    internal void SetRuleMessage(string? code, Func<ShellTextResources, string>? message)
    {
        RuleIssueCode = code;
        _ruleMessage = message;
        NotifyGeneralMessage();
    }

    private void NotifyGeneralMessage()
    {
        OnPropertyChanged(nameof(GeneralMergeInitializerIssueMessage));
        OnPropertyChanged(nameof(HasGeneralMergeInitializerIssue));
    }

    internal void RefreshRuleText()
    {
        NotifyGeneralMessage();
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
        InitializerMessage = preparation?.Initializer.Issue?.Message;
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
