// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Authoring;

internal sealed partial class GeneralAuthoringExperience
{
    private async ValueTask<GeneralAuthoringSessionPreparation> PrepareAndAcceptMergeAsync(
        AuthoringSessionState session,
        GeneralMergePreparationClaim claim,
        string icId,
        GeneralMergeDraftState draft,
        Dictionary<string, (VendorFooterParseResult Fields, string Algorithm)> footers,
        CancellationToken cancellationToken,
        IProgress<AuthoringInspectionProgress>? progress)
    {
        cancellationToken.ThrowIfCancellationRequested();
        GeneralMappingDraftRow[] fileRows = [.. draft.Mappings.Rows];
        IProgress<AuthoringInspectionProgress>? itemProgress = fileRows.Length == 0 ? null : progress;
        Dictionary<string, GeneralSelectedFileInspection> inspections = [];
        ActiveSessionSnapshot? currentSession = claim.Snapshot;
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
                    row.Source.Reference, stamp, acceptedBytes: bytes));
            }
        }

        itemProgress?.Report(new(inspections.Count, fileRows.Length));
        GeneralAuthoringSessionPreparation? captureFailure =
            await CaptureSelectedFilesAsync(fileRows.Where(row => !inspections.ContainsKey(row.MappingId)),
                    inspections, itemProgress, inspections.Count, fileRows.Length, cancellationToken)
                .ConfigureAwait(false);
        // Shown only: a Customized Merge keeps its input bytes, so a wrong footer value refuses nothing.
        foreach ((string id, GeneralSelectedFileInspection file) in inspections)
        {
            if (_footerDeclarations is not null && InputVendorFooter.Read(_footerDeclarations.DynamicCompiler.Value,
                    icId, ExperienceIds.GeneralMerge, file.AcceptedByteArray) is { Intent: { } intent, Fields: { } fields })
            {
                footers[id] = (fields, intent.Algorithm);
            }
        }

        if (captureFailure is not null)
        {
            return captureFailure;
        }

        (Dictionary<string, long> observedLengths, ResolvedCapability? retainedCapability) =
            ResolveMappingInputs(claim.Snapshot, draft, fileRows, inspections);
        GeneralMergeAuthoringPlanResult candidate = _planner.PlanGeneralMerge(
            icId,
            draft,
            observedLengths,
            retainedCapability);
        if (candidate.Plan is not { } plan)
        {
            return Failed(candidate.Issues, candidate.Admission);
        }

        if (!plan.MappingDraft.HasSameCompilationInputs(draft.Mappings))
        {
            return Failed("The selected Customized Merge mapping compilation became stale.");
        }

        CapabilityActionReadinessSnapshot readiness = ResolveGeneralMergeReadiness(plan, claim.Revision);
        if (!readiness.Build.IsAvailable)
        {
            return Failed("Customized Merge readiness could not be published.");
        }

        AuthoringSessionTransitionResult accepted = session.TryAcceptGeneralMerge(
            claim,
            CreateExactCatalog(plan.Capability, plan.InputResources, plan.MappingDraft),
            draft,
            inspections);
        return accepted.Issue switch
        {
            null => new GeneralAuthoringSessionPreparation(accepted.Snapshot, [], candidate.Admission, readiness),
            { Code: AuthoringSessionIssueCodes.StalePublication } issue => Failed(issue),
            { Code: AuthoringSessionIssueCodes.StaleInspection } issue =>
                Failed("The selected Customized Merge input became stale.", issue.Subject),
            _ => Failed("The selected Customized Merge route is unavailable."),
        };
    }
}
