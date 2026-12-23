using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Configuration;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Authoring;

internal sealed partial class AbMergeAuthoringExperience
{
    private static CapabilityActionBlocker ProjectFormatBlocker(CompositionIssue issue, string routeId)
    {
        return issue.Code == "AB_FORMAT_CONFIGURATION_INVALID"
            ? new(issue.Code, CapabilityReadinessDimension.Configuration, "event-buffer-format", issue.Message,
                CapabilityReadinessNextAction.ReviewConfiguration)
            : new(issue.Code, CapabilityReadinessDimension.Input, routeId, issue.Message,
                CapabilityReadinessNextAction.CorrectInput);
    }

    // A null selection with no issues is permitted only for an explicitly policy-absent family.
    internal ValueTask<(AbMergeFormatSelection? Selection, IReadOnlyList<CompositionIssue> Issues)> AssessAcceptedFormatAsync(
        ActiveSessionSnapshot session, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        return AssessAcceptedFormatAsync(session, AcceptedAbCapability(session), cancellationToken);
    }

    private static ResolvedCapability? AcceptedAbCapability(ActiveSessionSnapshot session)
    {
        return session.WorkflowId == ExperienceIds.AbMerge ? session.CurrentInputCapability : null;
    }

    internal async ValueTask<(AbMergeFormatSelection? Selection, IReadOnlyList<CompositionIssue> Issues)> AssessAcceptedFormatAsync(
        ActiveSessionSnapshot session, ResolvedCapability? accepted, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (accepted is null ||
            _catalog.ResolveCurrentCompilation(accepted.CompiledComposition, accepted) is null)
        {
            return (null, [new CompositionIssue("AB_FORMAT_SESSION_STALE", "Inspect the current AB inputs before continuing.")]);
        }

        CapabilityRouteResolutionResult currentRoute = _catalog.ResolveDynamicRoute(accepted.Identity.RouteId);
        if (currentRoute.Route is null)
        {
            return (null, [new CompositionIssue("AB_FORMAT_SESSION_STALE", "The accepted AB route is no longer published.")]);
        }
        if (!_compiler.TryGetAbAuthoringDefinition(currentRoute.Route,
            out CanonicalAbAuthoringDefinition? definition, out IReadOnlyList<CompositionIssue> issues))
        {
            return (null, issues);
        }
        TopologySelection? topology = CapabilityPublicationCoherence.GetAcceptedAbMergeTopologySelection(accepted);
        if (definition.Family.AbFormatPolicy is null)
        {
            return (null, []);
        }

        // Settings can change across awaits. The primary fields and counts belong to the accepted TP pair.
        AbMergeFormatSelection? format = session.InputSlotStatuses.FirstOrDefault(static status =>
            status.AddressSpaceId == CompositionAddressSpaceIds.TpAInput)?.Inspection?.AcceptedPair?.Format;
        EventBufferFormatConfigurationState? state = await LoadFormatConfigurationAsync(definition, cancellationToken).ConfigureAwait(false);
        if (_catalog.GetCurrentSnapshot().ResolutionToken != accepted.ResolutionToken)
        {
            return (null, StaleAbPublication(currentRoute.Route, definition).Issues);
        }
        if (format is null || !ReferenceEquals(format, session.InputSlotStatuses.FirstOrDefault(static status =>
            status.AddressSpaceId == CompositionAddressSpaceIds.TpBInput)?.Inspection?.AcceptedPair?.Format))
        {
            // A session assembled from independent slot inspections has no shared format decision yet.
            FormatResolution first = ResolveCapturedFormat(currentRoute.Route, definition, topology,
                CaptureAcceptedAbInputs(session), GetAcceptedAbDpMode(accepted, definition), state, accepted.CompiledComposition.Plan.OutputInitialization.FillByte);
            if (first.Capability is null || CompiledAuthoringWorkflowService.IsEquivalentExactCapability(accepted, first.Capability))
            {
                return (first.Capability is null ? null : first.Format, first.Issues);
            }
        }
        else
        {
            AbMergeFormatAdmissionResult refreshed = AbMergeFormatAdmission.Reassess(
                definition.Family, accepted.Identity.IcId, state, topology, format);
            if (refreshed.Selection is null || refreshed.Selection.MapId == format.MapId)
            {
                return (refreshed.Selection, refreshed.Issues);
            }
        }
        return (null, [new CompositionIssue("AB_FORMAT_CHANGED",
            "Event Buffer Format rules changed the output layout. Reapply the selected inputs before continuing.")]);
    }

