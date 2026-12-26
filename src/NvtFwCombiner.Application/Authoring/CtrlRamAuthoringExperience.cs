using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Authoring;

internal sealed partial class CtrlRamAuthoringExperience :
    ICtrlRamAuthoring,
    ICompiledInputSlotInspector<FirmwareInspectionStatusBatch>
{
    private readonly ICtrlRamAuthoringAdapter _adapter;
    private readonly IRuntimeDependencyReadinessLeaseProvider _runtimeLeases;
    private readonly FirmwareArtifactClassificationResolver _artifactClassification;

    internal CtrlRamAuthoringExperience(
        ICtrlRamAuthoringAdapter adapter,
        IRuntimeDependencyReadinessLeaseProvider runtimeLeases,
        FirmwareArtifactClassificationResolver artifactClassification)
    {
        _adapter = adapter ?? throw new ArgumentNullException(nameof(adapter));
        _runtimeLeases = runtimeLeases ?? throw new ArgumentNullException(nameof(runtimeLeases));
        _artifactClassification = artifactClassification ?? throw new ArgumentNullException(nameof(artifactClassification));
    }

    /// <inheritdoc />
    public bool IsCurrentBaseInspection(CtrlRamBaseInspection inspection)
    {
        ArgumentNullException.ThrowIfNull(inspection);
        return _artifactClassification.IsCurrent(inspection);
    }

    /// <inheritdoc />
    public CapabilityWorkflowReadiness GetAbReferenceReadiness(string icId, string number)
    {
        return CapabilityWorkflowReadinessProjector.Project(_adapter.ResolveAbReferenceRoute(icId, number));
    }

    /// <summary>Gets the declared CtrlRAM regions and input slots before a base is accepted.</summary>
    public CtrlRamInspectionDisplay GetDiscoveryDisplay(
        string icId,
        string number)
    {
        return _adapter.GetDiscoveryDisplay(icId, number);
    }

    /// <inheritdoc />
    public CtrlRamInspectionDisplay GetDiscoveryDisplayFromAcceptedBase(
        string icId,
        string number,
        ReadOnlyMemory<byte> acceptedBaseBytes)
    {
        return _adapter.GetDiscoveryDisplayFromAcceptedBase(
            icId,
            number,
            acceptedBaseBytes);
    }

    /// <inheritdoc />
    public CompiledInputVersionObservation? ProjectFirmwareVersionConfirmationLease(ActiveSessionSnapshot session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return session.WorkflowId == ExperienceIds.CtrlRamReplace && session.HasCurrentInputInspection
                ? session.InputSlotStatuses.SingleOrDefault(static status => status.AddressSpaceId == CompositionAddressSpaceIds.ReferenceBase)?
                    .Observation.Versions.SingleOrDefault(static version =>
                        version.Kind == CompiledInputVersionKind.TpReferenceFirmwareConfig)
                : null;
    }

    /// <inheritdoc />
    public bool IsFirmwareVersionConfirmationLeaseCurrent(ActiveSessionSnapshot current, ActiveSessionSnapshot lease)
    {
        return ReferenceEquals(current, lease);
    }

    /// <summary>Atomically prepares one exact CtrlRAM Replace session from host-read immutable inputs.</summary>
    public CtrlRamAuthoringSessionPreparation PrepareSession(
        AuthoringSessionState session,
        string icId,
        string number,
        IReadOnlyDictionary<string, string> slotPaths,
        IReadOnlyDictionary<string, byte[]> inputBytes,
        CtrlRamAuthoringDraftState? firmwareVersionEdit = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(slotPaths);
        ArgumentNullException.ThrowIfNull(inputBytes);
        return PrepareAndAdopt(session, icId, number, slotPaths, inputBytes, firmwareVersionEdit, previous: null);
    }

    /// <inheritdoc />
    public AuthoringSessionTransitionResult AdoptInspectedBatch(
        AuthoringSessionState session,
        AuthoringCapabilityCatalogSnapshot catalog,
        IReadOnlyCollection<AuthoringInputSlotStatus> statuses,
        CtrlRamBaseInspection? baseInspection = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        return baseInspection is not null && !_artifactClassification.IsCurrent(baseInspection)
            ? new(session.CurrentSnapshot, new(AuthoringSessionIssueCodes.StaleInspection, "The Reference classification publication is no longer current."))
            : session.TryAdoptExactSlotFileInspectionBatch(catalog, statuses, baseInspection);
    }

    private CtrlRamAuthoringSessionPreparation PrepareAndAdopt(
        AuthoringSessionState session,
        string icId,
        string number,
        IReadOnlyDictionary<string, string> slotPaths,
        IReadOnlyDictionary<string, byte[]> inputBytes,
        CtrlRamAuthoringDraftState? draft,
        ActiveSessionSnapshot? previous)
    {
        FirmwareInspectionStatusBatch batch = PrepareBatch(icId, number, slotPaths, inputBytes, draft,
            previous?.AuthoringRevision ?? session.CurrentAuthoringRevision, inspection: null, previous);
        if (batch.Catalog is not { } catalog)
        {
            return new(null, batch.Issues);
        }

        AuthoringInputSlotStatus[] statuses = [.. batch.Statuses.Values];
        AuthoringSessionTransitionResult completed = previous is null
            ? session.TryAdoptExactSlotFileInspectionBatch(catalog, statuses)
            : session.TryAdoptExactSlotFileInspectionBatch(previous, catalog, statuses);
        CompositionIssue[] issues =
        [
            .. statuses.Where(static status => status.BlocksBuild)
                .Select(static status => status.Inspection?.AdmissionIssue ?? new CompositionIssue(
                    status.InspectionIssueCode ?? InputSelectionReadinessIssueCodes.SelectionNotApplicable,
                    "The selected CtrlRAM input failed its compiled artifact inspection.",
                    status.SlotId)),
        ];
        return issues.Length != 0
            ? new(null, issues)
            : completed.Issue is { } issue
                ? new(null, [new CompositionIssue(issue.Code, issue.Message, issue.Subject)])
                : new(completed.Snapshot, []);
    }

    private FirmwareInspectionStatusBatch PrepareBatch(
        string icId, string number, IReadOnlyDictionary<string, string> slotPaths,
        IReadOnlyDictionary<string, byte[]> inputBytes, CtrlRamAuthoringDraftState? draft,
        AuthoringRevision revision, FirmwareInspectionSnapshotInput? inspection, ActiveSessionSnapshot? previous)
    {
        ResolvedCapability? retained = inspection?.ExactCapability;
        if (retained?.CompiledComposition.Eligibility == CompiledCompositionEligibility.InputInspectionOnly)
        {
            retained = null;
        }
        CtrlRamBaseInspection? reference = inputBytes.TryGetValue(CompositionSlotIds.ReplaceBase, out byte[]? bytes)
            ? _artifactClassification.ResolveCtrlRamBase(icId, retained ?? previous?.ExactCapability, bytes, draft, _adapter)
            : null;
        if (reference is not null)
        {
            if (reference.Issues.Any(static issue => issue.Severity == CompositionIssueSeverity.Error))
            {
                return FirmwareInspectionStatusBatch.Empty with { Issues = reference.Issues, CtrlRamBaseInspection = reference };
            }
            draft = reference.EffectiveDraft;
        }

        // A retained lease can still report unreadable or short inputs against its original bindings.
        if (retained?.CtrlRamExecutionPlan is { } plan && plan.RequestedNumber == number &&
            HasSameCtrlRamVersionDraft(plan.Draft, draft) &&
            retained.CompiledComposition.V2Details.InputContract.SpaceBindings.Count == slotPaths.Count &&
            retained.CompiledComposition.V2Details.InputContract.SpaceBindings.All(binding => slotPaths.ContainsKey(InputId(binding.AddressSpaceId))))
        {
            FirmwareInspectionStatusBatch checkedBatch = Inspect(retained, revision, slotPaths, inputBytes, reference, retainTpSvn: true);
            if (!checkedBatch.Statuses[CompositionAddressSpaceIds.ReferenceBase].BlocksBuild &&
                checkedBatch.Statuses.Values.Any(static status => status.BlocksBuild))
            {
                return checkedBatch;
            }
        }

        CtrlRamAuthoringCompilation compilation = _adapter.Resolve(icId, number, slotPaths, draft, inputBytes);
        if (compilation.Capability is null && inspection is not null && reference is not null &&
            slotPaths.Keys.Any(slot => !inputBytes.ContainsKey(slot)))
        {
            CtrlRamAuthoringCompilation fallback = _adapter.ResolveForInspection(icId, number, slotPaths, draft, inputBytes);
            compilation = fallback.Capability is null ? compilation : fallback;
        }
        if (compilation.Capability is not { } capability)
        {
            return RefusedBatch(compilation, reference, inspection, slotPaths.Count);
        }
        if (inspection is null && !capability.ExecutionAdmitted)
        {
            return FirmwareInspectionStatusBatch.Empty with
            {
                Issues = [new(CapabilityActionReadinessIssueCodes.ExecutionNotAdmitted,
                    "CtrlRAM session preparation requires an executable compilation.")],
            };
        }
        if (previous?.ExactCapability is { } accepted)
        {
            if (!HasExpectedPaths(previous, compilation.ExpectedPaths))
            {
                return FirmwareInspectionStatusBatch.Empty with
                {
                    Issues = [new(AuthoringSessionIssueCodes.StaleInspection,
                        "The CtrlRAM inputs no longer match the accepted inspection.")],
                };
            }
            if (accepted.Identity != capability.Identity || accepted.ResolutionToken != capability.ResolutionToken ||
                accepted.CapabilityFingerprint != capability.CapabilityFingerprint)
            {
                return FirmwareInspectionStatusBatch.Empty with
                {
                    Issues = [new(AuthoringSessionIssueCodes.StaleInspection,
                        "The CtrlRAM authoring transition resolved different capability authority.")],
                };
            }
        }
        return inspection is null && reference is not null &&
            (reference.ResolutionToken != capability.ResolutionToken || !_artifactClassification.IsCurrent(reference))
            ? FirmwareInspectionStatusBatch.Empty with
            {
                Issues = [new(AuthoringSessionIssueCodes.StaleInspection, "The catalog changed between Base classification and compilation.")],
            }
            : Inspect(capability, revision, slotPaths, inputBytes, reference, retainTpSvn: previous is null);
    }
}
