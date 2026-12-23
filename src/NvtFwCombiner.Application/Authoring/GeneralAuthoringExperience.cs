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

    public GeneralMergeOutputInitializer GetDefaultOutputInitializer(string icId)
    {
        return _planner.GetGeneralMergeDefaultOutputInitializer(icId);
    }

    public string GetDefaultOutputFillByte(string icId)
    {
        return AuthoringByteRangeCodec.FormatHex(GetDefaultOutputInitializer(icId).FillByte, 2);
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
        GeneralMergePreparationClaim claim = session.BeginGeneralMergePreparation();
        return await PrepareAndAcceptMergeAsync(session, claim, icId, draft, cancellationToken, progress)
            .ConfigureAwait(false);
    }

    private static CapabilityActionReadinessSnapshot ResolveGeneralMergeReadiness(
        GeneralMergeAuthoringPlan plan,
        AuthoringRevision revision)
    {
        var admission =
            CapabilityAdmissionSnapshot.FromResolvedCapability(
                plan.Capability,
                revision);
        var runtime = new RuntimeDependencyReadinessSnapshot(
            admission.RouteId,
            admission.CapabilityFingerprint,
            admission.CompilationFingerprint,
            admission.ResolutionToken,
            admission.AuthoringRevision,
            generation: 1,
            DateTimeOffset.UnixEpoch,
            []);
        return CapabilityActionReadinessResolver.Resolve(
            admission,
            plan.MappingDraft.Rows.Select(static row =>
                new CapabilityChildReadiness(
                    row.MappingId,
                    ResolvedChildReadiness.Ready)),
            runtime,
            currentRuntimeDependencyGeneration: 1);
    }
}
