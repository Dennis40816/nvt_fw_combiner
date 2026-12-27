using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Ports;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Capabilities;

/// <summary>Independent admission dimensions bound to one exact resolved route.</summary>
public sealed record CapabilityAdmissionSnapshot
{
    /// <summary>Creates one immutable readiness input without recomputing any firmware fact.</summary>
    public CapabilityAdmissionSnapshot(
        string routeId,
        string capabilityFingerprint,
        string compilationFingerprint,
        ResolutionToken resolutionToken,
        AuthoringRevision authoringRevision,
        CapabilityAuthoringAvailability authoringAvailability,
        bool executionAdmitted,
        CapabilityEvidenceStatus evidenceStatus,
        CapabilityPublicationStatus publicationStatus,
        CapabilityActionBlocker? executionBlocker = null,
        CompiledCompositionEligibility? compilationEligibility = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(routeId);
        ArgumentException.ThrowIfNullOrWhiteSpace(capabilityFingerprint);
        ArgumentException.ThrowIfNullOrWhiteSpace(compilationFingerprint);
        if (!CapabilityRouteIdentity.IsSha256(capabilityFingerprint))
        {
            throw new ArgumentException(
                "Capability admission requires a SHA-256 capability fingerprint.",
                nameof(capabilityFingerprint));
        }

        if (!CapabilityRouteIdentity.IsSha256(compilationFingerprint))
        {
            throw new ArgumentException(
                "Capability admission requires a SHA-256 compilation fingerprint.",
                nameof(compilationFingerprint));
        }

        if (string.IsNullOrWhiteSpace(resolutionToken.Value))
        {
            throw new ArgumentException(
                "Capability admission requires a non-empty resolution token.",
                nameof(resolutionToken));
        }

        if (!Enum.IsDefined(authoringAvailability) ||
            !Enum.IsDefined(evidenceStatus) ||
            !Enum.IsDefined(publicationStatus))
        {
            throw new ArgumentOutOfRangeException(
                nameof(authoringAvailability),
                "Capability admission dimensions must use defined values.");
        }

        if ((executionAdmitted && executionBlocker is not null) ||
            (executionBlocker is not null &&
             executionBlocker.Dimension !=
             CapabilityReadinessDimension.Execution))
        {
            throw new ArgumentException(
                "Only a blocked execution admission may carry one execution blocker.",
                nameof(executionBlocker));
        }

        if ((compilationEligibility is { } eligibility && !Enum.IsDefined(eligibility)) ||
            (compilationEligibility == CompiledCompositionEligibility.InputInspectionOnly && executionAdmitted))
        {
            throw new ArgumentException("Inspection-only compilation cannot admit execution.", nameof(compilationEligibility));
        }

        PublicationIdentity = new(routeId, capabilityFingerprint, compilationFingerprint, resolutionToken, authoringRevision);
        AuthoringAvailability = authoringAvailability;
        ExecutionAdmitted = executionAdmitted;
        ExecutionBlocker = executionBlocker;
        EvidenceStatus = evidenceStatus;
        PublicationStatus = publicationStatus;
        CompilationEligibility = compilationEligibility;
    }

    /// <summary>Stable exact-route identity.</summary>
    public string RouteId => PublicationIdentity.RouteId;

    /// <summary>Reviewed capability-definition fingerprint.</summary>
    public string CapabilityFingerprint => PublicationIdentity.CapabilityFingerprint;

    /// <summary>Exact compiled-composition fingerprint.</summary>
    public string CompilationFingerprint => PublicationIdentity.CompilationFingerprint!;

    /// <summary>Catalog publication identity.</summary>
    public ResolutionToken ResolutionToken => PublicationIdentity.ResolutionToken;

    /// <summary>Current authoring-input revision.</summary>
    public AuthoringRevision AuthoringRevision => PublicationIdentity.AuthoringRevision;

    internal CapabilityPublicationIdentity PublicationIdentity { get; }

    /// <summary>Shared UI/CLI authoring policy.</summary>
    public CapabilityAuthoringAvailability AuthoringAvailability { get; }

    /// <summary>Compiler-proved engine execution admission.</summary>
    public bool ExecutionAdmitted { get; }

    /// <summary>Compiler-owned eligibility retained for actions that cannot consume an inspection shape.</summary>
    public CompiledCompositionEligibility? CompilationEligibility { get; }