    private static AbMergeDpMode GetAcceptedAbDpMode(ResolvedCapability accepted, CanonicalAbAuthoringDefinition definition)
    {
        return GetDeclaredAbDpMode(accepted.CompiledComposition.V2Details.InputContract.Slots.Select(static slot => slot.SlotId), definition);
    }

    private static AbMergeDpMode GetDeclaredAbDpMode(IEnumerable<string> slotIds, CanonicalAbAuthoringDefinition definition)
    {
        return slotIds.Any(slotId => definition.InputBindings.Any(binding =>
            binding.SlotId == slotId && binding.AddressSpaceId == CompositionAddressSpaceIds.DpAbInput))
            ? AbMergeDpMode.Normal : AbMergeDpMode.Dummy;
    }

    private CompiledAuthoringSelectedInput[] CaptureAcceptedAbInputs(ActiveSessionSnapshot session)
    {
        return CaptureAbInputs(session.SelectedIc, [.. session.InputSlotStatuses.Select(static status =>
            new CompiledAuthoringSelectedInput(status.SlotId, status.SelectedPathHint!, status.AcceptedBytes))]);
    }

    /// <inheritdoc />
    public async ValueTask<CapabilityActionReadinessSnapshot?> GetActionReadinessAsync(
        ActiveSessionSnapshot acceptedSession,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(acceptedSession);
        if (AcceptedAbCapability(acceptedSession) is not { } capability)
        {
            return null;
        }

        (AbMergeFormatSelection? _, IReadOnlyList<CompositionIssue> formatIssues) =
            await AssessAcceptedFormatAsync(acceptedSession, capability, cancellationToken).ConfigureAwait(false);
        if (formatIssues.Count != 0)
        {
            var unavailable = new CapabilityActionAvailability(formatIssues.Select(issue => new RankedBlocker(
                BlockerRank.InputBlocked,
                ProjectFormatBlocker(issue, capability.Identity.RouteId))));
            return new(capability.Identity.RouteId, capability.CapabilityFingerprint, capability.CompiledComposition.CompilationFingerprint,
                capability.ResolutionToken, acceptedSession.AuthoringRevision, 0, unavailable, unavailable);
        }

        var request =
            RuntimeDependencyReadinessRequest.FromResolvedCapability(
                capability,
                acceptedSession.AuthoringRevision);
        var admission =
            CapabilityAdmissionSnapshot.FromResolvedCapability(
                capability,
                acceptedSession.AuthoringRevision);
        IEnumerable<CapabilityChildReadiness> inputs =
            acceptedSession.InputSlotStatuses.Select(static status =>
                new CapabilityChildReadiness(
                    status.SlotId,
                    ResolvedChildReadiness.Ready));
        if (request.Dependencies.Count == 0)
        {
            return CapabilityActionReadinessResolver.Resolve(
                admission,
                inputs,
                new RuntimeDependencyReadinessSnapshot(
                    request.RouteId,
                    request.CapabilityFingerprint,
                    request.CompilationFingerprint,
                    request.ResolutionToken,
                    request.AuthoringRevision,
                    generation: 0,
                    DateTimeOffset.UnixEpoch,
                    []),
                currentRuntimeDependencyGeneration: 0);
        }

        RuntimeDependencyReadinessLease runtime = _runtimeLeases.AcquireCurrent();
        CapabilityActionReadinessSnapshot readiness =
            await CapabilityActionReadinessResolver.RefreshAndResolveAsync(
                admission,
                inputs,
                request,
                runtime.ReadinessProvider,
                runtime.Generation,
                runtime.GenerationIsCurrent,
                cancellationToken).ConfigureAwait(false);
        return CapabilityActionReadinessResolver.RequireRuntimeDependenciesForPreview(
            readiness);
    }
}
