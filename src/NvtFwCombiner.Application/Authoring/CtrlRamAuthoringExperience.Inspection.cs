using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Authoring;

internal sealed partial class CtrlRamAuthoringExperience
{
    /// <summary>Refreshes CtrlRAM Preview/Build readiness without creating a run report.</summary>
    public async ValueTask<CapabilityActionReadinessSnapshot?>
        GetActionReadinessAsync(
            string icId,
            string number,
            IReadOnlyDictionary<string, string> slotPaths,
            ActiveSessionSnapshot acceptedSession,
            CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(slotPaths);
        ArgumentNullException.ThrowIfNull(acceptedSession);
        if (CurrentCompilation(acceptedSession, icId) is not { } capability ||
            !MatchesAcceptedSelection(acceptedSession, capability, number, slotPaths))
        {
            return null;
        }

        RuntimeDependencyReadinessLease runtime = _runtimeLeases.AcquireCurrent();
        CapabilityActionReadinessSnapshot readiness =
            await CapabilityActionReadinessResolver.RefreshAndResolveAsync(
            CapabilityAdmissionSnapshot.FromResolvedCapability(
                capability,
                acceptedSession.AuthoringRevision),
            acceptedSession.InputSlotStatuses.Select(static status =>
                new CapabilityChildReadiness(
                    status.SlotId,
                    ResolvedChildReadiness.Ready)),
            RuntimeDependencyReadinessRequest.FromResolvedCapability(
                capability,
                acceptedSession.AuthoringRevision),
            runtime.ReadinessProvider,
            runtime.Generation,
            runtime.GenerationIsCurrent,
            cancellationToken).ConfigureAwait(false);
        return CapabilityActionReadinessResolver.RequireRuntimeDependenciesForPreview(
            readiness);
    }

    /// <inheritdoc />
    public FirmwareInspectionStatusBatch InspectInputSlots(
        string icId,
        IReadOnlyList<FirmwareInspectionSnapshotInput> inputs,
        Func<string, byte[]?> readFirmwareImage)
    {
        FirmwareInspectionSnapshotInput[] selected = [.. inputs.Where(static input => input.AddressSpaceId is not null)];
        FirmwareInspectionSnapshotInput? reference = selected.SingleOrDefault(static input =>
            input.AddressSpaceId == CompositionAddressSpaceIds.ReferenceBase);
        if (reference?.CtrlRamRequest is not { } request)
        {
            return FirmwareInspectionStatusBatch.Empty;
        }
        if (selected.Any(input => !ReferenceEquals(input.ExactCapability, reference.ExactCapability)))
        {
            throw new InvalidOperationException("CtrlRAM inspection leases disagree on the exact compilation.");
        }

        var paths = new Dictionary<string, string>(StringComparer.Ordinal);
        var images = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (FirmwareInspectionSnapshotInput input in selected)
        {
            string id = InputId(input.AddressSpaceId!);
            paths.Add(id, input.Path);
            if (readFirmwareImage(input.Path) is { } image)
            {
                images.Add(id, image);
            }
        }
        var revision = new AuthoringRevision(selected.Select(static input => input.AuthoringRevision).Distinct().Single());
        FirmwareInspectionStatusBatch batch = PrepareBatch(icId, request.NumberToken, paths, images, request.Draft,
            revision, reference, previous: null);
        return batch.Catalog is null ? batch : batch with
        {
            Statuses = selected.ToDictionary(static input => input.InspectionId,
                input => batch.Statuses[input.AddressSpaceId!], StringComparer.Ordinal),
        };
    }

