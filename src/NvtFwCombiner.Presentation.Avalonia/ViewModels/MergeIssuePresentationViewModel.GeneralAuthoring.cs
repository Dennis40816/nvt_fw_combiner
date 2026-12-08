// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class MergeIssuePresentationViewModel
{
    public string GeneralMergeInitializerIssueMessage { get; private set; } = string.Empty;

    public bool HasGeneralMergeInitializerIssue => !string.IsNullOrEmpty(GeneralMergeInitializerIssueMessage);

    internal void AcceptGeneralDraft(GeneralMergeDraftPreparation? preparation)
    {
        GeneralMergeInitializerIssueMessage = preparation?.Initializer.Issue?.Message ?? string.Empty;
        OnPropertyChanged(nameof(GeneralMergeInitializerIssueMessage));
        OnPropertyChanged(nameof(HasGeneralMergeInitializerIssue));
        foreach (GeneralMergeMappingViewModel mapping in _merge?.GeneralMergeMappings ?? [])
        {
            mapping.ApplyAuthoringIssue(preparation?.DraftIssues.FirstOrDefault(issue =>
                StringComparer.Ordinal.Equals(issue.OperationId, mapping.MappingId))?.Message);
        }
    }
}
