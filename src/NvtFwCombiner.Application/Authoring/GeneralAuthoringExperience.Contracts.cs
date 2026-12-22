using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

#pragma warning disable CS1591 // Infrastructure adapter contracts are not end-user API.

namespace NvtFwCombiner.Application.Authoring;

public interface IGeneralAuthoringPlanner
{
    GeneralAuthoringAdmissionResult GetGeneralMergeAdmission(
        string icId,
        GeneralMergeDraftState draft);

    GeneralMergeOutputInitializer GetGeneralMergeDefaultOutputInitializer(string icId);

    GeneralMergeAuthoringPlanResult PlanGeneralMerge(
        string icId,
        GeneralMergeDraftState draft,
        IReadOnlyDictionary<string, long> observedFileLengths,
        ResolvedCapability? retainedCapability);
}

public sealed record GeneralMergeAuthoringPlan(
    GeneralMappingDraftState MappingDraft,
    ResolvedCapability Capability,
    IReadOnlyList<GeneralInputResource> InputResources);

public sealed record GeneralMergeAuthoringPlanResult(
    GeneralMergeAuthoringPlan? Plan,
    GeneralAuthoringAdmissionResult? Admission,
    IReadOnlyList<CompositionIssue> Issues);
