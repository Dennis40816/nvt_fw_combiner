// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class MergeIssuePresentationViewModel
{
    private ActiveSessionSnapshot? _selectedFileSession;
    private GeneralMergeDraftState? _selectedFileDraft;
    private CompositionIssueScopedInput<IReadOnlyList<CompositionIssue>>? _selectedFiles;

    internal async Task RunCompositionAsync(CompositionRunInvoker invoke, CompositionRunContext context,
        bool build, CompositionRunWork run, Action<string, string> loadErrorReport)
    {
        CompositionIssueSnapshot? selectedFileWarnings = null;
        await invoke(context, build, async (progress, cancellationToken) =>
        {
            CompositionRunOutcome outcome = await run(progress, cancellationToken).ConfigureAwait(false);
            selectedFileWarnings = (outcome as CompositionRunResult)?.IssueSnapshot;
            return outcome;
        }, loadErrorReport);
        // A revoked or superseded run never publishes its result, so it must not publish its warnings either.
        if (context.Mode == ExperienceIds.GeneralMerge && context.IsPublicationCurrent &&
            ReferenceEquals(context.Owner.CompletedContext, context) && context.AcceptedSession is { } session)
        {
            AcceptSelectedFileWarnings(session, selectedFileWarnings);
        }
    }

    private void AcceptSelectedFileWarnings(ActiveSessionSnapshot session, CompositionIssueSnapshot? snapshot)
    {
        if (!ReferenceEquals(session, CurrentSession)) { return; }
        _selectedFileSession = session;
        _selectedFileDraft = _generalDraft!();
        _selectedFiles = snapshot is { Occurrences.Count: > 0 }
            ? new(session.GetAuthoringIssueIdentity(), [.. snapshot.Occurrences.SelectMany(static occurrence => occurrence.Details)
                .OfType<CompositionIssueSelectedFileDetail>().Select(static detail => detail.Issue)]) : null;
        Refresh();
    }

    private CompositionIssueScopedInput<IReadOnlyList<CompositionIssue>>? SelectedFileIssues(ActiveSessionSnapshot? session)
    {
        if (!ReferenceEquals(session, _selectedFileSession) || !ReferenceEquals(_generalDraft?.Invoke(), _selectedFileDraft))
        {
            _selectedFiles = null;
        }
        return _selectedFiles;
    }
}
