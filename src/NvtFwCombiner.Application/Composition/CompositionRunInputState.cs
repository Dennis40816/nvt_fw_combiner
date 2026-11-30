// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

internal sealed record BoundInputs(
    IReadOnlyDictionary<string, byte[]> InputBytes,
    IReadOnlyList<InputArtifactSummary> InputSummaries,
    IReadOnlyList<CompositionIssue> Issues,
    IReadOnlyList<CompositionIssue> AdvisoryIssues,
    IReadOnlyList<InputLoadValidationEvaluation> InputLoadValidations,
    IReadOnlyList<InputDiagnosticIssue> InputDiagnosticIssues,
    IReadOnlyList<CompositionOutputNameIssueCause> IssueCauses);

internal sealed record InputDiagnosticIssue(
    string SlotId,
    CompositionIssue Issue,
    InputDiagnosticEvidence Evidence);

internal sealed record InputLoadValidationEvaluation(
    ValidationRunSummary Summary,
    CompositionIssue? Issue,
    InputDiagnosticEvidence? DiagnosticEvidence);
