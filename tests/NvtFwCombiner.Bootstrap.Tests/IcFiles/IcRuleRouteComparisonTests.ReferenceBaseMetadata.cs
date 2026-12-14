// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.ProfileContract.Tests.IcFiles;
using NvtFwCombiner.Profiles.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Locks the metadata reads of IC bank publication independently of the narrowed declaration comparison.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {
        /// <summary>The published bank composition resolves only the same local structures as V2.</summary>
        [Theory]
        [MemberData(nameof(IcMetadataProjectionComparisonTests.ReferenceBaseLayoutCases), MemberType = typeof(IcMetadataProjectionComparisonTests))]
        public void ReferenceBasePublicationReadsOnlyLocalRequirements(string file, string layoutId, string mapId)
        {
            (IcPublishedRoute publication, IcCatalogSelectionDeclaration declaration, _) =
                IcMetadataComparisonFixture.ReferenceBaseSelections(Comparison.Products.Catalog, file, layoutId)[0];
            IcRuleSelection published = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(Comparison.Products.Catalog,
                publication.Publication.Axes.IcId, declaration.BindingId, declaration.Facts)).Value;
            (BankReplaceRouteBinding route, TrustedMapBoundProfileDeclaration local) =
                IcMetadataComparisonFixture.ReferenceBaseLocal(publication.RouteId);
            (V2RuntimeReferenceBankReplacePlan expected, IcBankReplaceCompileRequest request, ImmutableArray<PlanDifference> _) =
                Comparison.PrepareCanonicalBankComparison(Comparison.Products.Catalog, route.Identity, published, 0, false, out string blocker)
                    ?? throw new InvalidDataException(blocker);
            CompositionProfileDefinition profile = local.ProfileEntry.Profile;
            HashSet<string> required = MapResolutionAdmission.RequiredResolutionStructures(
                profile.MapBinding.RequiredMetadataStructureIds, profile.MetadataBindings.Select(static binding => binding.StructureId));

            CompiledComposition actual = Comparison.Products.DynamicSource.Compilation.CompileBankReplace(route.Identity, declaration, request).Require();

            IcPhysicalMapCompilationContext physical = Assert.IsType<IcPhysicalMapCompilationContext>(actual.V2Details.Provenance.Context);
            Assert.Equal(mapId, physical.MapId);
            Assert.Empty(physical.ResolvedMetadataStructures);
            FirmwareImageMap metadataMap = Assert.IsType<FirmwareImageMap>(physical.MetadataMap);
            FirmwareMapResolutionInputs metadataInputs = new(physical.MemberId, physical.ModeId, physical.CapacityBytes,
                physical.TopologySelection, [request.Reference]);
            FirmwareMetadataStructure[] outerDeclarations = [.. metadataMap.MetadataSetBindings
                .Where(binding => binding.EffectiveKey.MemberId == physical.MemberId)
                .SelectMany(static binding => binding.Value.Structures).DistinctBy(static structure => structure.StructureId)];
            Assert.NotEmpty(outerDeclarations);
            Assert.All(outerDeclarations, structure =>
            {
                ArgumentException error = Assert.Throws<ArgumentException>(() =>
                {
                    _ = FirmwareFamilyResolutionDefinition.ResolvePhysicalMetadataStructure(metadataMap, structure, metadataInputs);
                });
                Assert.Equal("inputs", error.ParamName);
            });
            Assert.NotNull(physical.BankReference);
            Assert.All(physical.BankReference.Banks, bank =>
            {
                IPhysicalCompilationContext context = Assert.IsType<IPhysicalCompilationContext>(
                    bank.LocalComposition.V2Details.Provenance.Context, exactMatch: false);
                V2RuntimeReferenceBankReplaceBinding baseline = Assert.Single(expected.Banks, item => item.BankInstanceId == bank.BankId);
                IReadOnlyList<FirmwareResolvedMetadataStructure> expectedStructures =
                    baseline.LocalComposition.V2Details.Provenance.ResolvedMap.ResolvedMetadataStructures;
                Assert.Equal(required.Order(StringComparer.Ordinal), context.ResolvedMetadataStructures
                    .Select(static structure => structure.StructureDefinition.StructureId).Order(StringComparer.Ordinal));
                Assert.All(context.ResolvedMetadataStructures, structure =>
                {
                    FirmwareResolvedMetadataStructure before = Assert.Single(expectedStructures,
                        item => item.StructureDefinition.StructureId == structure.StructureDefinition.StructureId);
                    Assert.Empty(IcMetadataStructuralComparer.Differences(before.StructureDefinition, structure.StructureDefinition));
                    Assert.Equal(before.LocatorOutcome.ResolvedRange, structure.LocatorOutcome.ResolvedRange);
                });
            });
        }

        /// <summary>SVN, primary config relocation and outer backup containment cannot influence bank compilation.</summary>
        [Theory]
        [MemberData(nameof(IcMetadataProjectionComparisonTests.ReferenceBaseBankCases), MemberType = typeof(IcMetadataProjectionComparisonTests))]
        public void ReferenceBaseCompilerDoesNotReadUnusedOuterMetadata(string file, string layoutId, string banks)
        {
            (IcPublishedRoute publication, _, IcRuleSelection selection) = Assert.Single(
                IcMetadataComparisonFixture.ReferenceBaseSelections(Comparison.Products.Catalog, file, layoutId),
                row => row.Selection.Facts["setting.banks"].Text == banks);
            (BankReplaceRouteBinding route, _) = IcMetadataComparisonFixture.ReferenceBaseLocal(publication.RouteId);
            (V2RuntimeReferenceBankReplacePlan expected, IcBankReplaceCompileRequest request, ImmutableArray<PlanDifference> _) =
                Comparison.PrepareCanonicalBankComparison(Comparison.Products.Catalog, route.Identity, selection, 0, false, out string blocker)
                    ?? throw new InvalidDataException(blocker);
            // Perfect bank admission reads the explicit header fields. All other
            // outer metadata is absent, including the entire B backup with its within.
            IcRuleSelection removed = selection with
            {
                Layout = selection.Layout with
                {
                    Fields = [.. selection.Layout.Fields.Where(static field => field.DefinitionId == "type-ab-tp-flash-header")],
                },
            };

            IcCompiledRulePlan actual = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
                IcRuleCompiler.Compile(Comparison.Products.Catalog, removed, request)).Value;

            Assert.NotEqual(selection.Layout.Fields.Length, removed.Layout.Fields.Length);
            Assert.Empty(NeutralPlanComparison.Compare(expected.Plan, actual.Plan));
            Assert.Empty(Comparison.CompareBankValidations(expected, actual));
        }
    }
}
