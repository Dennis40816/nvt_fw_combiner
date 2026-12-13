using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

public sealed partial class CompositionRunService
{
    private static void ValidateAbMergeTopologyMetadata(
        CompositionRunRequest request,
        Dictionary<string, CompiledInputArtifactInspectionResult> inspections,
        List<CompositionIssue> issues)
    {
        if (!request.CompiledComposition.IsV2AbMergeRuntimeRoute ||
            !inspections.TryGetValue(CompositionAddressSpaceIds.TpAInput, out CompiledInputArtifactInspectionResult? a) ||
            !inspections.TryGetValue(CompositionAddressSpaceIds.TpBInput, out CompiledInputArtifactInspectionResult? b) ||
            a.Tp is null || b.Tp is null)
        {
            return;
        }

        AbMergeTopologyAdmissionResult admission = a.AcceptedPair is { } pair && ReferenceEquals(pair, b.AcceptedPair)
            ? pair.Topology
            : AbMergeTopologyAdmission.AssessAcceptedPair(a.Tp, b.Tp, request.AbMergeTopologySelection);
        issues.AddRange(admission.Issues);
    }

}
