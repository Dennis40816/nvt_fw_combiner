// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.V2;

/// <summary>Closed result of lowering an admitted V2 declaration into one atomic composition artifact.</summary>
internal sealed class V2CompositionPlanCompileResult
{
    private readonly CompositionIssue[] _issues;

    private V2CompositionPlanCompileResult(CompiledComposition? compiledComposition, IEnumerable<CompositionIssue> issues)
    {
        _issues =
        [
            .. ImmutableReferenceSnapshot.Create(
                    issues,
                    "V2 plan compilation requires either one artifact or one or more issues.")
                .OrderBy(static issue => issue.Code, StringComparer.Ordinal)
                .ThenBy(static issue => issue.Message, StringComparer.Ordinal)
                .ThenBy(static issue => issue.OperationId, StringComparer.Ordinal),
        ];
        if ((compiledComposition is null) != (_issues.Length != 0))
        {
            throw new ArgumentException("V2 plan compilation requires either one artifact or one or more issues.", nameof(issues));
        }

        CompiledComposition = compiledComposition;
        Issues = Array.AsReadOnly(_issues);
    }

    /// <summary>One complete V2 artifact when all supported declarations compiled.</summary>
    internal CompiledComposition? CompiledComposition { get; }

    /// <summary>Deterministic unsupported or incomplete declaration diagnostics.</summary>
    internal IReadOnlyList<CompositionIssue> Issues { get; }

    /// <summary>True only when lowering produced one atomic plan artifact.</summary>
    internal bool IsCompiled => CompiledComposition is not null;

    internal static V2CompositionPlanCompileResult Succeeded(CompiledComposition compiledComposition)
    {
        ArgumentNullException.ThrowIfNull(compiledComposition);
        return new V2CompositionPlanCompileResult(compiledComposition, []);
    }

    internal static V2CompositionPlanCompileResult Failed(IEnumerable<CompositionIssue> issues)
    {
        return new V2CompositionPlanCompileResult(compiledComposition: null, issues);
    }
}
