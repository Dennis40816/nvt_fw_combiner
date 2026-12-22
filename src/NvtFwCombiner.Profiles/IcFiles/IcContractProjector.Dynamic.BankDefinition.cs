// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using static NvtFwCombiner.Profiles.IcFiles.IcDocument;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcContractProjector
{
    internal static ImmutableArray<string> ReadAdditionalDeliveryKinds(YamlNode layout)
    {
        if (Optional(layout, "additional-deliveries") is not { } node)
        {
            return default;
        }
        ImmutableArray<string> kinds = Strings(layout, "additional-deliveries");
        return kinds.Length > 1 || kinds.Any(static kind => kind != CompiledAdditionalDelivery.AbAFlashCodeKind)
            ? throw Error(node, IcFileErrorCode.InvalidField, "Layout.AdditionalDeliveries") : kinds;
    }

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
        V2CompilationContext context, CompiledOutputNamingRequirement naming, bool additionalFlashCodeEnabled)
    {
        if (!selection.Plan.Traits.IsAb || !naming.IsAbFlashCode)
        {
            return [];
        }
        IcPhysicalMapCompilationContext physical = (IcPhysicalMapCompilationContext)context;
        string? namedRegionId = !selection.Layout.AdditionalDeliveryKinds.IsDefault &&
            selection.Layout.AdditionalDeliveryKinds.Contains(CompiledAdditionalDelivery.AbAFlashCodeKind) ? "a-bank" : null;
        CompiledAdditionalDelivery[] deliveries = AbAdditionalDeliveryCompiler.Create(
            physical.Geometry.Regions, physical.CapacityBytes, namedRegionId, additionalFlashCodeEnabled,
            selection.Layout.AdditionalDeliveryFill);
        ImmutableArray<string> required = !additionalFlashCodeEnabled ? [] : selection.Layout.AdditionalDeliveryKinds.IsDefault
            ? [CompiledAdditionalDelivery.AbAFlashCodeKind] : selection.Layout.AdditionalDeliveryKinds;
        return deliveries.Select(static delivery => delivery.Kind).SequenceEqual(required, StringComparer.Ordinal)
            ? deliveries : throw NamingError(selection.Plan.Mark, "Profile.Ab/AdditionalDeliveries");
    }
}
