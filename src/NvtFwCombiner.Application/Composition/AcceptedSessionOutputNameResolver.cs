using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Resolves compiled output naming from one exact immutable authoring publication.</summary>
public static class AcceptedSessionOutputNameResolver
{
    /// <summary>
    /// Resolves the profile-owned name and optional deliveries without reopening
    /// paths, decoding metadata again, executing composition, or running processors.
    /// </summary>
    public static CompositionOutputPreparation Resolve(
        ActiveSessionSnapshot session,
        ResolvedCapability currentCapability,
        DateTimeOffset resolvedAtUtc,
        TopologySelection? abMergeTopologySelection = null,
        CtrlRamFirmwareVersionDraftState? ctrlRamVersionEdit = null,
        DateTimeOffset? runDateLocal = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(currentCapability);
        CompiledComposition composition = currentCapability.CompiledComposition;
        if (composition.Eligibility == CompiledCompositionEligibility.InputInspectionOnly)
        {
            throw new InvalidOperationException("Input inspection compilations cannot authorize output naming.");
        }
        CompiledOutputNameRendererKind renderer = composition.V2Details
            .OutputNamingRequirement.RendererKind;
        if (!ReferenceEquals(session.ExactCapability, currentCapability) ||
            session.ResolutionToken != currentCapability.ResolutionToken ||
            session.CompilationFingerprint != composition.CompilationFingerprint)
        {
            throw new InvalidOperationException(
                "Output naming requires the current exact accepted capability publication.");
        }

        if (ctrlRamVersionEdit is not null &&
            (!StringComparer.Ordinal.Equals(session.WorkflowId, ExperienceIds.CtrlRamReplace) ||
             session.DraftState is not CtrlRamFirmwareVersionDraftState acceptedEdit ||
             !acceptedEdit.HasSameValue(ctrlRamVersionEdit)))
        {
            throw new InvalidOperationException(
                "CtrlRAM output naming requires the exact compiled firmware-version draft.");
        }

        Dictionary<string, byte[]> inputBytes = new(StringComparer.Ordinal);
        List<InputArtifactSummary> summaries = [];
        AcceptedOutputNamingPublication? naming = AcceptedOutputNamingInspection.TryAcceptForCompiledRenderer(session);
        if (renderer != CompiledOutputNameRendererKind.Static)
        {
            if (naming is null && session.GetAcceptedCapability(AuthoringDerivedResultKind.Inspection) is null)
            {
                throw new InvalidOperationException("Output naming requires one current complete input inspection.");
            }

            CompositionRunRequest.ValidateAbMergeTopologySelection(composition, abMergeTopologySelection);
            Dictionary<string, AuthoringInputSlotStatus> statuses = session.InputSlotStatuses
                .ToDictionary(static status => status.AddressSpaceId, StringComparer.Ordinal);
            foreach (string addressSpaceId in composition.Plan.RequiredInputAddressSpaceIds.Order(StringComparer.Ordinal))
            {
                if (!statuses.TryGetValue(addressSpaceId, out AuthoringInputSlotStatus? status) ||
                    !status.IsTerminal || status.AcceptedByteArray is not { } bytes || status.FileStamp is not { } stamp)
                {
                    throw new InvalidOperationException(
                        $"Output naming input '{addressSpaceId}' has no current immutable accepted bytes.");
                }

                if (renderer == CompiledOutputNameRendererKind.AbCodeV1)
                {
                    inputBytes.Add(addressSpaceId, bytes);
                }
                summaries.Add(new InputArtifactSummary(addressSpaceId, status.SlotId, bytes.LongLength, stamp.Sha256,
                    executionSnapshot: status.Inspection?.ExecutionSnapshot)
                {
                    ObservedVersions = status.Observation.Versions,
                });
            }
        }

        OutputNameResolution resolution = CompiledOutputNameResolver.Resolve(
            composition, composition.V2Details.OutputNamingRequirement.FileNameTemplate, false,
            naming?.Inspection, naming?.Admission, inputBytes, summaries, resolvedAtUtc, ctrlRamVersionEdit, runDateLocal);
        CompositionOutputNamePreview preview = new(resolution, [], []);
        return !preview.CanUseAutomaticName
            ? throw new InvalidOperationException(string.Join(
                Environment.NewLine,
                preview.Issues.Select(static issue => $"{issue.Code}: {issue.Message}")))
            : new CompositionOutputPreparation(
                preview,
                [
                    .. composition.V2Details.AdditionalDeliveries.Select(delivery =>
                        CompositionAdditionalDeliveryPlanner.TryCreate(
                            composition,
                            preview.OutputNaming,
                            delivery.Kind) ?? throw new InvalidOperationException(
                            $"Compiled additional delivery '{delivery.Kind}' could not be prepared.")),
                ]);
    }
}