    /// <summary>Optional exact execution blocker used by every action consumer.</summary>
    public CapabilityActionBlocker? ExecutionBlocker { get; }

    /// <summary>Independent certification evidence classification.</summary>
    public CapabilityEvidenceStatus EvidenceStatus { get; }

    /// <summary>Independent publication/support classification.</summary>
    public CapabilityPublicationStatus PublicationStatus { get; }

    /// <summary>Projects the independently owned dimensions from a resolved capability.</summary>
    public static CapabilityAdmissionSnapshot FromResolvedCapability(
        ResolvedCapability capability,
        AuthoringRevision authoringRevision)
    {
        ArgumentNullException.ThrowIfNull(capability);
        return new CapabilityAdmissionSnapshot(
            capability.Identity.RouteId,
            capability.CapabilityFingerprint,
            capability.CompiledComposition.CompilationFingerprint,
            capability.ResolutionToken,
            authoringRevision,
            capability.Authoring.Value,
            capability.ExecutionAdmitted,
            CapabilityWorkflowReadinessProjector.ExecutionEvidence(capability),
            capability.Publication.Value,
            compilationEligibility: capability.CompiledComposition.Eligibility);
    }

}

/// <summary>One required input/selection child evaluated for the current authoring revision.</summary>
public sealed record CapabilityChildReadiness
{
    /// <summary>Creates one child result using the closed shared readiness vocabulary.</summary>
    public CapabilityChildReadiness(
        string childId,
        ResolvedChildReadiness readiness,
        string? issueCode = null,
        string? message = null,
        AuthoringSlotLifecycle? inputLifecycle = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(childId);
        if (!Enum.IsDefined(readiness))
        {
            throw new ArgumentOutOfRangeException(
                nameof(readiness),
                readiness,
                "Capability children must use the closed readiness vocabulary.");
        }

        if (inputLifecycle is { } lifecycle && !Enum.IsDefined(lifecycle))
        {
            throw new ArgumentOutOfRangeException(nameof(inputLifecycle));
        }

        if ((issueCode is null) != (message is null) ||
            (readiness == ResolvedChildReadiness.Blocked &&
             (string.IsNullOrWhiteSpace(issueCode) || string.IsNullOrWhiteSpace(message))) ||
            (readiness != ResolvedChildReadiness.Blocked &&
             (issueCode is not null || message is not null)))
        {
            throw new ArgumentException(
                "Only blocked child readiness carries one complete typed issue.");
        }

        ChildId = childId;
        Readiness = readiness;
        IssueCode = issueCode;
        Message = message;
        InputLifecycle = inputLifecycle;
    }

    /// <summary>Stable child/slot/prerequisite identity.</summary>
    public string ChildId { get; }

    /// <summary>Current child readiness.</summary>
    public ResolvedChildReadiness Readiness { get; }

    /// <summary>Stable source issue when blocked.</summary>
    public string? IssueCode { get; }

    /// <summary>Operator-safe source detail when blocked.</summary>
    public string? Message { get; }

    /// <summary>Original session or inspection lifecycle, retained for pending classification.</summary>
    public AuthoringSlotLifecycle? InputLifecycle { get; }
}

/// <summary>Readiness dimension that owns one check-time blocker.</summary>
public enum CapabilityReadinessDimension
{
    /// <summary>Exact-route shared authoring policy.</summary>
    Authoring,

    /// <summary>Compiler-proved execution admission.</summary>
    Execution,

    /// <summary>Current authoring inputs, selections, and validation.</summary>
    Input,

    /// <summary>Refreshable current-machine dependency state.</summary>
    RuntimeDependency,

    /// <summary>Current user configuration required by the selected workflow.</summary>
    Configuration,
}

/// <summary>Typed next action for a check-time blocker.</summary>
public enum CapabilityReadinessNextAction
{
    /// <summary>Select an authoring-available exact route.</summary>
    SelectAvailableRoute,

    /// <summary>Load the named required input.</summary>
    LoadRequiredInput,

    /// <summary>Correct or replace the named invalid input.</summary>
    CorrectInput,

    /// <summary>Review the compiled route rather than guessing execution authority.</summary>
    ReviewCompilation,

    /// <summary>Refresh current-machine processor/tool discovery.</summary>
    RefreshRuntimeDependencies,

    /// <summary>Repair and reload the named configuration in Settings.</summary>
    ReviewConfiguration,
}

