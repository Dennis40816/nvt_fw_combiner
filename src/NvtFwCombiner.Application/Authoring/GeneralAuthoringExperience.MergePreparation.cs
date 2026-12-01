using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;

namespace NvtFwCombiner.Application.Authoring;

internal sealed partial class GeneralAuthoringExperience
{
    public async ValueTask<GeneralAuthoringSessionPreparation>
        PrepareMergeSessionAsync(
            AuthoringSessionState session,
            string icId,
            GeneralMergeDraftState draft,
            CancellationToken cancellationToken,
            IProgress<AuthoringInspectionProgress>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(session);
        (AuthoringSessionState.GeneralPreparationLease lease, AuthoringSessionState prepared) =
            session.BeginGeneralPreparation();
        try
        {
            GeneralMappingDraftRow[] fileRows = FileRows(draft.Mappings);
            IProgress<AuthoringInspectionProgress>? itemProgress = fileRows.Length == 0 ? null : progress;
            itemProgress?.Report(new(0, fileRows.Length));
            // Check entry cancellation even when there are no file rows to capture.
            AuthoringSessionIssue? freshness = session.CheckGeneralPreparation(lease, cancellationToken);
            if (freshness is not null)
            {
                return Failed(freshness);
            }
            Dictionary<string, GeneralSelectedFileInspection> inspections = [];
            GeneralAuthoringSessionPreparation? captureFailure =
                await CaptureSelectedFilesAsync(fileRows, inspections, itemProgress, 0, fileRows.Length, cancellationToken,
                    collectFailures: true)
                    .ConfigureAwait(false);
            // Cancellation or supersession takes precedence over a capture failure.
            freshness = session.CheckGeneralPreparation(lease, cancellationToken);
            return freshness is not null
                ? Failed(freshness)
                : captureFailure ?? PrepareMergeCandidate(session, lease, prepared, icId, draft, fileRows,
                    inspections, cancellationToken);
        }
        finally
        {
            session.EndGeneralPreparation(lease);
        }
    }

    private GeneralAuthoringSessionPreparation PrepareMergeCandidate(
        AuthoringSessionState session,
        AuthoringSessionState.GeneralPreparationLease lease,
        AuthoringSessionState prepared,
        string icId,
        GeneralMergeDraftState draft,
        GeneralMappingDraftRow[] fileRows,
        Dictionary<string, GeneralSelectedFileInspection> inspections,
        CancellationToken cancellationToken)
    {
        Dictionary<string, long> observedLengths = fileRows.ToDictionary(
            static row => row.MappingId,
            row => inspections[row.MappingId].FileStamp.AcceptedLength,
            StringComparer.Ordinal);
        ResolvedCapability? retained = TryRetainGeneralMappingCompilation(
            prepared,
            draft.Mappings,
            fileRows,
            inspections);
        ResolvedCapability? retainedCapability = retained is not null &&
            prepared.CurrentSnapshot?.DraftState is GeneralMergeDraftState current &&
            current.OutputInitializer == draft.OutputInitializer
                ? retained
                : null;
        GeneralMergeAuthoringPlanResult candidate = _planner.PlanGeneralMerge(
            icId,
            draft,
            observedLengths,
            retainedCapability);
        AuthoringSessionIssue? freshness = session.CheckGeneralPreparation(lease, cancellationToken);
        if (freshness is not null)
        {
            return Failed(freshness);
        }
        if (candidate.Plan is not { } plan)
        {
            return Failed(candidate.Issues, candidate.Admission);
        }

        // Apply transitions only to the candidate; any late failure preserves
        // the previously accepted snapshot until successful adoption.
        if (!prepared.Activate(CreateExactCatalog(
                plan.Capability,
                plan.InputResources,
                plan.MappingDraft)).Succeeded)
        {
            return Failed("The selected General Merge route is unavailable.",
                code: AuthoringSessionIssueCodes.RouteUnavailable);
        }

        AuthoringSessionTransitionResult drafted = prepared.SetDraft(draft);
        GeneralAuthoringSessionPreparation? transitionFailure = drafted.Succeeded
            ? AcceptSelectedFiles(prepared, fileRows, inspections, "Merge")
            : Failed(drafted.Issue!);
        if (transitionFailure is not null)
        {
            return transitionFailure;
        }

        GeneralMergeDraftState acceptedDraft =
            (GeneralMergeDraftState)prepared.CurrentSnapshot!.DraftState!;
        if (!plan.MappingDraft.HasSameCompilationInputs(acceptedDraft.Mappings))
        {
            return Failed("The selected General Merge mapping compilation became stale.",
                code: AuthoringSessionIssueCodes.StaleInspection);
        }

        CapabilityActionReadinessSnapshot? readiness =
            PublishGeneralMergeReadiness(prepared, plan);
        if (readiness is null || !readiness.Build.IsAvailable)
        {
            return Failed("General Merge readiness could not be published.",
                code: AuthoringSessionIssueCodes.InvalidPublication);
        }
        AuthoringSessionTransitionResult adopted = session.TryAdoptGeneralPreparation(
            lease, prepared, cancellationToken);
        return adopted.Succeeded
            ? new GeneralAuthoringSessionPreparation(adopted.Snapshot, [], candidate.Admission, readiness)
            : Failed(adopted.Issue!);
    }
}
