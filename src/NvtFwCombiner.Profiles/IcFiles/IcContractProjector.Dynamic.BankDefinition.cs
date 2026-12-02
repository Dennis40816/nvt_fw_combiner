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

    private static CompiledAdditionalDelivery[] ProjectDynamicDeliveries(IcRuleSelection selection,
        IcPublishedProfile profile, V2CompilationContext context, CompiledOutputNamingRequirement naming)
    {
        if (selection.Plan.Kind != ExperienceIds.AbMerge)
        {
            return [];
        }
        if (profile.Ab is null || context is not IcPhysicalMapCompilationContext physical)
        {
            throw NamingError(selection.Plan.Mark, "Profile.Ab/AdditionalDeliveries");
        }
        if (naming.RendererKind != CompiledOutputNameRendererKind.AbCodeV1)
        {
            return [];
        }
        CompiledAdditionalDelivery[] deliveries = AbAdditionalDeliveryCompiler.Create(physical.Geometry.Regions, physical.CapacityBytes);
        return deliveries.Length == 0 ? throw NamingError(selection.Plan.Mark, "Profile.Ab/AdditionalDeliveries") : deliveries;
    }
}
