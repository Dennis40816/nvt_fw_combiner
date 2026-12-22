// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Use-case stage; authoring findings never acquire a previous run's identity.</summary>
public enum CompositionIssueStage
{
    /// <summary>Current authoring and check-time facts.</summary>
    Authoring,
    /// <summary>One Preview's facts.</summary>
    Preview,
    /// <summary>One Build's facts.</summary>
    Build,
}

/// <summary>Complete scope of one issue publication; no display text participates in equality.</summary>
public sealed record CompositionIssueSnapshotIdentity(
    string WorkflowId,
    string? RouteId,
    AuthoringRevision Revision,
    ResolutionToken? Publication,
    CompositionIssueStage Stage,
    string? RunId = null);

/// <summary>Canonical producer of a cause or a reference to it.</summary>
public enum CompositionIssueSource
{
    /// <summary>Check-time action availability.</summary>
    Capability,
    /// <summary>Per-slot inspection or prerequisite.</summary>
    Input,
    /// <summary>General occupancy and resource admission.</summary>
    GeneralAdmission,
    /// <summary>Automatic output naming.</summary>
    OutputNaming,
    /// <summary>Active current-session system diagnostic.</summary>
    SystemDiagnostic,
    /// <summary>Owner-decoded TP SVN anomaly.</summary>
    TpSvn,
    /// <summary>Application classification of free merge and Saved Rule user facts.</summary>
    UserRule,
}

/// <summary>Stable producer-local cause; subject and variant are typed-owner identifiers, never messages.</summary>
public sealed record CompositionIssueCauseRef(
    CompositionIssueSource Source,
    string Code,
    string SubjectId,
    string Variant = "",
    CompositionIssueLocation? Location = null);

/// <summary>Stable occurrence within an exact scope, independent of collection order and translation.</summary>
public sealed record CompositionIssueOccurrenceId(
    CompositionIssueSnapshotIdentity SnapshotIdentity,
    CompositionIssueCauseRef Cause);

/// <summary>Same code, terminal severity and owner cause variant; locations never collapse into the key.</summary>
public sealed record CompositionIssueGroupKey(string Code, string Severity, string CauseVariant);

/// <summary>Known location facts only. Ranges retain their source/output coordinate kind.</summary>
public sealed record CompositionIssueLocation
{
    /// <summary>Creates one location without resolving, translating or inventing coordinates.</summary>
    public CompositionIssueLocation(
        string? addressSpaceId = null,
        string? slotId = null,
        string? mappingId = null,
        string? operationId = null,
        ByteRange? sourceRange = null,
        ByteRange? outputRange = null,
        string? regionId = null,
        MemoryLayoutOutputWriteKey? outputWriteKey = null)
    {
        if (addressSpaceId is null && slotId is null && mappingId is null && operationId is null && regionId is null && outputWriteKey is null)
        {
            throw new ArgumentException("An issue location requires at least one owner-published identity.");
        }
        if ((sourceRange is not null || outputRange is not null) &&
            string.IsNullOrWhiteSpace(addressSpaceId))
        {
            throw new ArgumentException("Issue ranges require their owner's address space.", nameof(addressSpaceId));
        }
        if (sourceRange is not null && outputRange is not null)
        {
            throw new ArgumentException("Source and output coordinates require separate locations.", nameof(outputRange));
        }
        if (sourceRange is { Length: <= 0 } || outputRange is { Length: <= 0 })
        {
            throw new ArgumentException("Issue ranges must be non-empty half-open ranges.");
        }
        AddressSpaceId = addressSpaceId;
        SlotId = slotId;
        MappingId = mappingId;
        OperationId = operationId;
        SourceRange = sourceRange;
        OutputRange = outputRange;
        RegionId = regionId;
        OutputWriteKey = outputWriteKey;
    }

    /// <summary>Owner-published space, or absent when unknown.</summary>
    public string? AddressSpaceId { get; }
    /// <summary>Compiler-owned input slot.</summary>
    public string? SlotId { get; }
    /// <summary>Stable authored mapping.</summary>
    public string? MappingId { get; }
    /// <summary>Owner-published operation.</summary>
    public string? OperationId { get; }
    /// <summary>Half-open source coordinates only.</summary>
    public ByteRange? SourceRange { get; }
    /// <summary>Half-open output coordinates only; source coordinates are never substituted.</summary>
    public ByteRange? OutputRange { get; }
    /// <summary>Canonical region when explicitly published.</summary>
    public string? RegionId { get; }
    /// <summary>Exact declared source/output relation in this publication's MemoryLayoutSnapshot.OutputWrites.</summary>
    public MemoryLayoutOutputWriteKey? OutputWriteKey { get; }
}

/// <summary>Transient action refusal, kept outside terminal occurrences and severity groups.</summary>
public enum CompositionIssuePendingKind
{
    /// <summary>Required input or selection is absent.</summary>
    RequiredInput,
    /// <summary>Inspection is still running.</summary>
    InspectionRunning,
    /// <summary>Current runtime dependency readiness has not completed.</summary>
    RuntimeRefresh,
    /// <summary>A run is in progress.</summary>
    RunInProgress,
}

/// <summary>One typed pending reason; it has no error or warning severity.</summary>
public sealed record CompositionIssuePendingReason(
    CompositionIssuePendingKind Kind,
    CompositionIssueCauseRef Cause,
    string? Message = null,
    CompositionIssueNavigationTarget? NavigationTarget = null);

/// <summary>One cause with all producer references, locations and unformatted owner details.</summary>
public sealed class CompositionIssueOccurrence
{
    internal CompositionIssueOccurrence(
        CompositionIssueOccurrenceId occurrenceId,
        string severity,
        IReadOnlyList<CompositionIssueReference> references,
        CompositionIssueNavigationTarget? navigationTarget)
    {
        OccurrenceId = occurrenceId;
        Severity = severity;
        References = CompositionSummaryValue.ReadOnlySnapshot(references, nameof(references));
        NavigationTarget = navigationTarget;
    }