/// <summary>One typed pre-run blocker; this is never a Build Report issue.</summary>
public sealed record CapabilityActionBlocker(
    string Code,
    CapabilityReadinessDimension Dimension,
    string SubjectId,
    string Message,
    CapabilityReadinessNextAction NextAction)
{
    /// <summary>Original dependency issue code, or null when no dependency issue was supplied.</summary>
    public string? RuntimeDependencyIssueCode { get; init; }

    /// <summary>Whether the dependency reported an unpublished external environment.</summary>
    public bool HasUnavailableEnvironmentCause()
    {
        return RuntimeDependencyIssueCode == ExternalProcessorEnvironmentIssueCodes.EnvironmentUnavailable;
    }

    /// <summary>Original typed cause when this blocker references another producer's finding.</summary>
    public CompositionIssueCauseRef? Cause { get; init; }

    /// <summary>Original dependency disposition, retained even when the legacy blocker code is unchanged.</summary>
    public ResolvedChildReadiness? DependencyReadiness { get; init; }

    /// <summary>Original input lifecycle; only pending input blockers use it for classification.</summary>
    public AuthoringSlotLifecycle? InputLifecycle { get; init; }

    /// <summary>Pending refusals remain separate from terminal errors without changing availability.</summary>
    public CompositionIssuePendingKind? PendingKind => DependencyReadiness == ResolvedChildReadiness.PendingInput
        ? CompositionIssuePendingKind.RuntimeRefresh
        : Code switch
        {
            CapabilityActionReadinessIssueCodes.InputPending => InputLifecycle == AuthoringSlotLifecycle.Checking
                ? CompositionIssuePendingKind.InspectionRunning
                : CompositionIssuePendingKind.RequiredInput,
            CapabilityActionReadinessIssueCodes.RuntimeSnapshotStale => CompositionIssuePendingKind.RuntimeRefresh,
            _ => null,
        };

    /// <summary>The readiness owner's terminal severity, absent for pending refusals.</summary>
    public string? Severity => PendingKind is null ? CompositionIssueSeverity.Error : null;
}

/// <summary>Stable codes consumed identically by UI and CLI adapters.</summary>
public static class CapabilityActionReadinessIssueCodes
{
    /// <summary>The shared authoring policy marks the exact route unavailable.</summary>
    public const string AuthoringUnavailable = "capability.readiness.authoring-unavailable";

    /// <summary>The compiler did not admit the resolved composition for execution.</summary>
    public const string ExecutionNotAdmitted = "capability.readiness.execution-not-admitted";

    /// <summary>A required user input or selection is absent.</summary>
    public const string InputPending = "capability.readiness.input-pending";

    /// <summary>A supplied input or selection violates its declared contract.</summary>
    public const string InputBlocked = "capability.readiness.input-blocked";

    /// <summary>The dependency snapshot belongs to another route revision/publication.</summary>
    public const string RuntimeSnapshotStale = "capability.readiness.runtime-snapshot-stale";

    /// <summary>A compiled processor/tool dependency is not ready.</summary>
    public const string RuntimeDependencyBlocked = "capability.readiness.runtime-dependency-blocked";
}

/// <summary>One action's deterministic check-time availability.</summary>
public sealed class CapabilityActionAvailability
{
    private readonly CapabilityActionBlocker[] _blockers;

    internal CapabilityActionAvailability(IEnumerable<RankedBlocker> blockers)
    {
        Ranked =
        [
            .. blockers
                .OrderBy(static blocker => blocker.Rank)
                .ThenBy(static blocker => blocker.Blocker.SubjectId, StringComparer.Ordinal)
                .ThenBy(static blocker => blocker.Blocker.Code, StringComparer.Ordinal),
        ];
        _blockers = [.. Ranked.Select(static blocker => blocker.Blocker)];
        Blockers = Array.AsReadOnly(_blockers);
    }

    internal RankedBlocker[] Ranked { get; }

    /// <summary>True when this action has no current check-time blocker.</summary>
    public bool IsAvailable => _blockers.Length == 0;

    /// <summary>Highest-priority blocker, or null when available.</summary>
    public CapabilityActionBlocker? PrimaryBlocker =>
        _blockers.Length == 0 ? null : _blockers[0];

    /// <summary>All blockers in stable display priority.</summary>
    public IReadOnlyList<CapabilityActionBlocker> Blockers { get; }
}

