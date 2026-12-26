// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>The rule file action retained by the caller for a failed interaction.</summary>
internal enum RuleFileAction
{
    Open,
    Save,
    SaveAs,
}

internal sealed partial class MergeIssuePresentationViewModel
{
    public string? RuleIssueCode { get; private set; }
    private string? RuleLocation { get; set; }
    public string? RuleIssueTooltip => RuleLocation is null ? RuleIssueCode : RuleIssueCode + Environment.NewLine + RuleLocation;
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

    internal void SetRuleMessage(string? code, Func<ShellTextResources, string>? message, string? location = null)
    {
        RuleIssueCode = code;
        RuleLocation = location;
        _ruleMessage = message;
        NotifyRuleMessage();
    }

    internal void SetRuleActionFailure(RuleFileAction action, string? path)
    {
        SetRuleMessage("saved-rule.action.failed", text => text.GetRuleActionFailure(action, path), path);
    }

    private void NotifyRuleMessage()
    {
        OnPropertyChanged(nameof(RuleIssueMessage));
        OnPropertyChanged(nameof(RuleIssueCode));
        OnPropertyChanged(nameof(RuleIssueTooltip));
        OnPropertyChanged(nameof(HasRuleIssue));
    }

    internal void RefreshRuleText()
    {
        NotifyRuleMessage();
        OnPropertyChanged(nameof(GeneralMergeInitializerIssueMessage));
    }

    /// <summary>Keeps why a preparation refused this draft's fill byte, so Issues can say it.</summary>
    internal void AcceptGeneralRefusal(GeneralMergeDraftState draft, IReadOnlyList<CompositionIssue> issues)
    {
        CompositionIssue? refusal = issues.FirstOrDefault(static issue =>
            issue.Code == CompositionPlanningIssueCodes.MergeFillDisabled);
        _generalRefusal = refusal is null ? null : (draft, refusal);
    }

    /// <summary>Returns the fill byte refusal of exactly this draft, or null.</summary>
    internal CompositionIssue? GeneralRefusal(GeneralMergeDraftState? draft)
    {
        return _generalRefusal is { } refused && ReferenceEquals(refused.Draft, draft) ? refused.Issue : null;
    }

    internal void AcceptGeneralDraft(GeneralMergeDraftPreparation? preparation)
    {
        InitializerCode = preparation?.InitializerIssue?.Code;
        OnPropertyChanged(nameof(GeneralMergeInitializerIssueMessage));
        OnPropertyChanged(nameof(HasGeneralMergeInitializerIssue));
        SetRuleMessage(null, null);
        foreach (GeneralMergeMappingViewModel mapping in _merge?.GeneralMergeMappings ?? [])
        {
            mapping.HasAuthoringIssue = mapping.NeedsSlotFile || preparation?.DraftIssues.Any(issue =>
                issue.Code == CompositionPlanningIssueCodes.GeneralMergeRangeInvalid && issue.OperationId == mapping.MappingId) == true;
        }
    }
}
