using System.Globalization;
using NvtFwCombiner.Application.UserScripts;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Composition;

/// <summary>
/// The processor lease a processor-backed run acquired at its admission point, with the runtime
/// generation its valid action readiness checked and the predicate that says whether a generation
/// is still the published runtime.
/// </summary>
internal sealed record ProcessorLeaseAdmission(
    long ReadinessGeneration,
    CompositionExternalProcessorLease Lease,
    Func<long, bool> GenerationIsCurrent);

/// <summary>
/// Executes one exact accepted authoring session through the shared composition
/// service using immutable accepted bytes after any required Build-start identity check.
/// </summary>
internal static partial class AcceptedSessionCompositionExecution
{
    internal static ValueTask<CompositionRunOutcome> ExecuteAsync(
        AcceptedSessionExecutionInputs inputs, AcceptedCompositionExecutionRequest intent,
        string runId, string outputFileName, CompositionExecutionDestinationRequest target,
        CompositionExecutionDestination destination, ISystemClock clock,
        TopologySelection? abMergeTopologySelection, AbMergeFormatRunSummary? abMergeFormat,
        IReadOnlyList<CompositionIssue>? advisoryIssues, DateTimeOffset? namingInstant,
        VendorFooterDefinition? footer, UserScriptRunPreparationRequest? scripts, IUserScriptRunPreparation? scriptPreparation,
        IUserScriptHost? scriptHost, IUserScriptLibrary? scriptLibrary,
        CompositionRunProgressFeed progress, CancellationToken cancellationToken)
    {
        ActiveSessionSnapshot session = inputs.Session;
        ResolvedCapability capability = inputs.Capability;
        AcceptedOutputNamingPublication? naming = AcceptedOutputNamingInspection.TryAcceptForCompiledRenderer(session);
        CompositionRunRequest request = new(
            runId, capability.CompiledComposition, target.Bindings, outputFileName,
            icNumberSelection: capability.CtrlRamExecutionPlan?.IcNumberSelection,
            outputFileNameIsOverride: intent.Destination is RunDestination.Loose { Primary: OutputTarget.Explicit }
                or RunDestination.Preview { NameOverride: not null },
            abMergeTopologySelection: abMergeTopologySelection,
            advisoryIssues: advisoryIssues,
            generalAdmission: capability.GeneralExecutionPlan?.Admission.ToSummary(),
            outputNamingInspection: naming?.Inspection,
            outputNamingAdmission: naming?.Admission,
            resolvedCapability: capability,
            userScriptRequest: scripts)
        {
            PreparedOutputName = target.BundleDelivery?.PreparedOutputName,
            BundleDelivery = target.BundleDelivery,
            RequiredOutputs = target.RequiredOutputs!,
            NamingInstant = namingInstant,
            AcceptedGeneralMappingDraft = (session.DraftState as GeneralMergeDraftState)?.Mappings,
            AbMergeFormat = abMergeFormat,
            VendorFooter = footer,
            ConfirmScriptOutputLengthAsync = intent.ConfirmScriptOutputLengthAsync,
            IssueSnapshotIdentity = new CompositionIssueSnapshotIdentity(
                session.WorkflowId, session.SelectedRouteId, session.AuthoringRevision, session.ResolutionToken,
                intent.Build ? CompositionIssueStage.Build : CompositionIssueStage.Preview, runId),
        };
        CompositionRunService service = new(clock, inputs.Processor, destination, scriptPreparation, scriptHost, scriptLibrary);
        return service.PreviewOrBuildAsync(request, intent.Build, progress, cancellationToken);
    }

    internal static (CompositionRunRequest? Request, CompositionRefusal? Refusal) BindVendorFooter(
        CompositionRunRequest request, string compilationRoute,
        VendorFooterIntent intent, ICanonicalDynamicCompilationAdapter? compiler)
    {
        if (string.IsNullOrEmpty(compilationRoute))
        {
            return (null, new CompositionRefusal([new CompositionIssue("rule.vendor-footer.host-admission-required",
                "A vendor footer requires an admitted IC composition.")]));
        }

        if ((request.ResolvedCapability is { } capability && capability.Identity.RouteId != compilationRoute) ||
            (request.OutputNamingAdmission is { } naming && naming.RouteId != compilationRoute))
        {
            return (null, new CompositionRefusal([new CompositionIssue("rule.vendor-footer.route-identity-mismatch",
                "The admitted compilation, capability and naming must identify the same route.")]));
        }

        (VendorFooterDefinition? footer, CompositionRefusal? refusal) =
            ResolveVendorFooter(compilationRoute, request.CompiledComposition, intent, compiler);
        return (footer is null ? null : request.WithVendorFooter(footer), refusal);
    }

