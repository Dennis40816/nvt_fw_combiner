// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

/// <summary>Typed navigation vocabulary; adapters decide how to focus the destination.</summary>
public abstract record CompositionIssueNavigationTarget;
/// <summary>An input picker or input detail.</summary>
public sealed record CompositionIssueSlotTarget(string SlotId) : CompositionIssueNavigationTarget;
/// <summary>An authoring setting with an owner-published typed identity, independent of byte geometry.</summary>
public abstract record CompositionIssueSettingsTarget : CompositionIssueNavigationTarget;
/// <summary>An authored mapping row.</summary>
public sealed record CompositionIssueMappingTarget(string MappingId) : CompositionIssueSettingsTarget;
/// <summary>An output naming token, identified by its owner's token key rather than display text.</summary>
public sealed record CompositionIssueOutputNameTokenTarget(string TokenId) : CompositionIssueSettingsTarget;
/// <summary>An owner-published operation.</summary>
public sealed record CompositionIssueOperationTarget(string OperationId) : CompositionIssueNavigationTarget;
/// <summary>The existing readiness owner's corrective action.</summary>
public sealed record CompositionIssueReadinessTarget(
    CapabilityReadinessNextAction Action, string SubjectId) : CompositionIssueNavigationTarget;

/// <summary>Unformatted evidence from an existing semantic producer.</summary>
public abstract record CompositionIssueDetail;
/// <summary>One surface's unchanged severity and detail, paired with its own known locations.</summary>
public sealed record CompositionIssueReference
{
    internal CompositionIssueReference(CompositionIssueCauseRef cause, string severity,
        CompositionIssueDetail detail, IReadOnlyList<CompositionIssueLocation> locations)
    {
        Cause = cause;
        Severity = severity;
        Detail = detail;
        Locations = CompositionSummaryValue.ReadOnlySnapshot(locations, nameof(locations));
    }

    /// <summary>The surface that supplied this evidence.</summary>
    public CompositionIssueCauseRef Cause { get; }
    /// <summary>Severity published by that surface, independent of the canonical cause's severity.</summary>
    public string Severity { get; }
    /// <summary>Original unformatted owner evidence.</summary>
    public CompositionIssueDetail Detail { get; }
    /// <summary>Locations belonging to this detail only.</summary>
    public IReadOnlyList<CompositionIssueLocation> Locations { get; }
}

/// <summary>The original readiness blocker, including its unchanged code and action.</summary>
public sealed record CompositionIssueBlockerDetail(CapabilityActionBlocker Blocker) : CompositionIssueDetail;
/// <summary>Today's terminal inspection and corrective action; no firmware is inspected again.</summary>
public sealed record CompositionIssueInputDetail(
    CompiledInputArtifactInspectionResult? Inspection,
    CompiledInputArtifactInspectionNextAction NextAction) : CompositionIssueDetail;
/// <summary>The exact General admission issue, including all mapping members and intersection.</summary>
public sealed record CompositionIssueGeneralDetail(GeneralAuthoringAdmissionIssue Issue) : CompositionIssueDetail;
/// <summary>The original output naming issue.</summary>
public sealed record CompositionIssueNamingDetail(CompositionIssue Issue) : CompositionIssueDetail;
/// <summary>An active system diagnostic; activity history is never an issue source.</summary>
public sealed record CompositionIssueSystemDetail(ActionableSystemDiagnostic Diagnostic) : CompositionIssueDetail;
/// <summary>Owner-decoded raw bytes, flags, revision and anomaly.</summary>
public sealed record CompositionIssueTpSvnDetail(TpSvnObservation Observation) : CompositionIssueDetail;

/// <summary>Explicit source binding for an owner-decoded TP SVN observation.</summary>
/// <param name="Identity">The accepted authoring publication identity.</param>
/// <param name="SlotId">The inspected input slot.</param>
/// <param name="Observation">The original owner-decoded observation.</param>
/// <param name="RegionId">Optional unchanged CtrlRAM BankId. A range with a RegionId is a coordinate inside the bank; the UI must not use it to mark or find a place in the output layout.</param>
public sealed record CompositionIssueTpSvnInput(
    CompositionIssueSnapshotIdentity Identity,
    string SlotId,
    TpSvnObservation Observation,
    string? RegionId = null);

/// <summary>
/// Binds an owner result to its acquisition scope. Capture both together; never retag an old result
/// with a later snapshot identity. Owners without native scope require this explicit binding.
/// </summary>
public sealed record CompositionIssueScopedInput<T>(CompositionIssueSnapshotIdentity Identity, T Value)
    where T : class;

/// <summary>Owner-published correlation for one naming issue; issue identity is retained by reference.</summary>
public sealed record CompositionOutputNameIssueCause(
    CompositionIssue Issue,
    CompositionIssueCauseRef Cause,
    string TokenId,
    CompositionIssueLocation? Location = null)
{
    internal static CompositionOutputNameIssueCause FromInput(
        CompositionIssue issue, string slotId, string addressSpaceId, ByteRange? sourceRange = null)
    {
        CompositionIssueLocation location = new(addressSpaceId, slotId,
            operationId: issue.OperationId, sourceRange: sourceRange);
        return new CompositionOutputNameIssueCause(issue,
            new CompositionIssueCauseRef(CompositionIssueSource.Input, issue.Code, slotId, Location: location),
            issue.OperationId ?? addressSpaceId,
            location);
    }
}
