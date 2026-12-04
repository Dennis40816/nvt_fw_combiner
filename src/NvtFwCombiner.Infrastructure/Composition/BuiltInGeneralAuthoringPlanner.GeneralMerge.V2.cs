using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class BuiltInGeneralAuthoringPlanner
{
    private const string GeneralMergeV2CandidateInputLengthUnsupported =
        "general-merge.v2-candidate.input-length-unsupported";
    private const string GeneralMergeV2CandidateCompilationUnexpected =
        "general-merge.v2-candidate.compilation-unexpected";
    private const string GeneralMergeLegacyPlanInvalid = "profile.plan.invalid";
    private const string GeneralMergeV2OperationOverlap =
        "profile.v2.plan.operation-overlap";

    private static CompositionIssue GeneralMergeMemberNotAdmitted(string icId)
    {
        return new CompositionIssue(CompositionPlanningIssueCodes.GeneralMergeMemberNotAdmitted,
            "The General Merge V2 candidate is currently admitted only for explicitly registered members.", icId);
    }

    internal static GeneralMergePlanningResult PlanGeneralMergeDraft(
        ICanonicalCapabilityQuery catalog,
        string icId,
        GeneralMergeV2CandidateRegistration? registration,
        GeneralMergeDraftState draft,
        GeneralSavedRuleResourcePolicy? savedRulePolicy,
        IReadOnlyDictionary<string, long> observedFileLengths,
        ResolvedCapability? retainedCapability,
        IBuiltInFirmwareSource firmwareSource)
    {
        GeneralMappingDraftState mappingDraft = draft.Mappings;
        savedRulePolicy ??= mappingDraft.SavedRuleResourcePolicy;
        SavedRuleV2GeneralMergeAdmissionContext parent;
        if (firmwareSource is IcBuiltInFirmwareSource ic)
        {
            BuiltInFirmwareSourceResult<SavedRuleV2GeneralMergeAdmissionContext> result = ic.ReadGeneralMergeParent(icId);
            if (result is BuiltInFirmwareSourceResult<SavedRuleV2GeneralMergeAdmissionContext>.Refused refused)
            {
                return new(null, null, [], refused.Refusal.Fact == "GeneralMerge.RoutePublication"
                    ? [GeneralMergeMemberNotAdmitted(icId)] : result.GetIssues());
            }
            parent = result.Require();
        }
        else
        {
            ArgumentNullException.ThrowIfNull(registration);
            parent = registration.Bundle.GetGeneralMergeSavedRuleAdmissionContext(registration.ProfileId);
        }
        GeneralTrustedParentResourcePolicy trustedParent =
            GeneralAuthoringAdmissionUseCase.CreateTrustedParentPolicy(
                parent.ParentBinding.ProfileId,
                mappingDraft,
                parent.ParentBinding);
        GeneralAuthoringAdmissionResult admission =
            GeneralAuthoringAdmissionUseCase.ResolveCandidate(
                mappingDraft,
                draft.OutputInitializer.Capacity,
                trustedParent,
                observedFileLengths,
                savedRulePolicy);
        if (!admission.IsAdmitted)
        {
            return new(null, admission, [], admission.ToCompositionIssues());
        }

        if (!TryCreateGeneralMergeMappings(
                admission,
                out IReadOnlyList<ExplicitMapping> mappings,
                out IReadOnlyList<AddressSpace> spaces,
                out IReadOnlyList<InputArtifactBinding> bindings,
                out IReadOnlyList<CompositionIssue> mappingIssues,
                allowUnbound: true))
        {
            return new(null, admission, mappings, mappingIssues);
        }

        if (spaces.Any(static space => space.Length > int.MaxValue))
        {
            return new(null, admission, mappings, [new CompositionIssue(
                GeneralMergeV2CandidateInputLengthUnsupported,
                "The General Merge V2 candidate accepts source inputs up to the supported in-memory composition size.",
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
            return new(null, admission, mappings, [new CompositionIssue(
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
                ? new(null, admission, mappings, [new CompositionIssue(
                    GeneralMergeV2CandidateCompilationUnexpected,
                    retainedPublicationMatches
                        ? "The retained General Merge compilation has no accepted execution plan."
                        : "The retained General Merge compilation belongs to another publication.")])
                : new(
                    new GeneralMergeCompiledPlan(
                        mappingDraft,
                        retainedCapability,
                        bindings,
                        admission.InputResources),
                    admission,
                    mappings,
                    []);
        }

        BuiltInFirmwareSourceResult<CompiledComposition> compile = firmwareSource.CompileLogicalOutput(
            new BuiltInGeneralMergeContractRequest(icId, draft.OutputInitializer, [.. spaces],
                [.. mappings.Select(static mapping => new ExplicitMapping(
                    mapping.MappingId,
                    mapping.Sequence,
                    mapping.OperationKind,
                    mapping.SourceBindingId,
                    mapping.SourceRange,
                    mapping.TargetSpaceId,
                    mapping.TargetRange,
                    mapping.OverlapPolicy,
                    mapping.Alignment,
                    mapping.Reason,
                    targetRegionId: null,
                    provenance: mapping.Provenance))]));
        try
        {
            return compile is not BuiltInFirmwareSourceResult<CompiledComposition>.Available available
                ? new(null, admission, mappings, NormalizeGeneralMergeV2Issues(compile.GetIssues()))
                : registration is not null && !IsExpectedGeneralMergeV2Candidate(available.Value, registration)
                ? new(null, admission, mappings, [new CompositionIssue(
                    GeneralMergeV2CandidateCompilationUnexpected,
                    "The selected General Merge V2 artifact does not match the candidate admission contract.",
                    registration.ProfileId)])
                : new(
                    new GeneralMergeCompiledPlan(
                        mappingDraft,
                        resolution.Route!.BindCompilation(available.Value)
                            .BindGeneralExecutionPlan(
                                new AcceptedGeneralExecutionPlan(admission, bindings)),
                        bindings,
                        admission.InputResources),
                    admission,
                    mappings,
                    []);
        }
        catch (CompilationContextRefusalException exception)
        {
            return new(null, admission, mappings, [new CompositionIssue(exception.Code, exception.Message, identity.RouteId)]);
        }
    }

    internal sealed record GeneralMergePlanningResult(
        GeneralMergeCompiledPlan? Plan,
        GeneralAuthoringAdmissionResult? Admission,
        IReadOnlyList<ExplicitMapping> ExplicitMappings,
        IReadOnlyList<CompositionIssue> Issues);

    internal sealed record GeneralMergeCompiledPlan(
        GeneralMappingDraftState MappingDraft,
        ResolvedCapability Capability,
        IReadOnlyList<InputArtifactBinding> MappingBindings,
        IReadOnlyList<GeneralInputResource> InputResources);

    private static bool IsExpectedGeneralMergeV2Candidate(
        CompiledComposition composition,
        GeneralMergeV2CandidateRegistration registration)
    {
        return composition.Eligibility == CompiledCompositionEligibility.V2PlanCompiled &&
               StringComparer.Ordinal.Equals(composition.V2Details.ProfileId, registration.ProfileId) &&
               StringComparer.Ordinal.Equals(composition.V2Details.ProfileVersion, registration.ProfileVersion) &&
               composition.V2Details.Provenance.Context is LogicalOutputV2CompilationContext context &&
               composition.V2Details.Provenance.Promotion.Stage ==
                   CompiledProfilePromotionStage.ExecutableCandidate &&
               StringComparer.Ordinal.Equals(context.FamilyId, registration.FamilyId) &&
               StringComparer.Ordinal.Equals(context.MemberId, registration.IcId);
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
