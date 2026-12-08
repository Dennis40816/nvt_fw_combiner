// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;

namespace NvtFwCombiner.Application.Authoring;

internal sealed partial class GeneralAuthoringExperience
{
    private async ValueTask<GeneralAuthoringSessionPreparation> PrepareMergeCandidateAsync(
        AuthoringSessionState session,
        string icId,
        GeneralMergeDraftState draft,
        CancellationToken cancellationToken,
        IProgress<AuthoringInspectionProgress>? progress)
    {
        cancellationToken.ThrowIfCancellationRequested();
        GeneralMappingDraftRow[] fileRows = FileRows(draft.Mappings);
        IProgress<AuthoringInspectionProgress>? itemProgress = fileRows.Length == 0 ? null : progress;
        Dictionary<string, GeneralSelectedFileInspection> inspections = [];
        ActiveSessionSnapshot? currentSession = session.CurrentSnapshot;
        foreach (GeneralMappingDraftRow row in fileRows)
        {
            AuthoringSlotState? selected = currentSession?.SelectedIc == icId
                ? currentSession.Slots.SingleOrDefault(slot => slot.DefinitionId == row.MappingId)
                : null;
            if (row.Source.AcceptedFileStamp is { } stamp &&
                selected?.FileStamp == stamp && selected.SelectedPath == row.Source.Reference &&
                selected.AcceptedBytes is { } bytes)
            {
                inspections.Add(row.MappingId, new GeneralSelectedFileInspection(
                    row.MappingId, currentSession!.AuthoringRevision, row.Source.Reference,
                    stamp, acceptedBytes: bytes));
            }
        }

        itemProgress?.Report(new(inspections.Count, fileRows.Length));
        GeneralAuthoringSessionPreparation? captureFailure =
            await CaptureSelectedFilesAsync(fileRows.Where(row => !inspections.ContainsKey(row.MappingId)),
                    inspections, itemProgress, inspections.Count, fileRows.Length, cancellationToken)
                .ConfigureAwait(false);
        if (captureFailure is not null)
        {
            return captureFailure;
        }

        IReadOnlyDictionary<string, long> observedLengths = fileRows.ToDictionary(
            static row => row.MappingId,
            row => inspections[row.MappingId].FileStamp.AcceptedLength,
            StringComparer.Ordinal);
        ResolvedCapability? retained = TryRetainGeneralMappingCompilation(
            session,
            draft.Mappings,
            fileRows,
            inspections);
        ResolvedCapability? retainedCapability = retained is not null &&
            session.CurrentSnapshot?.DraftState is GeneralMergeDraftState current &&
            current.OutputInitializer == draft.OutputInitializer
                ? retained
                : null;
        GeneralMergeAuthoringPlanResult candidate = _planner.PlanGeneralMerge(
            icId,
            draft,
            observedLengths,
            retainedCapability);
        if (candidate.Plan is not { } plan)
        {
            return Failed(candidate.Issues, candidate.Admission);
        }

        if (!session.Activate(CreateExactCatalog(
                plan.Capability,
                plan.InputResources,
                plan.MappingDraft)).Succeeded)
        {
            return Failed("The selected General Merge route is unavailable.");
        }

        AuthoringSessionTransitionResult drafted = session.SetDraft(draft);
        GeneralAuthoringSessionPreparation? transitionFailure = drafted.Succeeded
            ? AcceptSelectedFiles(session, fileRows, inspections, "Merge")
            : Failed(drafted.Issue!);
        if (transitionFailure is not null)
        {
            return transitionFailure;
        }

        GeneralMergeDraftState acceptedDraft =
            (GeneralMergeDraftState)session.CurrentSnapshot!.DraftState!;
        if (!plan.MappingDraft.HasSameCompilationInputs(acceptedDraft.Mappings))
        {
            return Failed("The selected General Merge mapping compilation became stale.");
        }

        CapabilityActionReadinessSnapshot? readiness =
            PublishGeneralMergeReadiness(session, plan);
        return readiness is not null && readiness.Build.IsAvailable
            ? new GeneralAuthoringSessionPreparation(
                session.CurrentSnapshot,
                [],
                candidate.Admission,
                readiness)
            : Failed("General Merge readiness could not be published.");
    }
}
