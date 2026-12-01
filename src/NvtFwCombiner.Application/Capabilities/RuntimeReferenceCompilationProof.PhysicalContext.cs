// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Capabilities;

public sealed partial class RuntimeReferenceCompilationProof
{
    private static IPhysicalCompilationContext RequireRuntimeReferenceContext(CompiledComposition composition, string? refusalMessage = null)
    {
        return composition.V2Details.Provenance.Context is IPhysicalCompilationContext { BankReference: null } physical &&
            composition.V2Details.Provenance.Context.ContractFacts.Kind == V2CompilationContextKind.RuntimeReferenceReplace
                ? physical
                : throw new ArgumentException(refusalMessage ??
                    "A runtime-reference proof requires an exact runtime-reference compilation.", nameof(composition));
    }
}
