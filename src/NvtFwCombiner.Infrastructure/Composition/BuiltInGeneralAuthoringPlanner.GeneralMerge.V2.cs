using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class BuiltInGeneralAuthoringPlanner
{
    private const string GeneralMergeV2CandidateInputLengthUnsupported =
        "customized-merge.v2-candidate.input-length-unsupported";
    private const string GeneralMergeV2CandidateCompilationUnexpected =
        "customized-merge.v2-candidate.compilation-unexpected";
    private const string GeneralMergeLegacyPlanInvalid = "profile.plan.invalid";
    private const string GeneralMergeV2OperationOverlap =
        "profile.v2.plan.operation-overlap";

    private static CompositionIssue GeneralMergeMemberNotAdmitted(string icId)
    {
        return new CompositionIssue(CompositionPlanningIssueCodes.GeneralMergeMemberNotAdmitted,
            "The Customized Merge V2 candidate is currently admitted only for explicitly registered members.", icId);
    }

    internal static GeneralMergeAuthoringPlanResult PlanGeneralMergeDraft(
        ICanonicalCapabilityQuery catalog,
        string icId,
        GeneralMergeDraftState draft,
        IReadOnlyDictionary<string, long> observedFileLengths,
        ResolvedCapability? retainedCapability,
        IcBuiltInFirmwareSource firmwareSource)
    {
        if (firmwareSource.Publication.RefuseMergeFill(icId, ExperienceIds.GeneralMerge, draft.OutputInitializer.FillByte) is { } fillRefusal)
        {
            return new(null, null, [fillRefusal]);
        }

        GeneralMappingDraftState mappingDraft = draft.Mappings;
        BuiltInFirmwareSourceResult<SavedRuleV2GeneralMergeAdmissionContext> result = firmwareSource.ReadGeneralMergeParent(icId);
        if (result is BuiltInFirmwareSourceResult<SavedRuleV2GeneralMergeAdmissionContext>.Refused refused)
        {
            return new(null, null, refused.Refusal.Fact == "GeneralMerge.RoutePublication"
                ? [GeneralMergeMemberNotAdmitted(icId)] : result.GetIssues());
        }
        SavedRuleV2GeneralMergeAdmissionContext parent = result.Require();
        GeneralTrustedParentResourcePolicy trustedParent =
            GeneralAuthoringAdmissionUseCase.CreateTrustedParentPolicy(
                parent.ParentBinding.ProfileId,
                mappingDraft);
        GeneralAuthoringAdmissionResult admission =
            GeneralAuthoringAdmissionUseCase.ResolveCandidate(
                mappingDraft,
                draft.OutputInitializer.Capacity,
                trustedParent,
                observedFileLengths);
        if (!admission.IsAdmitted)
        {
            return new(null, admission, admission.ToCompositionIssues());
        }

        (IReadOnlyList<ExplicitMapping> mappings, IReadOnlyList<AddressSpace> spaces,
            IReadOnlyList<InputArtifactBinding> bindings) = CreateGeneralMergeMappings(admission);
        if (spaces.Any(static space => space.Length > int.MaxValue))
        {
            return new(null, admission, [new CompositionIssue(
                GeneralMergeV2CandidateInputLengthUnsupported,
                "The Customized Merge V2 candidate accepts source inputs up to the supported in-memory composition size.",
                "source")]);
        }

        CapabilityRouteIdentity identity = new(
            icId,
            ExperienceIds.GeneralMerge,
            "not-applicable",
            "generic");
        CapabilityRouteResolutionResult resolution = catalog.ResolveDynamicRoute(identity.RouteId);
        if (!resolution.Succeeded)
        {
            return new(null, admission, [new CompositionIssue(
                resolution.Issue!.Code,
                resolution.Issue.Message)]);
        }

        if (retainedCapability is not null)
        {
            bool retainedPublicationMatches = catalog.ResolveCurrentCompilation(
                retainedCapability.CompiledComposition, retainedCapability) is not null &&
                retainedCapability.Identity == resolution.Route!.Identity;
            return !retainedPublicationMatches ||
                retainedCapability.GeneralExecutionPlan is null
                ? new(null, admission, [new CompositionIssue(
                    GeneralMergeV2CandidateCompilationUnexpected,
                    retainedPublicationMatches
                        ? "The retained Customized Merge compilation has no accepted execution plan."
                        : "The retained Customized Merge compilation belongs to another publication.")])
                : new(new GeneralMergeAuthoringPlan(mappingDraft, retainedCapability, admission.InputResources),
                    admission, []);
        }

        BuiltInFirmwareSourceResult<CompiledComposition> compile = firmwareSource.CompileLogicalOutput(
            new BuiltInGeneralMergeContractRequest(icId, draft.OutputInitializer, [.. spaces], [.. mappings]));
        try
        {
            return compile is not BuiltInFirmwareSourceResult<CompiledComposition>.Available available
                ? new(null, admission, NormalizeGeneralMergeV2Issues(compile.GetIssues()))
                : new(
                    new GeneralMergeAuthoringPlan(
                        mappingDraft,
                        resolution.Route!.BindCompilation(available.Value)
                            .BindGeneralExecutionPlan(
                                new AcceptedGeneralExecutionPlan(admission, bindings)),
                        admission.InputResources),
                    admission,
                    []);
        }
        catch (CompilationContextRefusalException exception)
        {
            return new(null, admission, [new CompositionIssue(exception.Code, exception.Message, identity.RouteId)]);
        }
    }

    private static CompositionIssue[] NormalizeGeneralMergeV2Issues(
        IReadOnlyList<CompositionIssue> issues)
    {
        return
        [
            .. issues.Select(static issue =>
                StringComparer.Ordinal.Equals(issue.Code, GeneralMergeV2OperationOverlap)
                    ? new CompositionIssue(
                        GeneralMergeLegacyPlanInvalid,
                        issue.Message,
                        issue.OperationId)
                    : issue),
        ];
    }
}
