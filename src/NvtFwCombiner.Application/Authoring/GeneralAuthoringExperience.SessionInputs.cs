using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Authoring;

internal sealed partial class GeneralAuthoringExperience
{
    private static GeneralMappingDraftRow[] FileRows(GeneralMappingDraftState draft)
    {
        return
        [
            .. draft.Rows.Where(static row =>
                row.Source.Kind == GeneralMappingSourceKind.FileArtifact),
        ];
    }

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
        GeneralMappingDraftState draft,
        IReadOnlyList<GeneralMappingDraftRow> fileRows,
        Dictionary<string, GeneralSelectedFileInspection> inspections)
    {
        Dictionary<string, long> observedLengths = fileRows.ToDictionary(
            static row => row.MappingId,
            row => inspections[row.MappingId].FileStamp.AcceptedLength,
            StringComparer.Ordinal);
        ResolvedCapability?[] retained =
        [
            .. fileRows.Select(row => TryRetainGeneralMappingCompilation(
                session,
                draft,
                row.MappingId,
                observedLengths[row.MappingId])),
        ];
        ResolvedCapability? capability = retained.Length > 0 &&
            retained[0] is { } first &&
            retained.All(candidate => ReferenceEquals(candidate, first))
                ? first
                : null;
        return (observedLengths, capability);
    }

    private static ResolvedCapability? TryRetainGeneralMappingCompilation(
        AuthoringSessionState session,
        GeneralMappingDraftState draft,
        string mappingId,
        long observedLength)
    {
        ActiveSessionSnapshot? current = session.CurrentSnapshot;
        GeneralMappingDraftState? currentMappings = current?.DraftState switch
        {
            GeneralMergeDraftState merge => merge.Mappings,
            GeneralMappingDraftState replace => replace,
            _ => null,
        };
        ResolvedCapability? exact = current?.ExactCapability;
        InputArtifactBinding? input = exact?.GeneralExecutionPlan?.InputBindings
            .SingleOrDefault(candidate =>
                StringComparer.Ordinal.Equals(candidate.BindingId, mappingId));
        AddressSpace? sourceSpace = input is null
            ? null
            : exact!.CompiledComposition.Plan.AddressSpaces.SingleOrDefault(candidate =>
                StringComparer.Ordinal.Equals(
                    candidate.AddressSpaceId,
                    input.AddressSpaceId));
        bool sameCompiledLength = sourceSpace is not null &&
            sourceSpace.Mutability == AddressSpaceMutability.Immutable &&
            sourceSpace.Length == observedLength;
        return current?.ExactCapability is { } capability &&
            currentMappings is not null &&
            sameCompiledLength &&
            currentMappings.HasSameCompilationInputs(draft)
                ? capability
                : null;
    }

    private static GeneralAuthoringSessionPreparation? AcceptSelectedFiles(
        AuthoringSessionState session,
        IReadOnlyList<GeneralMappingDraftRow> rows,
        Dictionary<string, GeneralSelectedFileInspection> inspections,
        string workflowLabel)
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
                    $"The selected General {workflowLabel} input became stale.",
                    row.MappingId);
            }
        }

        return null;
    }

    private static AuthoringCapabilityCatalogSnapshot CreateExactCatalog(
        ResolvedCapability capability,
        IReadOnlyList<GeneralInputResource> inputResources,
        GeneralMappingDraftState draft,
        long? referenceCapacity = null)
    {
        Dictionary<string, long> lengths = inputResources.ToDictionary(
            static resource => resource.SlotId,
            static resource => resource.LengthBytes,
            StringComparer.Ordinal);
        Dictionary<string, long> slotLengths = draft.Rows
            .Where(static row => row.Source.Kind == GeneralMappingSourceKind.FileArtifact)
            .ToDictionary(
                static row => row.MappingId,
                row => lengths.GetValueOrDefault(
                    row.MappingId,
                    row.SourceRange.EndExclusive),
                StringComparer.Ordinal);
        if (referenceCapacity is { } capacity)
        {
            slotLengths.Add(GeneralReplaceReferenceAddressSpaceId, capacity);
        }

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
