// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    private BuiltInFirmwareSourceResult<CapabilityProfileSummary> CompleteDeclaredSummary(
        string icId, IcDisclosureSummaryReference reference, IcPublishedRoute route, IcRuleSelection selection,
        IcCompilationIdentity expected, CanonicalCapabilityDefinition[] products,
        IReadOnlyList<CanonicalDynamicCapabilityDefinition> dynamicDefinitions)
    {
        BuiltInFirmwareSourceResult<CanonicalMapSelectionPrerequisite?> prerequisite =
            Compilation.ReadDynamicMapPrerequisite(icId, reference.WorkflowId);
        if (prerequisite is BuiltInFirmwareSourceResult<CanonicalMapSelectionPrerequisite?>.Refused prerequisiteRefused)
        {
            return new BuiltInFirmwareSourceResult<CapabilityProfileSummary>.Refused(prerequisiteRefused.Refusal);
        }
        // As in V2, a source envelope keeps only a Standard Merge summary declaration-only.
        bool declarationOnly = prerequisite.Require() is not null ||
            (reference.WorkflowId == ExperienceIds.StandardMerge && selection.Layout.SourceEnvelope is not null);
        if (reference.DeclarationOnly != declarationOnly)
        {
            return Missing<CapabilityProfileSummary>("Disclosure.ProfileSummaryDeclarations.Kind");
        }
        string mapId = IcBuiltInFirmwareRouteCompilation.DeclaredLayoutMapId(
            new(icId, reference.WorkflowId, route.Publication.Axes.IcCountVariant, route.Publication.Axes.MapVariant), selection);
        CanonicalDynamicCapabilityDefinition[] dynamicProducts = [.. dynamicDefinitions.Where(definition =>
            definition.Identity.RouteId == reference.RouteId &&
            definition.CompilationContract.ProfileId == reference.ProfileId &&
            route.Profiles.Any(profile => profile.ProfileId == reference.ProfileId &&
                profile.ProfileVersion == definition.CompilationContract.ProfileVersion) &&
            definition.CompilationContract.TrustedDefinitionSha256 == expected.Receipt.UnitH3 &&
            definition.CompilationContract.IcSourceTree == expected.Receipt.Tree &&
            definition.CompilationContract.AllowedMapVariantIds.Contains(mapId, StringComparer.Ordinal))];
        if (products.Length + dynamicProducts.Length != 1)
        {
            return Missing<CapabilityProfileSummary>("Disclosure.SummaryCompilation");
        }
        if (reference.DeclarationOnly)
        {
            IcFileResult<CompiledOutputNamingRequirement> naming = IcContractProjector.ProjectNaming(selection);
            if (selection.Contract is not { } contract || naming is not IcFileResult<CompiledOutputNamingRequirement>.Success named)
            {
                return Missing<CapabilityProfileSummary>("Disclosure.ProfileSummaryDeclarations");
            }
            IcPublishedProfile profile = route.Profiles.First(profile => profile.ProfileId == reference.ProfileId);
            // Preserve declared optional slots; an executable plan forces active slots to required.
            return new BuiltInFirmwareSourceResult<CapabilityProfileSummary>.Available(
                CapabilityProfileSummaryProjection.FromDeclaration(reference.ProfileId, icId, CompositionKind.Merge,
                    contract.Inputs, contract.Bindings.Select(static binding => (SpaceId: binding.Definition.AddressSpaceId, binding.Definition.SlotId)),
                    named.Value.FileNameTemplate, profile.IcNumberInputMode));
        }
        CompiledComposition composition;
        if (products is [CanonicalCapabilityDefinition product])
        {
            composition = product.CompiledComposition;
        }
        else
        {
            BuiltInFirmwareSourceResult<CanonicalCompiledRoute> compiled = Compilation.CompileMapBoundPublication(
                dynamicProducts[0].Identity, null, [], null, mapId, null, declarationOnly: true);
            if (compiled is BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused refused)
            {
                return new BuiltInFirmwareSourceResult<CapabilityProfileSummary>.Refused(refused.Refusal);
            }
            composition = compiled.Require().Composition;
            if (composition.V2Details.Provenance.Context.IcIdentity != expected)
            {
                return Missing<CapabilityProfileSummary>("Disclosure.SummaryCompilation");
            }
        }
        return new BuiltInFirmwareSourceResult<CapabilityProfileSummary>.Available(
            CapabilityProfileSummaryProjection.FromCompiled(composition,
                reference.ProfileId, icId, composition.V2Details.CompositionKind));
    }
}