/// <summary>Shared Preview/Build projection for one exact route and authoring revision.</summary>
public sealed record CapabilityActionReadinessSnapshot
{
    internal CapabilityActionReadinessSnapshot(
        CapabilityPublicationIdentity publicationIdentity,
        long runtimeDependencyGeneration,
        CapabilityActionAvailability preview,
        CapabilityActionAvailability build)
    {
        PublicationIdentity = publicationIdentity;
        RuntimeDependencyGeneration = runtimeDependencyGeneration;
        Preview = preview;
        Build = build;
    }

    internal CapabilityPublicationIdentity PublicationIdentity { get; init; }

    /// <summary>Environment generation the Build blockers were resolved against.</summary>
    public long RuntimeDependencyGeneration { get; }

    /// <summary>Check-time Preview state.</summary>
    public CapabilityActionAvailability Preview { get; init; }

    /// <summary>Check-time Build state.</summary>
    public CapabilityActionAvailability Build { get; }
}

/// <summary>States what an authoring page can start and, for Build, why it cannot.</summary>
public sealed record AuthoringActions(bool CanPreview, bool CanOpenBuildSettings, CapabilityActionAvailability Build);

/// <summary>Derives actions from independent canonical readiness dimensions.</summary>
/// <remarks>
/// Start at <see cref="ResolveActions"/> for a page, <see cref="ResolveBuildAvailability"/> for the Build blockers of
/// a session, and <see cref="Resolve"/> for the checked Preview and Build state of a compiled route.
/// </remarks>
public static class CapabilityActionReadinessResolver
{
    /// <summary>Blocks Build until an authoring-available workflow has been selected.</summary>
    public static CapabilityActionAvailability ResolveWorkflowSelectionPending()
    {
        return Availability(new CapabilityActionBlocker(
            CapabilityActionReadinessIssueCodes.InputPending,
            CapabilityReadinessDimension.Input,
            "workflow",
            "Select an available workflow before continuing.",
            CapabilityReadinessNextAction.SelectAvailableRoute));
    }

    /// <summary>Returns every canonical check-time Build blocker without creating a run or report.</summary>
    public static CapabilityActionAvailability ResolveBuildAvailability(
        ActiveSessionSnapshot? session,
        string workflowId,
        CapabilityActionReadinessSnapshot? currentReadiness = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowId);
        if (session is null)
        {
            return Availability(Pending(workflowId, "Select the required inputs before continuing."));
        }

        if (session.ExactCapability is not { } capability)
        {
            return ResolvePreCompilationInputAvailability(session, workflowId);
        }

        CapabilityAdmissionSnapshot admission =
            CapabilityAdmissionSnapshot.FromResolvedCapability(
                capability,
                session.AuthoringRevision);
        if (currentReadiness is not null && currentReadiness.PublicationIdentity == admission.PublicationIdentity)
        {
            return currentReadiness.Build;
        }