    private static FirmwareInspectionStatusBatch RefusedBatch(CtrlRamAuthoringCompilation compilation,
        CtrlRamBaseInspection? reference, FirmwareInspectionSnapshotInput? inspection, int count)
    {
        bool baseOnly = inspection is not null && count == 1;
        return FirmwareInspectionStatusBatch.Empty with
        {
            Issues = baseOnly
                ? [.. compilation.Issues.Where(static issue => issue.Code != CompositionPlanningIssueCodes.ReplaceCtrlRamNoRegionInput)]
                : compilation.Issues,
            Findings = compilation.Findings,
            CtrlRamBaseInspection = reference,
            CtrlRamBaseDiscovery = baseOnly && reference is not null &&
                compilation.Issues is [{ Code: CompositionPlanningIssueCodes.ReplaceCtrlRamNoRegionInput }]
                    ? new CtrlRamBaseDiscoveryResult(inspection!.InspectionId, CtrlRamBaseDiscoveryReadiness.Inspected)
                    : null,
        };
    }

    private static FirmwareInspectionStatusBatch Inspect(
        ResolvedCapability capability, AuthoringRevision revision, IReadOnlyDictionary<string, string> slotPaths,
        IReadOnlyDictionary<string, byte[]> inputBytes, CtrlRamBaseInspection? reference, bool retainTpSvn)
    {
        var sources = new Dictionary<string, ReadOnlyMemory<byte>?>(StringComparer.Ordinal);
        var paths = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (CompiledInputSpaceBinding binding in capability.CompiledComposition.V2Details.InputContract.SpaceBindings)
        {
            string id = InputId(binding.AddressSpaceId);
            paths.Add(binding.AddressSpaceId, slotPaths[id]);
            sources.Add(binding.AddressSpaceId, inputBytes.TryGetValue(id, out byte[]? image)
                ? image : (ReadOnlyMemory<byte>?)null);
        }
        IReadOnlyDictionary<string, AuthoringInputSlotStatus> statuses = AuthoringInputSlotInspectionService.InspectBatch(
            capability, revision, sources, paths, selectedSlotIds: null, pair: null, space => reference?.FooterFor(space));
        return new FirmwareInspectionStatusBatch(
            AuthoringCapabilityCatalogSnapshot.FromResolvedCapability(capability),
            statuses.ToDictionary(static pair => pair.Key, pair =>
                retainTpSvn && pair.Key == CompositionAddressSpaceIds.ReferenceBase &&
                reference is not null && reference.ResolutionToken == capability.ResolutionToken && pair.Value.Inspection is not null
                    ? RetainCtrlRamTpSvn(pair.Value, reference) : pair.Value, StringComparer.Ordinal),
            [])
        {
            CtrlRamBaseInspection = reference,
        };
    }

    internal static AuthoringInputSlotStatus RetainCtrlRamTpSvn(
        AuthoringInputSlotStatus referenceStatus, CtrlRamBaseInspection inspection)
    {
        bool matches = referenceStatus.WorkflowId == ExperienceIds.CtrlRamReplace &&
            referenceStatus.AddressSpaceId == CompositionAddressSpaceIds.ReferenceBase &&
            referenceStatus.IsTerminal && referenceStatus.CompilationFingerprint is not null &&
            referenceStatus.FileStamp == inspection.ReferenceStamp &&
            referenceStatus.ResolutionToken == inspection.ResolutionToken;
        return matches
            ? referenceStatus.WithTpSvnObservations(inspection.StandardTpSvn is { } standard
                ? [new AuthoringTpSvnObservation(null, standard)]
                : inspection.Banks.Where(static bank => bank.TpSvn is not null)
                    .Select(static bank => new AuthoringTpSvnObservation(bank.BankId, bank.TpSvn!)))
            : throw new ArgumentException("TP SVN classification must match the exact Reference inspection capture and publication.", nameof(inspection));
    }

    private static bool HasExpectedPaths(
        ActiveSessionSnapshot session,
        IReadOnlyDictionary<string, string> expectedPaths)
    {
        return session.Slots.Count == expectedPaths.Count &&
            session.Slots.All(slot => slot.SelectedPath is { } path &&
                expectedPaths.TryGetValue(slot.DefinitionId, out string? expected) &&
                StringComparer.Ordinal.Equals(path, expected));
    }

    private static string InputId(string addressSpaceId)
    {
        return addressSpaceId == CompositionAddressSpaceIds.ReferenceBase ? CompositionSlotIds.ReplaceBase : addressSpaceId;
    }
}
