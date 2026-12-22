using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Authoring;

internal sealed partial class GeneralAuthoringExperience : IGeneralAuthoring
{
    private readonly IGeneralAuthoringPlanner _planner;
    private readonly GeneralSelectedFileInspectionService _selectedFileInspector;

    internal GeneralAuthoringExperience(
        IGeneralAuthoringPlanner planner,
        ISelectedFileContentInspector contentInspector)
    {
        _planner = planner ?? throw new ArgumentNullException(nameof(planner));
        _selectedFileInspector = new GeneralSelectedFileInspectionService(
            contentInspector,
            GeneralAuthoringTechnicalLimits.Default.MaximumFileBytes);
    }

    public GeneralMergeDraftPreparation PrepareMergeDraft(
        string? outputLength,
        string? outputFillByte,
        IReadOnlyList<AuthoringMappingState> states)
    {
        return GeneralMergeAuthoringUseCase.PrepareDraft(outputLength, outputFillByte, states);
    }

    public GeneralAuthoringAdmissionResult GetMergeAdmission(
        string icId,
        GeneralMergeDraftState draft)
    {
        return _planner.GetGeneralMergeAdmission(icId, draft);
    }

    public string GetDefaultOutputLength(string icId)
    {
        return GeneralMergeAuthoringUseCase.FormatDefaultOutputLength(
            _planner.GetGeneralMergeDefaultOutputInitializer(icId));
    }

    public string GetDefaultOutputFillByte(string icId)
    {
        return GeneralMergeAuthoringUseCase.FormatDefaultOutputFillByte(
            _planner.GetGeneralMergeDefaultOutputInitializer(icId));
    }

    public async ValueTask<GeneralAuthoringSessionPreparation>
        PrepareMergeSessionAsync(
            AuthoringSessionState session,
            string icId,
            GeneralMergeDraftState draft,
            CancellationToken cancellationToken,
            IProgress<AuthoringInspectionProgress>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(session);
        draft = session.OutputFillByte is { } fill
            ? new GeneralMergeDraftState(new GeneralMergeOutputInitializer(draft.OutputInitializer.Capacity, fill), draft.Mappings)
            : draft;
        AuthoringSessionState candidate = session.BeginGeneralMergePreparation();
        ActiveSessionSnapshot? expected = candidate.CurrentSnapshot;
        GeneralAuthoringSessionPreparation prepared = await PrepareMergeCandidateAsync(
                candidate, icId, draft, cancellationToken, progress)
            .ConfigureAwait(false);
        if (!prepared.Succeeded)
        {
            return prepared;
        }

        AuthoringSessionTransitionResult adopted = session.TryAdoptGeneralMergePreparation(candidate, expected);
        return adopted.Succeeded ? prepared : Failed(adopted.Issue!);
    }

    private static CapabilityActionReadinessSnapshot? PublishGeneralMergeReadiness(
        AuthoringSessionState session,
        GeneralMergeAuthoringPlan plan)
    {
        ActiveSessionSnapshot current = session.CurrentSnapshot!;
        var admission =
            CapabilityAdmissionSnapshot.FromResolvedCapability(
                plan.Capability,
                current.AuthoringRevision);
        var runtime = new RuntimeDependencyReadinessSnapshot(
            admission.RouteId,
            admission.CapabilityFingerprint,
            admission.CompilationFingerprint,
            admission.ResolutionToken,
            admission.AuthoringRevision,
            generation: 1,
            DateTimeOffset.UnixEpoch,
            []);
        CapabilityActionReadinessSnapshot readiness =
            CapabilityActionReadinessResolver.Resolve(
                admission,
                plan.MappingDraft.Rows.Select(static row =>
                    new CapabilityChildReadiness(
                        row.MappingId,
                        ResolvedChildReadiness.Ready)),
                runtime,
                currentRuntimeDependencyGeneration: 1);
        AuthoringPublicationLease lease = session.CapturePublicationLease(
            AuthoringDerivedResultKind.Validation,
            plan.Capability.CompiledComposition.CompilationFingerprint);
        return session.TryPublish(
            lease,
            new AuthoringDerivedPublication(
                AuthoringDerivedResultKind.Validation,
                $"{ExperienceIds.GeneralMerge}-readiness:{current.AuthoringRevision.Value}",
                plan.Capability.CompiledComposition.CompilationFingerprint)).Succeeded
                    ? readiness
                    : null;
    }
}
