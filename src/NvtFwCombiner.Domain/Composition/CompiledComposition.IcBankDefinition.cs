// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Domain.Composition;

// Definition-only inputs to the existing IC serializer. No captured bytes,
// executable composition, promotion or synthetic firmware identity is needed.
internal sealed record IcBankDefinitionSource(string ProfileId, string ProfileVersion, IcPhysicalMapCompilationContext Context)
{
    internal static IcBankDefinitionSource FromComposition(CompiledComposition composition)
    {
        return new(composition.V2Details.ProfileId, composition.V2Details.ProfileVersion,
            composition.V2Details.Provenance.Context as IcPhysicalMapCompilationContext ??
                throw new ArgumentException("An IC bank definition requires its IC physical source.", nameof(composition)));
    }
}
