// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

internal sealed record BoundInputs(
    IReadOnlyDictionary<string, byte[]> InputBytes,
    IReadOnlyList<InputArtifactSummary> InputSummaries,
    IReadOnlyList<CompositionIssue> Issues,
    IReadOnlyList<CompositionIssue> AdvisoryIssues,
    IReadOnlyList<InputLoadValidationEvaluation> InputLoadValidations,
    IReadOnlyList<InputFinding> Findings);

// Where one input issue is. The report also publishes it as a diagnostic when it carries evidence.
internal sealed record InputFinding(CompositionIssue Issue, string SlotId, string AddressSpaceId,
    ByteRange? SourceRange, InputDiagnosticEvidence? Diagnostic = null)
{
    internal CompositionOutputNameIssueCause Cause =>
        CompositionOutputNameIssueCause.FromInput(Issue, SlotId, AddressSpaceId, SourceRange);
}

internal sealed record InputLoadValidationEvaluation(
    ValidationRunSummary Summary,
    CompositionIssue? Issue,
    InputDiagnosticEvidence? DiagnosticEvidence);
