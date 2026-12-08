// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Correlates existing owner results; never evaluates firmware, admission or availability.</summary>
public static partial class CompositionIssueSnapshotProjector
{
    /// <summary>
    /// Projects results captured for the supplied scope. Scoped owner results are rejected when
    /// stale; system diagnostics retain their owner's global/workflow applicability. An optional matching
    /// memory layout supplies declared write keys only; issue ranges and classifications are retained.
    /// </summary>
    public static CompositionIssueSnapshot Project(
        CompositionIssueSnapshotIdentity identity,
        CompositionIssueScopedInput<CapabilityActionAvailability> availability,
        IReadOnlyList<AuthoringInputSlotStatus> inputSlots,
        CompositionIssueScopedInput<GeneralAuthoringAdmissionResult>? generalAdmission = null,
        CompositionIssueScopedInput<CompositionOutputNamePreview>? naming = null,
        SystemInformationSnapshot? systemInformation = null,
        IReadOnlyList<CompositionIssueTpSvnInput>? tpSvn = null,
        IReadOnlyList<CompositionIssuePendingReason>? transientReasons = null,
        MemoryLayoutSnapshot? memoryLayout = null,
        CompositionIssueScopedInput<IReadOnlyList<CompositionIssue>>? selectedFileIssues = null)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(availability);
        ArgumentNullException.ThrowIfNull(inputSlots);
        ValidateIdentity(identity);
        ValidateLayoutIdentity(identity, memoryLayout);
        CapabilityActionAvailability currentAvailability = RequireScope(identity, availability);
        GeneralAuthoringAdmissionResult? currentAdmission = generalAdmission is null ? null : RequireScope(identity, generalAdmission);
        CompositionOutputNamePreview? currentNaming = naming is null ? null : RequireScope(identity, naming);
        Dictionary<CompositionIssueCauseRef, CompositionIssueOccurrence> occurrences = [];
        Dictionary<CompositionIssueCauseRef, CompositionIssuePendingReason> pending = [];
        AddInputs(occurrences, identity, inputSlots);
        AddGeneral(occurrences, identity, currentAdmission);
        AddNaming(occurrences, identity, currentNaming);
        AddSystem(occurrences, identity, systemInformation);
        AddTpSvn(occurrences, identity, tpSvn);
        AddSelectedFileIssues(occurrences, identity, selectedFileIssues is null ? null : RequireScope(identity, selectedFileIssues));
        // Readiness takes precedence over transient publications; within each source the first cause wins.
        foreach (CapabilityActionBlocker blocker in currentAvailability.Blockers)
        {
            CompositionIssueCauseRef reference = new(CompositionIssueSource.Capability,
                blocker.Code, blocker.SubjectId, blocker.RuntimeDependencyIssueCode is { } dependencyCode
                    ? $"{blocker.Dimension}:{dependencyCode}" : blocker.Dimension.ToString());
            if (blocker.PendingKind is { } kind)
            {
                _ = pending.TryAdd(reference, new CompositionIssuePendingReason(kind, reference, blocker.Message,
                    new CompositionIssueReadinessTarget(blocker.NextAction, blocker.SubjectId)));
                continue;
            }
            CompositionIssueCauseRef cause = blocker.Cause ?? reference;
            // Slot owners retain the readiness alias alongside the precise finding identity.
            CompositionIssueOccurrence[] owners = [.. occurrences.Values.Where(occurrence => occurrence.CauseRefs.Contains(cause))];
            // Only a blocking finding can represent the refusal; advisories retain their own severity.
            // Precompilation refusals have prerequisite readiness, without terminal inspection health.
            cause = owners.Length == 1 && owners[0].Severity == CompositionIssueSeverity.Error &&
                (cause.Source != CompositionIssueSource.Input ||
                    inputSlots.Any(slot => slot.SlotId == cause.SubjectId &&
                        (slot.BlocksBuild || (slot.CompilationFingerprint is null && slot.Readiness == ResolvedChildReadiness.Blocked))))
                ? owners[0].OccurrenceId.Cause : reference;
            Add(occurrences, identity, cause, reference, blocker.Severity!,
                new CompositionIssueBlockerDetail(blocker), [],
                new CompositionIssueReadinessTarget(blocker.NextAction, blocker.SubjectId));
        }
        foreach (CompositionIssuePendingReason reason in transientReasons ?? [])
        {
            _ = pending.TryAdd(reason.Cause, reason);
        }
        return new CompositionIssueSnapshot(identity,
            [.. OrderByCause(occurrences.Values.Select(occurrence => Locate(occurrence, memoryLayout)),
                static occurrence => occurrence.OccurrenceId.Cause)],
            [.. OrderByCause(pending.Values, static reason => reason.Cause)]);
    }

    private static T RequireScope<T>(CompositionIssueSnapshotIdentity identity, CompositionIssueScopedInput<T> input)
        where T : class
    {
        return input.Identity == identity && input.Value is not null
            ? input.Value
            : throw new ArgumentException("Owner results must match the complete snapshot acquisition scope.", nameof(input));
    }

    private static IOrderedEnumerable<T> OrderByCause<T>(IEnumerable<T> items, Func<T, CompositionIssueCauseRef> cause)
    {
        return items.OrderBy(item => cause(item).Source)
            .ThenBy(item => cause(item).SubjectId, StringComparer.Ordinal)
            .ThenBy(item => cause(item).Code, StringComparer.Ordinal)
            .ThenBy(item => cause(item).Variant, StringComparer.Ordinal)
            .ThenBy(item => cause(item).Location?.AddressSpaceId, StringComparer.Ordinal)
            .ThenBy(item => cause(item).Location?.SlotId, StringComparer.Ordinal)
            .ThenBy(item => cause(item).Location?.MappingId, StringComparer.Ordinal)
            .ThenBy(item => cause(item).Location?.OperationId, StringComparer.Ordinal)
            .ThenBy(item => cause(item).Location?.RegionId, StringComparer.Ordinal)
            .ThenBy(item => cause(item).Location?.SourceRange?.Start)
            .ThenBy(item => cause(item).Location?.SourceRange?.EndExclusive)
            .ThenBy(item => cause(item).Location?.OutputRange?.Start)
            .ThenBy(item => cause(item).Location?.OutputRange?.EndExclusive);
    }

    private static void AddTpSvn(
        Dictionary<CompositionIssueCauseRef, CompositionIssueOccurrence> occurrences,
        CompositionIssueSnapshotIdentity identity,
        IReadOnlyList<CompositionIssueTpSvnInput>? inputs)
    {
        foreach (CompositionIssueTpSvnInput input in inputs ?? [])
        {
            if (input.Identity != identity)
            {
                throw new ArgumentException("TP SVN observations must match the snapshot scope.", nameof(inputs));
            }
            if (input.Observation.IssueCode is not { } code)
            {
                continue;
            }
            CompositionIssueLocation location = new(input.Observation.Range.AddressSpaceId, input.SlotId,
                sourceRange: input.Observation.Range.Range, regionId: input.RegionId);
            CompositionIssueCauseRef cause = new(CompositionIssueSource.TpSvn, code, input.SlotId,
                input.Observation.Anomaly.ToString(), location);
            Add(occurrences, identity, cause, cause, input.Observation.Severity!,
                new CompositionIssueTpSvnDetail(input.Observation), [location], new CompositionIssueSlotTarget(input.SlotId));
        }
    }

    private static void AddGeneral(
        Dictionary<CompositionIssueCauseRef, CompositionIssueOccurrence> occurrences,
        CompositionIssueSnapshotIdentity identity,
        GeneralAuthoringAdmissionResult? admission)
    {
        foreach (GeneralAuthoringAdmissionIssue issue in admission?.Issues ?? [])
        {
            CompositionIssueCauseRef cause = new(CompositionIssueSource.GeneralAdmission, issue.Code, issue.IssueId);
            List<CompositionIssueLocation> locations = [];
            foreach (string mappingId in issue.MappingIds)
            {
                GeneralMappingDraftRow? row = admission!.Draft.Rows.FirstOrDefault(row => row.MappingId == mappingId);
                locations.Add(new CompositionIssueLocation(row?.TargetAddressSpaceId,
                    mappingId: mappingId, regionId: row?.TargetRegionId));
            }
            if (issue.SlotId is { } slotId)
            {
                locations.Add(new CompositionIssueLocation(slotId: slotId));
            }
            CompositionIssueNavigationTarget? target = issue.MappingIds.Count > 0
                ? new CompositionIssueMappingTarget(issue.MappingIds[0])
                : issue.SlotId is { } slot ? new CompositionIssueSlotTarget(slot) : null;
            Add(occurrences, identity, cause, cause, issue.ToCompositionIssue().Severity,
                new CompositionIssueGeneralDetail(issue), locations, target);
        }
    }

    private static void AddNaming(
        Dictionary<CompositionIssueCauseRef, CompositionIssueOccurrence> occurrences,
        CompositionIssueSnapshotIdentity identity,
        CompositionOutputNamePreview? naming)
    {
        if (naming is null)
        {
            return;
        }
        if (!MatchesNamingScope(identity, naming))
        {
            throw new ArgumentException("Output naming issues must match the snapshot scope.", nameof(naming));
        }
        HashSet<CompositionIssueCauseRef> uncorrelated = [];
        foreach (CompositionIssue issue in naming.Issues)
        {
            CompositionOutputNameIssueCause? origin = naming.IssueCauses.FirstOrDefault(candidate => ReferenceEquals(candidate.Issue, issue));
            CompositionIssueCauseRef reference = new(CompositionIssueSource.OutputNaming,
                issue.Code, origin?.TokenId ?? issue.OperationId ?? string.Empty, origin?.Cause.Variant ?? string.Empty);
            if (origin is null && !uncorrelated.Add(reference))
            {
                throw new ArgumentException("Repeated naming issues require owner-published typed causes.", nameof(naming));
            }
            CompositionIssueLocation[] locations = origin?.Location is { } location
                ? [location]
                : origin is null && issue.OperationId is { } operationId
                    ? [new CompositionIssueLocation(operationId: operationId)] : [];
            CompositionIssueNavigationTarget? target = origin?.Location?.SlotId is { } slot
                ? new CompositionIssueSlotTarget(slot)
                : origin is null && issue.OperationId is { } operation
                    ? new CompositionIssueOperationTarget(operation)
                    : origin is not null ? new CompositionIssueOutputNameTokenTarget(origin.TokenId) : null;
            Add(occurrences, identity, origin?.Cause ?? reference, reference, issue.Severity,
                new CompositionIssueNamingDetail(issue), locations, target);
        }
    }

    /// <summary>Whether a recorded naming admission belongs to this scope; a name without one has no scope to compare.</summary>
    internal static bool MatchesNamingScope(CompositionIssueSnapshotIdentity identity, CompositionOutputNamePreview naming)
    {
        return naming.OutputNaming?.Admission is not { } admission ||
            (admission.RouteId == identity.RouteId && admission.AuthoringRevision == identity.Revision.Value &&
             admission.ResolutionToken == identity.Publication?.Value);
    }

    private static void AddSystem(
        Dictionary<CompositionIssueCauseRef, CompositionIssueOccurrence> occurrences,
        CompositionIssueSnapshotIdentity identity,
        SystemInformationSnapshot? system)
    {
        foreach (ActionableSystemDiagnostic diagnostic in system?.ActiveDiagnostics ?? [])
        {
            if (!diagnostic.AppliesToWorkflow(identity.WorkflowId))
            {
                continue;
            }
            string severity = diagnostic.Severity switch
            {
                SystemDiagnosticSeverity.Warning => CompositionIssueSeverity.Warning,
                SystemDiagnosticSeverity.Blocking => CompositionIssueSeverity.Error,
                _ => throw new ArgumentOutOfRangeException(nameof(system)),
            };
            CompositionIssueCauseRef cause = new(CompositionIssueSource.SystemDiagnostic,
                diagnostic.Code, diagnostic.Category.ToString());
            Add(occurrences, identity, cause, cause, severity, new CompositionIssueSystemDetail(diagnostic), [], null);
        }
    }

    private static void Add(
        Dictionary<CompositionIssueCauseRef, CompositionIssueOccurrence> occurrences,
        CompositionIssueSnapshotIdentity identity,
        CompositionIssueCauseRef cause,
        CompositionIssueCauseRef reference,
        string severity,
        CompositionIssueDetail detail,
        IReadOnlyList<CompositionIssueLocation> locations,
        CompositionIssueNavigationTarget? target)
    {
        _ = occurrences.TryGetValue(cause, out CompositionIssueOccurrence? existing);
        // Readiness owns the refusal; the referenced producer owns the finding's severity.
        bool referencesOwner = detail is CompositionIssueBlockerDetail && cause.Source != CompositionIssueSource.Capability;
        if (existing is not null && existing.Severity != severity && !referencesOwner)
        {
            throw new InvalidOperationException("Owners disagree on the terminal severity of the same issue cause.");
        }
        CompositionIssueReference contribution = new(reference, severity, detail, locations);
        occurrences[cause] = new CompositionIssueOccurrence(new CompositionIssueOccurrenceId(identity, cause),
            existing?.Severity ?? severity,
            [.. (existing?.References ?? []).Append(contribution)], existing?.NavigationTarget ?? target);
    }

    private static void ValidateIdentity(CompositionIssueSnapshotIdentity identity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(identity.WorkflowId);
        if (!Enum.IsDefined(identity.Stage) ||
            (identity.Stage == CompositionIssueStage.Authoring ? identity.RunId is not null : string.IsNullOrWhiteSpace(identity.RunId)) ||
            (identity.Publication is { } publication && string.IsNullOrWhiteSpace(publication.Value)))
        {
            throw new ArgumentException("Issue identity requires a defined stage and its exact run/publication scope.", nameof(identity));
        }
    }
}
