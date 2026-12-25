// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.InputInspection;

/// <summary>Path-free occurrence identity within one slot, independent of list position or message text.</summary>
/// <param name="SlotId">The authoring slot that owns the finding.</param>
/// <param name="AddressSpaceId">The input address space that was inspected.</param>
/// <param name="IssueCode">The stable issue code.</param>
/// <param name="SourceRange">The source range the finding is about, when it has one.</param>
/// <param name="SubjectId">
/// What the finding is about inside the slot: the validation rule id for a range finding, the
/// inspection operation id or else the address space for a finding the inspection adds as primary, and the slot id
/// for advisories and unreadable sources. Use it only as part of the identity, not as a typed reference.
/// </param>
public sealed record CompiledInputArtifactFindingIdentity(
    string SlotId,
    string AddressSpaceId,
    string IssueCode,
    ByteRange? SourceRange,
    string? SubjectId);

/// <summary>One evaluated diagnostic; an inspection result names at most one of its findings as primary.</summary>
public sealed record CompiledInputArtifactInspectionFinding(
    CompiledInputArtifactFindingIdentity Identity,
    string Severity,
    CompiledInputArtifactInspectionNextAction NextAction,
    InputDiagnosticEvidence? DiagnosticEvidence,
    CompositionIssue? Issue = null)
{
    /// <summary>Observed primary version relation, retained by its admission owner.</summary>
    public FirmwareVersionComplementEvidence? VersionComplement { get; init; }

    /// <summary>Retains one producer issue and its exact source evidence without changing admission.</summary>
    public static CompiledInputArtifactInspectionFinding FromIssue(
        CompositionIssue issue, string slotId, string addressSpaceId, InputDiagnosticEvidence? evidence = null)
    {
        ArgumentNullException.ThrowIfNull(issue);
        return new(new(slotId, addressSpaceId, issue.Code, evidence?.SourceRange, issue.OperationId),
            issue.Severity, CompiledInputArtifactInspectionNextAction.SelectCompatibleInput, evidence, issue);
    }

    /// <summary>Projects only the source coordinates published by this finding's owner.</summary>
    public CompositionIssueLocation ToLocation(string? operationId = null)
    {
        return new(DiagnosticEvidence?.AddressSpaceId ?? Identity.AddressSpaceId,
            Identity.SlotId, operationId: operationId ?? Issue?.OperationId, sourceRange: Identity.SourceRange);
    }

    internal static CompiledInputArtifactInspectionFinding FromInspection(
        CompiledInputArtifactInspectionResult inspection, string issueCode, string severity,
        CompiledInputArtifactInspectionNextAction nextAction)
    {
        return new CompiledInputArtifactInspectionFinding(
            new CompiledInputArtifactFindingIdentity(
                inspection.SlotId,
                inspection.AddressSpaceId,
                issueCode,
                inspection.DiagnosticEvidence?.SourceRange ??
                    (inspection.AdmissionIssue is null ? inspection.IgnoredTrailingRange : null),
                inspection.IssueOperationId ?? inspection.AdmissionIssue?.OperationId ?? inspection.AddressSpaceId),
            severity,
            nextAction,
            inspection.DiagnosticEvidence,
            inspection.AdmissionIssue);
    }

    /// <summary>Whether this finding has the evidence and operation that the inspection names.</summary>
    internal bool CarriesDetailOf(CompiledInputArtifactInspectionResult inspection)
    {
        string? operationId = inspection.IssueOperationId ?? inspection.AdmissionIssue?.OperationId;
        return DiagnosticEvidence == inspection.DiagnosticEvidence &&
            (Issue is { } issue ? issue.OperationId == operationId :
                Identity.SubjectId == (operationId ?? inspection.AddressSpaceId));
    }
}

/// <summary>Two decoded input bytes and their absolute source addresses.</summary>
public sealed record FirmwareVersionComplementEvidence(byte Version, byte Complement, long VersionAddress, long ComplementAddress)
{
    /// <summary>Complement computed from the observed version.</summary>
    public byte ExpectedComplement => unchecked((byte)~Version);
}
