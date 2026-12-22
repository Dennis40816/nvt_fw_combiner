// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Domain.Composition;

/// <summary>Compilation purpose independent of bundle, profile and family identity.</summary>
public sealed record CompositionContextFacts
{
    internal CompositionContextFacts(V2CompilationContextKind kind, string modeId)
    {
        ClosedEnum.ThrowIfUndefined(kind, "Unknown compilation context kind.");
        Kind = kind;
        ModeId = RequiredValue.NotBlank(modeId);
    }

    /// <summary>Closed physical, logical or runtime-reference compilation purpose.</summary>
    public V2CompilationContextKind Kind { get; }

    /// <summary>Declared experience mode.</summary>
    public string ModeId { get; }
}
