using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Authoring;

internal sealed partial class GeneralAuthoringExperience
{
    private async ValueTask<GeneralAuthoringSessionPreparation?> CaptureSelectedFilesAsync(
        IEnumerable<GeneralMappingDraftRow> rows,
        Dictionary<string, GeneralSelectedFileInspection> inspections,
        IProgress<AuthoringInspectionProgress>? progress,
        int completedWork,
        int totalWork,
        CancellationToken cancellationToken)
    {
        List<GeneralSelectedFileInspectionIssue> issues = [];
        foreach (GeneralMappingDraftRow row in rows)
        {
            GeneralSelectedFileInspectionResult inspected =
                await _selectedFileInspector.InspectAsync(
                        row.MappingId,
                        row.Source.Reference,
                        new AuthoringRevision(1),
                        cancellationToken)
                    .ConfigureAwait(false);
            completedWork++;
            progress?.Report(new(completedWork, totalWork));
            if (!inspected.Succeeded)
            {
                issues.Add(inspected.Issue!);
                continue;
            }

            inspections.Add(row.MappingId, inspected.Inspection!);
        }

        return issues.Count == 0 ? null : Failed(issues);
    }

    private static (Dictionary<string, long> ObservedLengths, ResolvedCapability? Retained) ResolveMappingInputs(
        AuthoringSessionState session,
        GeneralMergeDraftState draft,
        GeneralMappingDraftRow[] fileRows,
        Dictionary<string, GeneralSelectedFileInspection> inspections)
    {
        Dictionary<string, long> observedLengths = fileRows.ToDictionary(
            static row => row.MappingId,
            row => inspections[row.MappingId].FileStamp.AcceptedLength,
            StringComparer.Ordinal);
        // The accepted compilation is kept only as a whole: same output, mappings and source lengths.
        ResolvedCapability? retained =
            session.CurrentSnapshot is { ExactCapability: { } exact, DraftState: GeneralMergeDraftState accepted } &&
            accepted.OutputInitializer == draft.OutputInitializer &&
            accepted.Mappings.HasSameCompilationInputs(draft.Mappings) &&
            fileRows.Length > 0 &&
            fileRows.All(row => HasCompiledLength(exact, row.MappingId, observedLengths[row.MappingId]))
                ? exact
                : null;
        return (observedLengths, retained);
    }

    private static bool HasCompiledLength(ResolvedCapability exact, string mappingId, long observedLength)
    {
        InputArtifactBinding? input = exact.GeneralExecutionPlan?.InputBindings.SingleOrDefault(candidate =>
            StringComparer.Ordinal.Equals(candidate.BindingId, mappingId));
        return input is not null &&
            exact.CompiledComposition.Plan.AddressSpaces.SingleOrDefault(candidate =>
                StringComparer.Ordinal.Equals(candidate.AddressSpaceId, input.AddressSpaceId))
                is { Mutability: AddressSpaceMutability.Immutable } space &&
            space.Length == observedLength;
    }

    private static GeneralAuthoringSessionPreparation? AcceptSelectedFiles(
        AuthoringSessionState session,
        IReadOnlyList<GeneralMappingDraftRow> rows,
        Dictionary<string, GeneralSelectedFileInspection> inspections)
    {
        foreach (GeneralMappingDraftRow row in rows)
        {
            AuthoringSlotInspectionStartResult started =
                session.BeginSlotFileInspection(row.MappingId, row.Source.Reference);
            if (!started.Succeeded)
            {
                return Failed(started.Issue!);
            }

            if (!session.TryAcceptSlotFileInspection(
                    started.Lease!,
                    AtRevision(
                        inspections[row.MappingId],
                        started.Snapshot!.AuthoringRevision)).Succeeded)
            {
                return Failed(
                    "The selected Customized Merge input became stale.",
                    row.MappingId);
            }
        }

        return null;
    }

    private static AuthoringCapabilityCatalogSnapshot CreateExactCatalog(
        ResolvedCapability capability,
        IReadOnlyList<GeneralInputResource> inputResources,
        GeneralMappingDraftState draft)
    {
        var lengths = inputResources.ToDictionary(
            static resource => resource.SlotId,
            static resource => resource.LengthBytes,
            StringComparer.Ordinal);
        var slotLengths = draft.Rows
            .ToDictionary(
                static row => row.MappingId,
                row => lengths.GetValueOrDefault(
                    row.MappingId,
                    row.SourceRange.EndExclusive),
                StringComparer.Ordinal);
        return AuthoringCapabilityCatalogSnapshot.FromResolvedCapability(
            capability,
            slotLengths);
    }

    private static GeneralSelectedFileInspection AtRevision(
        GeneralSelectedFileInspection inspection,
        AuthoringRevision revision)
    {
        return new GeneralSelectedFileInspection(
            inspection.DefinitionId,
            revision,
            inspection.SelectedPathHint,
            inspection.FileStamp,
            inspection.DisplayNameHint,
            inspection.LastWriteTimeUtcHint,
            inspection.AcceptedBytes);
    }
}
