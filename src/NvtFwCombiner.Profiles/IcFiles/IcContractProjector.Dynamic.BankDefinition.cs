// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcContractProjector
{
    internal static string ProjectBankDefinitionFingerprint(IcCompilationIdentity identity,
        IcPublishedProfile layoutProfile, IcPhysicalMapCompilationContext layout,
        IcPublishedProfile localProfile, IcPhysicalMapCompilationContext local,
        ByteRange localRange, BankReferenceFinalizationKind finalizationKind)
    {
        return CompiledComposition.CalculateIcBankDefinitionFingerprint(identity,
            new IcBankDefinitionSource(layoutProfile.ProfileId, layoutProfile.ProfileVersion, layout),
            new IcBankDefinitionSource(localProfile.ProfileId, localProfile.ProfileVersion, local), localRange, finalizationKind);
    }
}
