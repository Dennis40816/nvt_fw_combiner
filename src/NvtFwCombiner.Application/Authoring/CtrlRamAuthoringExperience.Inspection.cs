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
        if (acceptedSession.CurrentInputCapability is not { } capability)
        {
            return null;
        }
        if (!StringComparer.Ordinal.Equals(
                acceptedSession.WorkflowId,
                ExperienceIds.CtrlRamReplace) ||
            !IsAcceptedSelection(acceptedSession, capability, icId, number, slotPaths))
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

    public FirmwareInspectionStatusBatch InspectInputSlots(
        string icId,
        IReadOnlyList<FirmwareInspectionSnapshotInput> inputs,
        Func<string, byte[]?> readFirmwareImage)
    {
        FirmwareInspectionSnapshotInput[] selected =
        [
            .. inputs.Where(static input => input.CtrlRamReplaceAddressSpaceId is not null),
        ];
        if (selected.Length == 0)
        {
            return FirmwareInspectionStatusBatch.Empty;
        }

        FirmwareInspectionSnapshotInput? reference = selected.SingleOrDefault(static input =>
            StringComparer.Ordinal.Equals(
                input.CtrlRamReplaceAddressSpaceId,
                CompositionAddressSpaceIds.ReferenceBase));
        string? number = reference?.CtrlRamRequest?.NumberToken;
        if (reference is null || number is null)
        {
            return FirmwareInspectionStatusBatch.Empty;
        }

        Dictionary<string, string> slotPaths = selected.ToDictionary(
            input => StringComparer.Ordinal.Equals(
                input.CtrlRamReplaceAddressSpaceId,
                CompositionAddressSpaceIds.ReferenceBase)
                    ? CompositionSlotIds.ReplaceBase
                    : input.CtrlRamReplaceAddressSpaceId!,
            static input => input.Path,
            StringComparer.Ordinal);
        var selectedInputBytes = selected
            .Select(input => (
                SlotId: StringComparer.Ordinal.Equals(
                        input.CtrlRamReplaceAddressSpaceId,
                        CompositionAddressSpaceIds.ReferenceBase)
                    ? CompositionSlotIds.ReplaceBase
                    : input.CtrlRamReplaceAddressSpaceId!,
                Bytes: readFirmwareImage(input.Path)))
            .Where(static input => input.Bytes is not null)
            .ToDictionary(
                static input => input.SlotId,
                static input => input.Bytes!,
                StringComparer.Ordinal);
        ResolvedCapability? capability = selected[0].ExactCapability;
        if (selected.Any(input => !ReferenceEquals(input.ExactCapability, capability)))
        {
            throw new InvalidOperationException("CtrlRAM inspection leases disagree on the exact compilation.");
        }
        if (capability?.CompiledComposition.Eligibility == CompiledCompositionEligibility.InputInspectionOnly)
        {
            capability = null;
        }
        CtrlRamBaseInspection? baseInspection = selectedInputBytes.TryGetValue(CompositionSlotIds.ReplaceBase, out byte[]? referenceBytes)
            ? _artifactClassification.ResolveCtrlRamBase(icId, capability, referenceBytes, reference.CtrlRamRequest!.Draft, _adapter)
            : null;
        if (baseInspection?.Issues.Any(static issue => issue.Severity == CompositionIssueSeverity.Error) == true)
        {
            return FirmwareInspectionStatusBatch.Empty with { Issues = baseInspection.Issues, CtrlRamBaseInspection = baseInspection };
        }
        CtrlRamAuthoringDraftState? draft = baseInspection?.EffectiveDraft ?? reference.CtrlRamRequest!.Draft;
        if (baseInspection is { Kind: CtrlRamBaseKind.StandardTp or CtrlRamBaseKind.StandardFlash })
        {
            draft = baseInspection.EffectiveDraft;
        }
        if (capability is not null &&
            (capability.CompiledComposition.V2Details.Provenance.Context is IPhysicalCompilationContext { BankReference: not null }) != (draft is AbCtrlRamDraftState))
        {
            capability = null;
        }
        if (capability is null)
        {
            CtrlRamAuthoringCompilation compilation = _adapter.Resolve(
                icId,
                number,
                slotPaths,
                draft,
                selectedInputBytes);
            if (compilation.Capability is null && baseInspection is not null &&
                slotPaths.Keys.Any(slotId => !selectedInputBytes.ContainsKey(slotId)))
            {
                CtrlRamAuthoringCompilation inspection = _adapter.ResolveForInspection(
                    icId, number, slotPaths, draft, selectedInputBytes);
                compilation = inspection.Capability is not null ? inspection : compilation;
            }
            capability = compilation.Capability;
            if (capability is null)
            {
                CompositionIssue[] remainingIssues =
                [
                    .. compilation.Issues.Where(issue => selected.Length > 1 ||
                        issue.Code != CompositionPlanningIssueCodes.ReplaceCtrlRamNoRegionInput),
                ];
                bool baseOnlyDiscovery = selected.Length == 1 &&
                    selectedInputBytes.ContainsKey(CompositionSlotIds.ReplaceBase) &&
                    compilation.Issues.Count == 1 &&
                    compilation.Issues[0].Code ==
                        CompositionPlanningIssueCodes.ReplaceCtrlRamNoRegionInput;
                return FirmwareInspectionStatusBatch.Empty with
                {
                    Issues = remainingIssues,
                    Findings = compilation.Findings,
                    CtrlRamBaseInspection = baseInspection,
                    CtrlRamBaseDiscovery = baseOnlyDiscovery
                        ? new CtrlRamBaseDiscoveryResult(
                            reference.InspectionId,
                            CtrlRamBaseDiscoveryReadiness.Inspected)
                        : null,
                };
            }
        }

        var revision = new AuthoringRevision(
            selected.Select(static input => input.AuthoringRevision).Distinct().Single());
        Dictionary<string, ReadOnlyMemory<byte>?> sources = selected.ToDictionary(
            static input => input.CtrlRamReplaceAddressSpaceId!,
            input => selectedInputBytes.GetValueOrDefault(StringComparer.Ordinal.Equals(
                    input.CtrlRamReplaceAddressSpaceId,
                    CompositionAddressSpaceIds.ReferenceBase)
                ? CompositionSlotIds.ReplaceBase
                : input.CtrlRamReplaceAddressSpaceId!) is { } image
                ? image
                : (ReadOnlyMemory<byte>?)null,
            StringComparer.Ordinal);
        IReadOnlyDictionary<string, AuthoringInputSlotStatus> statuses =
            AuthoringInputSlotInspectionService.InspectBatch(
                capability!,
                revision,
                sources,
                selected.ToDictionary(
                    static input => input.CtrlRamReplaceAddressSpaceId!,
                    static input => input.Path,
                    StringComparer.Ordinal), selectedSlotIds: null, pair: null, baseInspection);
        return new FirmwareInspectionStatusBatch(
            AuthoringCapabilityCatalogSnapshot.FromResolvedCapability(capability!),
            selected.ToDictionary(
                static input => input.InspectionId,
                input => input.CtrlRamReplaceAddressSpaceId == CompositionAddressSpaceIds.ReferenceBase &&
                    baseInspection is not null && baseInspection.ResolutionToken == capability!.ResolutionToken &&
                    statuses[input.CtrlRamReplaceAddressSpaceId!].Inspection is not null
                    ? RetainCtrlRamTpSvn(statuses[input.CtrlRamReplaceAddressSpaceId!], baseInspection)
                    : statuses[input.CtrlRamReplaceAddressSpaceId!],
                StringComparer.Ordinal),
            [])
        {
            CtrlRamBaseInspection = baseInspection,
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

    /// <summary>
    /// A request equal to the accepted one needs no compilation. Every other request is decided by compiling it, as
    /// before: a derived topology keeps its selector token, not the typed Number, and a reloaded catalog may differ.
    /// </summary>
    private bool IsAcceptedSelection(
        ActiveSessionSnapshot session,
        ResolvedCapability capability,
        string icId,
        string number,
        IReadOnlyDictionary<string, string> slotPaths)
    {
        return IsSameRequest(session, capability, icId, number, slotPaths) ||
            (_adapter.IsAcceptedCapability(icId, number, slotPaths, session.DraftState as CtrlRamAuthoringDraftState,
                    GetAcceptedInputBytes(session), capability, out IReadOnlyDictionary<string, string> compiledPaths, out _) &&
                HasExpectedPaths(session, compiledPaths));
    }

    private bool IsSameRequest(
        ActiveSessionSnapshot session,
        ResolvedCapability capability,
        string icId,
        string number,
        IReadOnlyDictionary<string, string> slotPaths)
    {
        if (!capability.ExecutionAdmitted ||
            !_artifactClassification.IsCurrent(capability.ResolutionToken) ||
            !StringComparer.Ordinal.Equals(capability.Identity.IcId, IcIdentifier.Normalize(icId)) ||
            capability.CtrlRamExecutionPlan?.IcNumberSelection.Parts is not [var acceptedNumber] ||
            !StringComparer.OrdinalIgnoreCase.Equals(acceptedNumber, number))
        {
            return false;
        }

        var expected = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach ((string slotId, string path) in slotPaths.Where(static pair => !string.IsNullOrWhiteSpace(pair.Value)))
        {
            if (StringComparer.Ordinal.Equals(slotId, CompositionSlotIds.ReplaceBase))
            {
                expected.Add(CompositionAddressSpaceIds.ReferenceBase, Path.GetFullPath(path));
            }
            else if (slotId.StartsWith(CompositionAddressSpaceIds.DynamicCtrlRamReplacementPrefix, StringComparison.Ordinal))
            {
                expected.Add(slotId, path);
            }
        }

        return HasExpectedPaths(session, expected);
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

    private static Dictionary<string, byte[]> GetAcceptedInputBytes(
        ActiveSessionSnapshot session)
    {
        return session.InputSlotStatuses.ToDictionary(
            static status => status.AddressSpaceId == CompositionAddressSpaceIds.ReferenceBase
                ? CompositionSlotIds.ReplaceBase
                : status.AddressSpaceId,
            static status => status.AcceptedByteArray!,
            StringComparer.Ordinal);
    }
}
