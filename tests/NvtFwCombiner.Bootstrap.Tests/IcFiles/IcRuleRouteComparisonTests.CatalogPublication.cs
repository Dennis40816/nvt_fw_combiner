// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks IC publication before capability fingerprint admission or V2 comparison.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group02
    {
        /// <summary>Every dynamic route in the canonical IC catalog must publish without a refusal.</summary>
        [Fact]
        public void EveryCanonicalIcDynamicRoutePublishesWithoutCapabilityPins()
        {
            IcBuiltInFirmwareRouteCompilation compiler = new(Comparison.Products.DynamicSource);
            CapabilityRouteIdentity[] identities = [.. Comparison.Products.Catalog.PublishedRoutes.Select(static route =>
            {
                IcCatalogRouteAxes axes = route.Publication.Axes;
                return new CapabilityRouteIdentity(axes.IcId, axes.WorkflowId, axes.IcCountVariant, axes.MapVariant);
            }).Where(compiler.IsRuntimeDynamic)];

            Assert.NotEmpty(identities);
            Assert.All(identities, identity =>
            {
                BuiltInFirmwareSourceResult<CanonicalDynamicRoute> result = Comparison.Products.DynamicSource.ReadDynamicRoute(identity);

                Assert.True(result is BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Available,
                    $"{identity.RouteId} | {result}");
            });
        }

        /// <summary>An excluded optional group publishes the fullest contract even when the narrower selection comes first.</summary>
        [Fact]
        public void MapBoundPublicationRetainsTheFullestSelectionRegardlessOfOrder()
        {
            (CapabilityRouteIdentity identity, IcPublishedRoute row, IcRuleSelection[] catalog, FirmwareFamilyResolutionDefinition family) =
                Comparison.MapBoundPublicationCase("NT51951", ExperienceIds.AbMerge);
            IcRuleSelection[] selections = [catalog[0], Comparison.WithoutOptionalLdc(catalog[0]), catalog[1]];
            string hash = Comparison.Products.LoadIcUnitHash(identity.IcId);

            CanonicalDynamicRoute original = Comparison.Products.DynamicSource.ProjectMapBoundPublication(
                identity, row.Profiles[0], selections, family, hash).Require();
            CanonicalDynamicRoute reordered = Comparison.Products.DynamicSource.ProjectMapBoundPublication(
                identity, row.Profiles[0], [selections[1], selections[2], selections[0]], family, hash).Require();

            Assert.Equal(["dp-ab-input", "ldc-input"], original.CompilationContract.SemanticBindingIds);
            Assert.Equal(original.CompilationContract.SemanticBindingIds, reordered.CompilationContract.SemanticBindingIds);
            Assert.Equal(original.CapabilityFingerprint, reordered.CapabilityFingerprint);
        }

        /// <summary>Missing groups require both zero minimum and excluded inputs; shared group definitions remain exact.</summary>
        [Theory]
        [InlineData(0, true, "none")]
        [InlineData(1, false, "none")]
        [InlineData(0, false, "maximum")]
        [InlineData(0, false, "minimum")]
        [InlineData(0, false, "members")]
        [InlineData(0, false, "absent")]
        public void MapBoundPublicationRejectsUnjustifiedGroupDifferences(int minimum, bool offersInput, string sharedGroupDrift)
        {
            (CapabilityRouteIdentity identity, IcPublishedRoute row, IcRuleSelection[] selections, FirmwareFamilyResolutionDefinition family) =
                Comparison.MapBoundPublicationCase("NT51951", ExperienceIds.AbMerge);
            IcRuleSelection narrowSelection = Comparison.WithoutOptionalLdc(selections[0]);
            IcViewContract common = Assert.IsType<IcViewContract>(selections[0].Contract);
            IcViewContract narrow = Assert.IsType<IcViewContract>(narrowSelection.Contract);
            IcInputGroup optional = Assert.Single(common.Groups, static group => group.Definition.GroupId == "ldc-selection");
            IcInputGroup changedGroup = optional with
            {
                Definition = new InputSelectionGroupDefinition(optional.Definition.GroupId, optional.Definition.MemberSlotIds,
                    minimum, optional.Definition.MaximumSelected),
            };
            IcRuleSelection[] changed =
            [
                selections[0] with { Contract = common with { Groups = [.. common.Groups.Where(group => group != optional), changedGroup] } },
                narrowSelection with
                {
                    Binding = sharedGroupDrift == "absent" ? narrowSelection.Binding with
                    {
                        Variants = [.. narrowSelection.Binding.Variants.Select(variant => variant with
                        {
                            Cases = [.. variant.Cases.Select(item => item with { When = new IcWhen([.. item.When.Conditions.Where(static condition =>
                                condition is not WhenCondition<IcFactValue>.Absent { FactId: "ldc-input" })]) })],
                        })],
                    } : narrowSelection.Binding,
                    Contract = narrow with
                    {
                        Inputs = offersInput ? [.. narrow.Inputs, common.Inputs.First(static input => input.SlotId == "ldc-input")] : narrow.Inputs,
                        Groups = sharedGroupDrift is "maximum" or "minimum" or "members" ? [.. narrow.Groups.Select(group => group with
                        {
                            Definition = new InputSelectionGroupDefinition(group.Definition.GroupId,
                                sharedGroupDrift == "members" ? ["tp-a-input"] : group.Definition.MemberSlotIds,
                                sharedGroupDrift == "minimum" ? 1 : 0, sharedGroupDrift == "maximum" ? 0 : 1),
                        })] : narrow.Groups,
                    },
                },
            ];

            BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused>(
                Comparison.Products.DynamicSource.ProjectMapBoundPublication(identity, row.Profiles[0], changed, family, Comparison.Products.LoadIcUnitHash(identity.IcId))).Refusal;

            Assert.Equal("Dynamic.MapBound.SelectionBindings", refusal.Fact);
        }

        /// <summary>The common 1024k bank layout has exactly one function-open default, with DP selected and LDC absent.</summary>
        [Fact]
        public void CommonBankLayoutDefaultResolvesExactlyOneDeclaration()
        {
            (CapabilityRouteIdentity identity, IcPublishedRoute row, IcRuleSelection[] _, FirmwareFamilyResolutionDefinition _) =
                Comparison.MapBoundPublicationCase("NT51951", ExperienceIds.AbMerge);
            CapabilityRouteIdentity bank = new(identity.IcId, ExperienceIds.CtrlRamReplace, "1-ic", identity.MapVariant);

            IcCatalogSelectionDeclaration declaration = Assert.Single(Comparison.Products.DynamicSource.FindDynamicBankLayoutDeclarations(bank, row));

            Assert.Same(row.Publication.Selections[0], declaration);
            Assert.Equal(LdcAbLayout, declaration.LayoutId);
            Assert.Contains("dp-ab-input", declaration.Facts.Keys);
            Assert.DoesNotContain("ldc-input", declaration.Facts.Keys);
        }

        /// <summary>Explicit LDC selection still fails before runtime compilation; publication does not admit new input plans.</summary>
        [Fact]
        public void MapBoundRuntimeStillRefusesExplicitLdcSelection()
        {
            Comparison.AssertPublicAbLdcRefusal();
        }
    }
}