    internal static (VendorFooterDefinition? Footer, CompositionRefusal? Refusal) ResolveVendorFooter(
        string routeId, CompiledComposition composition,
        VendorFooterIntent intent, ICanonicalDynamicCompilationAdapter? compiler)
    {
        (VendorFooterDefinition? footer, CompositionIssue? issue) = compiler is null
            ? (null, new CompositionIssue("rule.vendor-footer.host-admission-required", "A vendor footer requires an admitted IC composition."))
            : compiler.ResolveVendorFooter(routeId, composition, intent);
        return footer is null ? (null, new CompositionRefusal([issue!])) : (footer, null);
    }
}

/// <summary>
/// One admitted run: the Application-owned immutable inputs and, for a processor-backed run, the
/// processor its admission fixed.
/// </summary>
internal sealed class AcceptedSessionExecutionInputs
{
    internal static readonly StringComparer ArtifactLocatorComparer = OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase
        : StringComparer.Ordinal;

    private AcceptedSessionExecutionInputs(
        ActiveSessionSnapshot session,
        ResolvedCapability capability,
        IExternalProcessor? processor)
    {
        Session = session;
        Capability = capability;
        Processor = processor;
    }

    /// <summary>The accepted session this admission belongs to.</summary>
    internal ActiveSessionSnapshot Session { get; }

    /// <summary>The processor of the lease this admission fixed; null for a run without a processor.</summary>
    internal IExternalProcessor? Processor { get; }

    internal ResolvedCapability Capability { get; }

    internal static InputArtifactBinding[] CreateBindings(
        CompiledComposition compiledComposition, ActiveSessionSnapshot acceptedSession, bool requireAll = true)
    {
        Dictionary<string, AuthoringInputSlotStatus> statuses = acceptedSession.InputSlotStatuses
            .ToDictionary(static status => status.AddressSpaceId, StringComparer.Ordinal);
        List<InputArtifactBinding> bindings = [];
        foreach (string id in compiledComposition.Plan.RequiredInputAddressSpaceIds)
        {
            if (CompositionRunService.IsPrivateBankReference(compiledComposition, id))
            {
                continue;
            }

            if (!statuses.TryGetValue(id, out AuthoringInputSlotStatus? status) ||
                status.AcceptedByteArray is not { } bytes || status.SelectedPathHint is not { } path || status.FileStamp is not { } stamp)
            {
                if (!requireAll)
                {
                    continue;
                }

                throw new InvalidOperationException(
                    "Execution requires one current immutable inspection publication for every required input.");
            }

            InputArtifactBinding binding = CreateCompiledBinding(
                compiledComposition, id, path, stamp, status.SlotId, new SelectedFileContentInspection(bytes), status);
            if (bindings.Any(other => ArtifactLocatorComparer.Equals(other.ArtifactId, binding.ArtifactId) &&
                (other.AcceptedContentStamp != stamp || !other.AcceptedBytes.AsSpan().SequenceEqual(bytes))))
            {
                throw new InvalidOperationException(
                    $"Input binding '{binding.BindingId}' has conflicting accepted snapshots.");
            }

            bindings.Add(binding);
        }

        return [.. bindings];
    }

    internal static ResolvedCapability RequireCapability(
        ActiveSessionSnapshot session,
        string workflowId,
        string icId,
        AuthoringDerivedResultKind resultKind)
    {
        ArgumentNullException.ThrowIfNull(session);
        ResolvedCapability? capability = resultKind == AuthoringDerivedResultKind.Inspection
            ? session.CurrentInputCapability
            : session.GetAcceptedCapability(resultKind);
        return capability is not null &&
            capability.CompiledComposition.Eligibility != CompiledCompositionEligibility.InputInspectionOnly &&
            StringComparer.Ordinal.Equals(session.WorkflowId, workflowId) &&
            StringComparer.Ordinal.Equals(
                capability.Identity.IcId,
                IcIdentifier.Normalize(icId))
                ? capability
                : throw new InvalidOperationException(
                    "The run requires one exact current accepted authoring compilation.");
    }

    internal static string ResolveSlotDefinitionId(
        IReadOnlyList<CompiledInputSpaceBinding> bindings,
        string addressSpaceId,
        string? explicitSlotDefinitionId = null)
    {
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentException.ThrowIfNullOrWhiteSpace(addressSpaceId);
        return explicitSlotDefinitionId ?? bindings.Single(binding =>
            StringComparer.Ordinal.Equals(binding.AddressSpaceId, addressSpaceId)).SlotId;
    }