        CapabilityChildReadiness[] inputs =
        [
            .. session.Slots.Select(slot => Project(
                slot,
                session.InputSlotStatuses.FirstOrDefault(status =>
                    StringComparer.Ordinal.Equals(status.SlotId, slot.DefinitionId)))),
        ];
        RuntimeDependencyReadinessRequest runtime =
            RuntimeDependencyReadinessRequest.FromResolvedCapability(
                capability,
                session.AuthoringRevision);
        return ResolveBuildAvailabilityBeforeRuntimeRefresh(
            admission,
            inputs,
            runtime);
    }

    /// <summary>
    /// Resolves the page actions of one workflow. Merge opens Build settings before the Build admission finishes, so
    /// they can open while Build still has blockers. CtrlRAM Replace waits for Build. The caller states whether its
    /// selection is complete and belongs to this session, and adds only whether the screen is busy.
    /// </summary>
    public static AuthoringActions ResolveActions(
        ActiveSessionSnapshot? session,
        string workflowId,
        bool selectionIsCurrent,
        CapabilityActionReadinessSnapshot? currentReadiness)
    {
        bool inputsAreCurrent = session?.HasCurrentInputInspection == true;
        bool previewIsReady = currentReadiness?.Preview.IsAvailable == true;
        CapabilityActionAvailability build = ResolveBuildAvailability(session, workflowId, currentReadiness);
        bool canPreview = selectionIsCurrent && workflowId switch
        {
            ExperienceIds.StandardMerge => inputsAreCurrent,
            ExperienceIds.AbMerge or ExperienceIds.CtrlRamReplace => inputsAreCurrent && previewIsReady &&
                currentReadiness?.PublicationIdentity == session?.PublicationIdentity,
            ExperienceIds.GeneralMerge => previewIsReady,
            _ => false,
        };
        return new AuthoringActions(
            canPreview,
            canPreview && (workflowId != ExperienceIds.CtrlRamReplace || build.IsAvailable),
            build);
    }

    private static CapabilityActionAvailability ResolvePreCompilationInputAvailability(
        ActiveSessionSnapshot session,
        string workflowId)
    {
        List<RankedBlocker> blockers = [];
        HashSet<string> handled = new(StringComparer.Ordinal);
        HashSet<CapabilityActionBlocker> configurations = [];
        foreach (AuthoringInputSlotStatus status in session.InputSlotStatuses)
        {
            if (status.Readiness == ResolvedChildReadiness.Blocked || status.BlocksBuild)
            {
                if (status.ConfigurationBlocker is { } configuration)
                {
                    if (configurations.Add(configuration))
                    {
                        blockers.Add(new RankedBlocker(BlockerRank.InputBlocked, configuration));
                    }
                }
                else
                {
                    string? code = status.InspectionIssueCode ?? status.SelectionReadiness.IssueCode;
                    blockers.Add(new RankedBlocker(
                        BlockerRank.InputBlocked,
                        Blocked(status.SlotId, status.SelectionReadiness.Reason,
                            code is null ? null : new CompositionIssueCauseRef(CompositionIssueSource.Input, code, status.SlotId))));
                }
            }
            else if (status.Readiness == ResolvedChildReadiness.PendingInput)
            {
                AuthoringSlotState? slot = session.Slots.FirstOrDefault(slot => slot.DefinitionId == status.SlotId);
                blockers.Add(new RankedBlocker(
                    BlockerRank.InputPrerequisitePending,
                    Pending(status.SlotId, status.SelectionReadiness.Reason,
                        InputLifecycle(slot, status))));
            }
            else
            {
                continue;
            }

            _ = handled.Add(status.SlotId);
        }

        foreach (AuthoringSlotState slot in session.Slots.Where(slot => !handled.Contains(slot.DefinitionId)))
        {
            if (slot.Lifecycle == AuthoringSlotLifecycle.Error)
            {
                blockers.Add(new RankedBlocker(BlockerRank.InputSlotError, Blocked(slot.DefinitionId)));
            }

            if (slot.SelectedPath is null || slot.Lifecycle is AuthoringSlotLifecycle.Empty or
                AuthoringSlotLifecycle.Selected or AuthoringSlotLifecycle.Checking)
            {
                blockers.Add(new RankedBlocker(BlockerRank.InputPending, Pending(slot.DefinitionId,
                    slot.Lifecycle == AuthoringSlotLifecycle.Checking
                        ? "Wait for input verification to finish before continuing."
                        : null,
                    slot.Lifecycle)));
            }
        }

        return blockers.Count == 0
            ? Availability(Pending(workflowId, null))
            : new CapabilityActionAvailability(blockers);
    }

    private static CapabilityActionBlocker Blocked(
        string subjectId, string? message = null, CompositionIssueCauseRef? cause = null)
    {
        return new CapabilityActionBlocker(
            CapabilityActionReadinessIssueCodes.InputBlocked,
            CapabilityReadinessDimension.Input,
            subjectId,
            message ?? "Correct the selected input before continuing.",
            CapabilityReadinessNextAction.CorrectInput)
        {
            Cause = cause,
        };
    }

    private static CapabilityChildReadiness Project(
        AuthoringSlotState slot,
        AuthoringInputSlotStatus? status)
    {
        return status?.BlocksBuild == true ||
            status?.Readiness == ResolvedChildReadiness.Blocked ||
            slot.Lifecycle == AuthoringSlotLifecycle.Error
            ? new CapabilityChildReadiness(
                slot.DefinitionId,
                ResolvedChildReadiness.Blocked,
                status?.InspectionIssueCode ??
                    status?.SelectionReadiness.IssueCode ??
                    CapabilityActionReadinessIssueCodes.InputBlocked,
                status?.SelectionReadiness.Reason ??
                    "Correct the selected input before continuing.")
            : status?.Readiness == ResolvedChildReadiness.PendingInput ||
            slot.Lifecycle is AuthoringSlotLifecycle.Empty or
                AuthoringSlotLifecycle.Selected or
                AuthoringSlotLifecycle.Checking
            ? new CapabilityChildReadiness(
                slot.DefinitionId,
                ResolvedChildReadiness.PendingInput,
                inputLifecycle: InputLifecycle(slot, status))
            : new CapabilityChildReadiness(
            slot.DefinitionId,
            status?.Readiness ?? ResolvedChildReadiness.Ready);
    }

    private static AuthoringSlotLifecycle? InputLifecycle(
        AuthoringSlotState? slot,
        AuthoringInputSlotStatus? status)
    {
        return slot?.Lifecycle == AuthoringSlotLifecycle.Checking
            ? slot.Lifecycle
            : status?.InspectionLifecycle ?? slot?.Lifecycle;
    }

    private static CapabilityActionBlocker Pending(
        string subjectId,
        string? message,
        AuthoringSlotLifecycle? inputLifecycle = null)
    {
        return new CapabilityActionBlocker(
            CapabilityActionReadinessIssueCodes.InputPending,
            CapabilityReadinessDimension.Input,
            subjectId,
            message ?? "Load the required input before continuing.",
            CapabilityReadinessNextAction.LoadRequiredInput)
        {
            InputLifecycle = inputLifecycle,
        };
    }

    private static CapabilityActionAvailability Availability(CapabilityActionBlocker blocker)
    {
        return new CapabilityActionAvailability([new RankedBlocker(BlockerRank.InputPending, blocker)]);
    }

    /// <summary>
    /// Requires compiled runtime dependencies for Preview when the workflow cannot produce
    /// a meaningful artifact without running its declared processor.
    /// </summary>
    public static CapabilityActionReadinessSnapshot RequireRuntimeDependenciesForPreview(
        CapabilityActionReadinessSnapshot readiness)
    {
        ArgumentNullException.ThrowIfNull(readiness);
        RankedBlocker[] previewBlockers =
        [
            .. readiness.Preview.Ranked
                .Concat(readiness.Build.Ranked.Where(static ranked =>
                    ranked.Blocker.Dimension == CapabilityReadinessDimension.RuntimeDependency))
                .DistinctBy(static ranked => ranked.Blocker),
        ];
        return previewBlockers.Length == readiness.Preview.Blockers.Count
            ? readiness
            : readiness with { Preview = new CapabilityActionAvailability(previewBlockers) };
    }

    /// <summary>
    /// Refreshes the exact compiled runtime dependencies and resolves action
    /// state before any run/report object exists.
    /// </summary>
    public static async ValueTask<CapabilityActionReadinessSnapshot>
        RefreshAndResolveAsync(
            CapabilityAdmissionSnapshot admission,
            IEnumerable<CapabilityChildReadiness> inputChildren,
            RuntimeDependencyReadinessRequest runtimeDependencyRequest,
            IRuntimeDependencyReadinessProvider runtimeDependencyReadinessProvider,
            long runtimeDependencyGeneration,
            Func<long, bool> runtimeGenerationIsCurrent,
            CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(admission);
        ArgumentNullException.ThrowIfNull(inputChildren);
        ArgumentNullException.ThrowIfNull(runtimeDependencyRequest);
        ArgumentNullException.ThrowIfNull(runtimeDependencyReadinessProvider);
        ArgumentOutOfRangeException.ThrowIfNegative(runtimeDependencyGeneration);
        ArgumentNullException.ThrowIfNull(runtimeGenerationIsCurrent);
        RuntimeDependencyReadinessSnapshot runtimeDependencies =
            await runtimeDependencyReadinessProvider.RefreshAsync(
                runtimeDependencyRequest,
                runtimeDependencyGeneration,
                cancellationToken).ConfigureAwait(false);
        long currentGeneration = runtimeGenerationIsCurrent(
            runtimeDependencyGeneration)
                ? runtimeDependencyGeneration
                : checked(runtimeDependencyGeneration + 1);
        return Resolve(
            admission,
            inputChildren,
            runtimeDependencies,
            currentGeneration);
    }

    /// <summary>
    /// Produces check-time action state. Evidence/publication are intentionally
    /// not Build inputs, and this method never creates a run report.
    /// </summary>
    public static CapabilityActionReadinessSnapshot Resolve(
        CapabilityAdmissionSnapshot admission,
        IEnumerable<CapabilityChildReadiness> inputChildren,
        RuntimeDependencyReadinessSnapshot runtimeDependencies,
        long currentRuntimeDependencyGeneration)
    {
        ArgumentNullException.ThrowIfNull(admission);
        ArgumentNullException.ThrowIfNull(inputChildren);
        ArgumentNullException.ThrowIfNull(runtimeDependencies);
        ArgumentOutOfRangeException.ThrowIfNegative(currentRuntimeDependencyGeneration);
        CapabilityChildReadiness[] inputs = NormalizeInputs(inputChildren);

        List<RankedBlocker> preview = [];
        AddAuthoringBlocker(admission, preview);
        if (admission.CompilationEligibility == CompiledCompositionEligibility.InputInspectionOnly)
        {
            AddExecutionBlocker(admission, preview);
        }
        AddInputBlockers(inputs.Where(static input => input.Readiness == ResolvedChildReadiness.PendingInput), preview);

        List<RankedBlocker> build = CreateBuildBlockers(admission, inputs);
        AddRuntimeBlockers(
            admission,
            runtimeDependencies,
            currentRuntimeDependencyGeneration,
            build);

        return new CapabilityActionReadinessSnapshot(
            admission.PublicationIdentity,
            currentRuntimeDependencyGeneration,
            new CapabilityActionAvailability(preview),
            new CapabilityActionAvailability(build));
    }

    /// <summary>Resolves all canonical Build blockers before a runtime refresh exists.</summary>
    public static CapabilityActionAvailability ResolveBuildAvailabilityBeforeRuntimeRefresh(
        CapabilityAdmissionSnapshot admission,
        IEnumerable<CapabilityChildReadiness> inputChildren,
        RuntimeDependencyReadinessRequest runtimeDependencyRequest)
    {
        ArgumentNullException.ThrowIfNull(admission);
        ArgumentNullException.ThrowIfNull(inputChildren);
        ArgumentNullException.ThrowIfNull(runtimeDependencyRequest);
        if (runtimeDependencyRequest.PublicationIdentity != admission.PublicationIdentity)
        {
            throw new ArgumentException(
                "Runtime dependency request must match the exact capability admission.",
                nameof(runtimeDependencyRequest));
        }

        CapabilityChildReadiness[] inputs = NormalizeInputs(inputChildren);
        List<RankedBlocker> build = CreateBuildBlockers(admission, inputs);
        if (runtimeDependencyRequest.Dependencies.Count > 0)
        {
            build.Add(new RankedBlocker(
                BlockerRank.RuntimeStale,
                new CapabilityActionBlocker(
                    CapabilityActionReadinessIssueCodes.RuntimeSnapshotStale,
                    CapabilityReadinessDimension.RuntimeDependency,
                    admission.RouteId,
                    "Runtime dependency status has not been refreshed for the selected capability.",
                    CapabilityReadinessNextAction.RefreshRuntimeDependencies)));
        }

        return new CapabilityActionAvailability(build);
    }

    private static CapabilityChildReadiness[] NormalizeInputs(
        IEnumerable<CapabilityChildReadiness> inputChildren)
    {
        CapabilityChildReadiness[] inputs = [.. inputChildren];
        return inputs.Any(static input => input is null) ||
            inputs.Select(static input => input.ChildId)
                .Distinct(StringComparer.Ordinal).Count() != inputs.Length
            ? throw new ArgumentException(
                "Capability input readiness children must be non-null and unique.",
                nameof(inputChildren))
            : inputs;
    }

    private static List<RankedBlocker> CreateBuildBlockers(
        CapabilityAdmissionSnapshot admission,
        IEnumerable<CapabilityChildReadiness> inputs)
    {
        List<RankedBlocker> build = [];
        AddAuthoringBlocker(admission, build);
        AddExecutionBlocker(admission, build);
        AddInputBlockers(inputs, build);
        return build;
    }

    private static void AddAuthoringBlocker(
        CapabilityAdmissionSnapshot admission,
        List<RankedBlocker> blockers)
    {
        if (admission.AuthoringAvailability == CapabilityAuthoringAvailability.Available)
        {
            return;
        }

        blockers.Add(new RankedBlocker(
            BlockerRank.Authoring,
            new CapabilityActionBlocker(
                CapabilityActionReadinessIssueCodes.AuthoringUnavailable,
                CapabilityReadinessDimension.Authoring,
                admission.RouteId,
                "The selected route is unavailable for authoring.",
                CapabilityReadinessNextAction.SelectAvailableRoute)));
    }

    private static void AddExecutionBlocker(
        CapabilityAdmissionSnapshot admission,
        List<RankedBlocker> blockers)
    {
        if (admission.ExecutionAdmitted)
        {
            return;
        }

        blockers.Add(new RankedBlocker(
            BlockerRank.Execution,
            admission.ExecutionBlocker ??
            new CapabilityActionBlocker(
                CapabilityActionReadinessIssueCodes.ExecutionNotAdmitted,
                CapabilityReadinessDimension.Execution,
                admission.RouteId,
                "The selected capability is not admitted for engine execution.",
                CapabilityReadinessNextAction.ReviewCompilation)));
    }

    private static void AddInputBlockers(
        IEnumerable<CapabilityChildReadiness> inputs,
        List<RankedBlocker> blockers)
    {
        foreach (CapabilityChildReadiness input in inputs)
        {
            switch (input.Readiness)
            {
                case ResolvedChildReadiness.Blocked:
                    CompositionIssueCauseRef cause = input.IssueCode == CapabilityActionReadinessIssueCodes.InputBlocked
                        ? new CompositionIssueCauseRef(CompositionIssueSource.Capability, input.IssueCode, input.ChildId,
                            CapabilityReadinessDimension.Input.ToString())
                        : new CompositionIssueCauseRef(CompositionIssueSource.Input, input.IssueCode!, input.ChildId);
                    blockers.Add(new RankedBlocker(
                        BlockerRank.InputBlocked,
                        Blocked(input.ChildId, input.Message, cause)));
                    break;
                case ResolvedChildReadiness.PendingInput:
                    blockers.Add(new RankedBlocker(
                        BlockerRank.InputPending,
                        Pending(input.ChildId, null, input.InputLifecycle)));
                    break;
                case ResolvedChildReadiness.NotApplicable:
                case ResolvedChildReadiness.Ready:
                    break;
                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(inputs),
                        input.Readiness,
                        "Unknown child readiness.");
            }
        }
    }

    private static void AddRuntimeBlockers(
        CapabilityAdmissionSnapshot admission,
        RuntimeDependencyReadinessSnapshot runtimeDependencies,
        long currentRuntimeDependencyGeneration,
        List<RankedBlocker> blockers)
    {
        if (!runtimeDependencies.Matches(
                admission,
                currentRuntimeDependencyGeneration))
        {
            blockers.Add(new RankedBlocker(
                BlockerRank.RuntimeStale,
                new CapabilityActionBlocker(
                    CapabilityActionReadinessIssueCodes.RuntimeSnapshotStale,
                    CapabilityReadinessDimension.RuntimeDependency,
                    admission.RouteId,
                    "Runtime dependency status is stale for the selected capability.",
                    CapabilityReadinessNextAction.RefreshRuntimeDependencies)));
            return;
        }

        foreach (RuntimeDependencyEntry entry in runtimeDependencies.Entries)
        {
            if (entry.Readiness is ResolvedChildReadiness.Ready or
                ResolvedChildReadiness.NotApplicable)
            {
                continue;
            }

            blockers.Add(new RankedBlocker(
                BlockerRank.RuntimeBlocked,
                new CapabilityActionBlocker(
                    CapabilityActionReadinessIssueCodes.RuntimeDependencyBlocked,
                    CapabilityReadinessDimension.RuntimeDependency,
                    $"{entry.ProcessorId}:{entry.ToolBindingId}",
                    entry.Message ?? "Refresh the required runtime dependency.",
                    CapabilityReadinessNextAction.RefreshRuntimeDependencies)
                {
                    RuntimeDependencyIssueCode = entry.IssueCode,
                    DependencyReadiness = entry.Readiness,
                }));
        }
    }
}

internal sealed record RankedBlocker(BlockerRank Rank, CapabilityActionBlocker Blocker);

/// <summary>The one order of action blockers: an earlier value is shown first.</summary>
internal enum BlockerRank
{
    Authoring,
    Execution,
    InputBlocked,
    InputPrerequisitePending,
    InputSlotError,
    InputPending,
    RuntimeStale,
    RuntimeBlocked,
}
