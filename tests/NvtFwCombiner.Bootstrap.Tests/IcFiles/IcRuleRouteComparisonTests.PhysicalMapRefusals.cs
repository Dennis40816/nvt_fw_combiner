// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Preserves shared IC physical-map refusals for unmatched capacities.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs physical-map safety cases through the shared IC fixture.</summary>
    public sealed partial class Group04
    {
        /// <summary>Unmatched physical capacities keep their complete MissingFact refusal for every consuming workflow.</summary>
        [Theory]
        [InlineData("NT51925", ExperienceIds.StandardMerge, "nt51925-common-fw-256k")]
        [InlineData("NT51925", ExperienceIds.CtrlRamReplace, "nt51925-ctrlram-fw200-single-tp-work-192k")]
        [InlineData("NT51929", ExperienceIds.AbMerge, "nt51929-ab-merge-512k")]
        public void PhysicalMapUnmatchedCapacityKeepsOriginalRefusal(string icId, string workflow, string mapVariant)
        {
            ArgumentNullException.ThrowIfNull(icId);
            ArgumentNullException.ThrowIfNull(workflow);
            ArgumentNullException.ThrowIfNull(mapVariant);
            CapabilityRouteIdentity identity = Comparison.Products.Policy.Routes.First(route =>
                route.Identity.IcId == icId && route.Identity.WorkflowId == workflow &&
                route.Identity.MapVariant == mapVariant).Identity;
            IcPublishedRoute row = Assert.Single(Comparison.Products.Catalog.PublishedRoutes, route => route.RouteId == identity.RouteId);
            IcCatalogSelectionDeclaration declaration = row.Publication.Selections[0];
            IcBuiltInFirmwareRouteCompilation compiler = new(Comparison.Products.DynamicSource);
            IcRuleSelection selected = compiler.SelectDynamicDeclaration(identity, declaration, declaration.Facts, out _).Require();
            IcRuleSelection unmatched = selected with
            {
                Layout = selected.Layout with
                {
                    Size = selected.Layout.Size with { Length = checked(selected.Layout.Size.Length!.Value + 1) },
                },
            };
            CapabilityRouteIdentity physicalIdentity = new(icId, workflow, identity.IcCountVariant,
                IcBuiltInFirmwareRouteCompilation.DeclaredLayoutMapId(identity, selected));

            BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap> actual =
                compiler.ReadDynamicPhysicalFacts(physicalIdentity, unmatched, [], null);

            BuiltInFirmwareSourceRefusal refusal = Assert.IsType<
                BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>.Refused>(actual).Refusal;
            const string fact = "Dynamic.Physical.CapturedMetadata.Rejected.NoMatchingMap";
            BuiltInFirmwareSourceRefusal expected = new(BuiltInFirmwareSourceRefusalKind.MissingFact, fact);
            // Compare every value: record equality includes ImmutableArray backing identity, and issues are reference types.
            Assert.Equivalent(expected, refusal, strict: true);
            // The shared comparer reads public properties; retain all internal refusal fields explicitly.
            Assert.Empty(refusal.CompilationIssues);
            Assert.Null(refusal.CatalogIssue);
            Assert.Empty(refusal.MetadataItems);
            Assert.Null(refusal.PlanBindingRefusal);
            Assert.Equivalent(
                new CompositionIssue(CapabilityCatalogIssueCodes.RouteUnavailable, "MissingFact: " + fact),
                Assert.Single(actual.GetIssues()), strict: true);
        }
    }
}