    /// <summary>Scope and canonical cause of this occurrence.</summary>
    public CompositionIssueOccurrenceId OccurrenceId { get; }
    /// <summary>Terminal severity copied from the semantic owner.</summary>
    public string Severity { get; }
    /// <summary>References from every surface that reports this same cause.</summary>
    public IReadOnlyList<CompositionIssueCauseRef> CauseRefs => Array.AsReadOnly(
        References.Select(static reference => reference.Cause).Prepend(OccurrenceId.Cause).Distinct().ToArray());
    /// <summary>Each reporting surface's detail and locations remain paired.</summary>
    public IReadOnlyList<CompositionIssueReference> References { get; }
    /// <summary>Only known typed locations, without inferred output geometry.</summary>
    public IReadOnlyList<CompositionIssueLocation> Locations => Array.AsReadOnly(
        References.SelectMany(static reference => reference.Locations).Distinct().ToArray());
    /// <summary>Facts retained per occurrence for later Presentation formatting.</summary>
    public IReadOnlyList<CompositionIssueDetail> Details => Array.AsReadOnly(
        References.Select(static reference => reference.Detail).Distinct().ToArray());
    /// <summary>Known typed destination, or absent when no owner supplies one.</summary>
    public CompositionIssueNavigationTarget? NavigationTarget { get; }
    /// <summary>Grouping never discards the occurrence's own details or locations.</summary>
    public CompositionIssueGroupKey GroupKey => new(
        OccurrenceId.Cause.Code, Severity, OccurrenceId.Cause.Variant);
}

/// <summary>Full membership of one group; Presentation computes its displayed count.</summary>
public sealed class CompositionIssueGroup
{
    internal CompositionIssueGroup(CompositionIssueGroupKey key, IReadOnlyList<CompositionIssueOccurrenceId> members)
    {
        Key = key;
        Members = CompositionSummaryValue.ReadOnlySnapshot(members, nameof(members));
    }

    /// <summary>Code, severity and cause variant shared by all members.</summary>
    public CompositionIssueGroupKey Key { get; }
    /// <summary>Every distinct occurrence, in snapshot order.</summary>
    public IReadOnlyList<CompositionIssueOccurrenceId> Members { get; }
}

/// <summary>One immutable Application issue publication, with transient reasons kept separately.</summary>
public sealed class CompositionIssueSnapshot : DiagnosticPublication
{
    internal CompositionIssueSnapshot(
        CompositionIssueSnapshotIdentity identity,
        IReadOnlyList<CompositionIssueOccurrence> occurrences,
        IReadOnlyList<CompositionIssuePendingReason> pendingReasons)
    {
        Identity = identity;
        Occurrences = CompositionSummaryValue.ReadOnlySnapshot(occurrences, nameof(occurrences));
        PendingReasons = CompositionSummaryValue.ReadOnlySnapshot(pendingReasons, nameof(pendingReasons));
    }

    /// <summary>Exact workflow, route, revision, publication and run stage.</summary>
    public CompositionIssueSnapshotIdentity Identity { get; }
    /// <summary>One occurrence per canonical cause.</summary>
    public IReadOnlyList<CompositionIssueOccurrence> Occurrences { get; }
    /// <summary>Counts distinct terminal warning occurrences in this publication.</summary>
    public int WarningOccurrenceCount => Occurrences.Count(static occurrence =>
        occurrence.Severity == CompositionIssueSeverity.Warning);
    /// <summary>Pending reasons do not contribute terminal occurrences.</summary>
    public IReadOnlyList<CompositionIssuePendingReason> PendingReasons { get; }
    /// <summary>Complete group membership derived only from this publication.</summary>
    public IReadOnlyList<CompositionIssueGroup> Groups => Array.AsReadOnly(
        Occurrences.GroupBy(static occurrence => occurrence.GroupKey)
            .Select(static group => new CompositionIssueGroup(
                group.Key, [.. group.Select(static occurrence => occurrence.OccurrenceId)]))
            .ToArray());
    /// <summary>Error and warning groups; a specific input error already explains the generic execution refusal.</summary>
    public IReadOnlyList<CompositionIssueGroup> ListedGroups
    {
        get
        {
            bool blockedInput = Occurrences.Any(static occurrence => occurrence.Severity == CompositionIssueSeverity.Error &&
                occurrence.Details.OfType<CompositionIssueInputDetail>().Any());
            return [.. Groups.Where(group => group.Key.Severity is CompositionIssueSeverity.Error or CompositionIssueSeverity.Warning &&
                !(blockedInput && Occurrences.Where(occurrence => occurrence.GroupKey == group.Key).All(static occurrence =>
                    occurrence.Details.All(static detail => detail is CompositionIssueBlockerDetail
                    { Blocker.Code: CapabilityActionReadinessIssueCodes.ExecutionNotAdmitted }))))];
        }
    }

    /// <summary>Returns the unique occurrence for a cause reference, or null when absent or ambiguous.</summary>
    public CompositionIssueOccurrenceId? FindOccurrence(CompositionIssueCauseRef causeRef)
    {
        ArgumentNullException.ThrowIfNull(causeRef);
        CompositionIssueOccurrenceId? match = null;
        foreach (CompositionIssueOccurrence occurrence in Occurrences)
        {
            if (!occurrence.CauseRefs.Contains(causeRef))
            {
                continue;
            }
            if (match is not null)
            {
                return null;
            }
            match = occurrence.OccurrenceId;
        }
        return match;
    }
}
