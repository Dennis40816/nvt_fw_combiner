using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class BuiltInGeneralAuthoringPlanner(
    IBuiltInFirmwareSource firmwareSource,
    ICanonicalCapabilityQuery catalog,
    IStandardMergeCompilationPort compiler,
    ICompositionCapabilityExperience projection) : IGeneralAuthoringPlanner
{
    private readonly IBuiltInFirmwareSource _firmwareSource =
        firmwareSource ?? throw new ArgumentNullException(nameof(firmwareSource));
    private readonly ICanonicalCapabilityQuery _catalog =
        catalog ?? throw new ArgumentNullException(nameof(catalog));
    private readonly IStandardMergeCompilationPort _compiler =
        compiler ?? throw new ArgumentNullException(nameof(compiler));
    private readonly ICompositionCapabilityExperience _projection =
        projection ?? throw new ArgumentNullException(nameof(projection));

    public GeneralAuthoringAdmissionResult GetGeneralMergeAdmission(
        string icId,
        GeneralMergeDraftState draft)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(icId);
        ArgumentNullException.ThrowIfNull(draft);
        string parentId = _firmwareSource is IcBuiltInFirmwareSource ic
            ? ic.ReadGeneralMergeParent(icId) is BuiltInFirmwareSourceResult<SavedRuleV2GeneralMergeAdmissionContext>.Available parent
                ? parent.Value.ParentBinding.ProfileId : $"{icId}:{ExperienceIds.GeneralMerge}-unavailable"
            : BuiltInV2RegistrationRegistry.GeneralMergeByIc.TryGetValue(
                icId,
                out GeneralMergeV2CandidateRegistration? registration)
            ? registration.ProfileId
            : $"{icId}:{ExperienceIds.GeneralMerge}-unavailable";
        return GeneralAuthoringAdmissionUseCase.Resolve(
            draft.Mappings,
            draft.OutputInitializer.Capacity,
            GeneralAuthoringAdmissionUseCase.CreateTrustedParentPolicy(
                parentId,
                draft.Mappings));
    }

    public GeneralMergeOutputInitializer GetGeneralMergeDefaultOutputInitializer(
        string icId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(icId);
        _ = _projection.FindStandardMergeProfileSummary(icId) ??
            throw new InvalidOperationException(
                $"No compiled V2 Standard Merge profile is registered for '{icId}'.");
        bool hasDefaultCapacity =
            TryGetGeneralMergeDefaultCapacity(
                icId,
                out long capacity,
                out IReadOnlyList<CompositionIssue> capacityIssues);
        return hasDefaultCapacity
            ? new GeneralMergeOutputInitializer(capacity)
            : capacityIssues.Count != 0
            ? throw new InvalidOperationException(FormatIssues(capacityIssues))
            : _compiler.TryCompileStandardMerge(
                icId,
                dpInputLength: null,
                out CompiledComposition? composition,
                out IReadOnlyList<CompositionIssue> issues)
            ? new GeneralMergeOutputInitializer(
                composition.Plan.OutputInitialization.Capacity)
            : throw new InvalidOperationException(FormatIssues(issues));
    }

    public GeneralMergeAuthoringPlanResult PlanGeneralMerge(
        string icId,
        GeneralMergeDraftState draft,
        IReadOnlyDictionary<string, long> observedFileLengths,
        ResolvedCapability? retainedCapability)
    {
        GeneralMergeV2CandidateRegistration? registration = null;
        return _firmwareSource is not IcBuiltInFirmwareSource &&
            !BuiltInV2RegistrationRegistry.GeneralMergeByIc.TryGetValue(icId, out registration)
            ? new GeneralMergeAuthoringPlanResult(null, null, [GeneralMergeMemberNotAdmitted(icId)])
            : PlanGeneralMergeDraft(
                _catalog,
                icId,
                registration,
                draft,
                observedFileLengths,
                retainedCapability,
                _firmwareSource);
    }

    private static string FormatIssues(IEnumerable<CompositionIssue> issues)
    {
        return string.Join(
            Environment.NewLine,
            issues.Select(static issue => $"{issue.Code}: {issue.Message}"));
    }
}