    internal static InputArtifactBinding CreateCompiledBinding(
        CompiledComposition compiledComposition,
        string addressSpaceId,
        string artifactId,
        FileStamp? acceptedContentStamp = null,
        string? selectionId = null,
        SelectedFileContentInspection? capture = null,
        AuthoringInputSlotStatus? inspected = null)
    {
        string slotId = ResolveSlotDefinitionId(compiledComposition.V2Details.InputContract.SpaceBindings, addressSpaceId);
        CompiledInputSlotRequirement slot = compiledComposition.V2Details.InputContract.Slots.Single(candidate =>
            candidate.SlotId == slotId);
        string locator = capture?.AcceptedByteArray is null ? artifactId : Path.GetFullPath(artifactId);
        return new InputArtifactBinding(addressSpaceId, addressSpaceId, locator, Path.GetFileName(locator),
            slot.ArtifactClass, acceptedContentStamp)
        {
            CompiledSlotId = slotId,
            SelectionId = selectionId ?? slotId,
            Status = inspected,
            AcceptedInspection = inspected?.Inspection,
            InspectedComposition = inspected is null ? null : compiledComposition,
            Capture = capture,
        };
    }

    internal static (AcceptedSessionExecutionInputs? Inputs, CompositionRefusal? Refusal) Create(
        ICanonicalCapabilityQuery capabilities,
        ActiveSessionSnapshot acceptedSession,
        ResolvedCapability acceptedCapability,
        IReadOnlyList<InputArtifactBinding> bindings,
        ProcessorLeaseAdmission? processorLease)
    {
        ArgumentNullException.ThrowIfNull(capabilities);
        ArgumentNullException.ThrowIfNull(acceptedSession);
        ArgumentNullException.ThrowIfNull(acceptedCapability);
        ArgumentNullException.ThrowIfNull(bindings);
        CompiledComposition composition = acceptedCapability.CompiledComposition;

        // RequireCapability selected the workflow-specific publication before acquiring the lease.
        if (!acceptedSession.ExecutionAdmitted)
        {
            throw new InvalidOperationException(
                "Execution requires one current admitted inspection or validation publication.");
        }

        foreach (InputArtifactBinding binding in bindings)
        {
            if (binding.AcceptedBytes is null)
            {
                throw new InvalidOperationException($"Accepted execution input '{binding.ArtifactId}' has no immutable bytes.");
            }
        }

        // A catalog or tool-configuration reload since acceptance is an expected concurrent change, not
        // an invariant: it refuses the run before any destination is prepared.
        if (!ReferenceEquals(
                capabilities.ResolveCurrentCompilation(composition, acceptedCapability),
                acceptedCapability))
        {
            return (null, CreateStaleRefusal(
                acceptedSession,
                "The capability catalog was reloaded after this run was accepted, so its compilation is no longer published; the run was not started."));
        }

        (IExternalProcessor? processor, CompositionRefusal? refusal) = processorLease is null
            ? (null, null)
            : AdmitProcessorLease(processorLease, acceptedSession);
        return refusal is not null
            ? (null, refusal)
            : (new AcceptedSessionExecutionInputs(acceptedSession, acceptedCapability, processor), null);
    }

    /// <summary>
    /// Fixes the processor of a lease that is still the current runtime its readiness checked. A lease
    /// of another generation (a reload after the readiness check, or no runtime at all after a
    /// tool-configuration change) or a lease whose own generation is no longer current refuses the run.
    /// </summary>
    private static (IExternalProcessor? Processor, CompositionRefusal? Refusal) AdmitProcessorLease(
        ProcessorLeaseAdmission admission,
        ActiveSessionSnapshot acceptedSession)
    {
        long checkedGeneration = admission.ReadinessGeneration;
        long leaseGeneration = admission.Lease.Generation;
        string? reason = leaseGeneration != checkedGeneration
            ? leaseGeneration < 1
                ? string.Create(
                    CultureInfo.InvariantCulture,
                    $"The external tool runtime generation {checkedGeneration} that the action readiness checked is no longer available because the tool configuration changed; the run was not started.")
                : string.Create(
                    CultureInfo.InvariantCulture,
                    $"The external tool runtime generation changed from {checkedGeneration} to {leaseGeneration} after the action readiness was checked; the run was not started.")
            : !admission.GenerationIsCurrent(leaseGeneration)
                ? string.Create(
                    CultureInfo.InvariantCulture,
                    $"The external tool runtime generation {leaseGeneration} acquired for this run is no longer valid; the run was not started.")
                : null;
        return reason is null
            ? (admission.Lease.Processor, null)
            : (null, CreateStaleRefusal(acceptedSession, reason));
    }

    private static CompositionRefusal CreateStaleRefusal(
        ActiveSessionSnapshot acceptedSession,
        string reason)
    {
        return new CompositionRefusal(
        [
            new CompositionIssue(
                CapabilityActionReadinessIssueCodes.RuntimeSnapshotStale,
                reason,
                acceptedSession.WorkflowId),
        ]);
    }
}
