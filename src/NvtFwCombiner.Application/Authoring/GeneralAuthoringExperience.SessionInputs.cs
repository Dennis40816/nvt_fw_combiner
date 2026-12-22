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
        ActiveSessionSnapshot? snapshot,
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
            snapshot is { ExactCapability: { } exact, DraftState: GeneralMergeDraftState accepted } &&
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
}
