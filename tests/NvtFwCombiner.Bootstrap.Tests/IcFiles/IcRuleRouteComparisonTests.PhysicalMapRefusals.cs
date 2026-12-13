// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Preserves shared physical-map refusals outside the Standard Common FW diagnostic projection.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group04
    {
        /// <summary>A missing physical declaration is distinguishable from map resolution without parsing refusal text.</summary>
        [Fact]
        public void MissingPhysicalCapacityDoesNotProduceMapResolution()
        {
            CapabilityRouteIdentity identity = Comparison.PinnedReferenceIdentity();
            (_, IcRuleSelection selected, _) = Comparison.PinnedReferenceRequest(Comparison.Products.DynamicSource, identity);
            IcRuleSelection missing = selected with
            {
                Layout = selected.Layout with
                {
                    Size = selected.Layout.Size with { Length = null },
                },
            };
            IcBuiltInFirmwareRouteCompilation compiler = new(Comparison.Products.DynamicSource);

            BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap> actual =
                compiler.ReadDynamicPhysicalFacts(identity, missing, [], null, out FirmwareMapResolutionResult? mapResolution);

            BuiltInFirmwareSourceRefusal refusal = Assert.IsType<
                BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>.Refused>(actual).Refusal;
            BuiltInFirmwareSourceRefusal expected = new(BuiltInFirmwareSourceRefusalKind.MissingFact,
                "Dynamic.Physical.DeclaredMapOwnerAndCapture");
            Assert.Null(mapResolution);
            Assert.Empty(refusal.CompilationIssues);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected, refusal, "Physical.Refusal"));
        }

        /// <summary>Unmatched physical capacities keep their complete MissingFact refusal for every consuming workflow.</summary>
        [Theory]
        [InlineData("NT51925", ExperienceIds.StandardMerge, "nt51925-common-fw-256k")]
        [InlineData("NT51925", ExperienceIds.CtrlRamReplace, "nt51925-ctrlram-fw200-single-tp-work-192k")]
        [InlineData("NT51929", ExperienceIds.AbMerge, "nt51929-ab-merge-512k")]
        [InlineData("NT51926", ExperienceIds.GeneralReplace, "nt51926-general-replace-full-flash-256k")]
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
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected, refusal, "Physical.Refusal"));
            // The shared comparer reads public properties; retain all internal refusal fields explicitly.
            Assert.Empty(refusal.CompilationIssues);
            Assert.Null(refusal.CatalogIssue);
            Assert.Empty(refusal.MetadataItems);
            Assert.Null(refusal.PlanBindingRefusal);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(
                new CompositionIssue(CapabilityCatalogIssueCodes.RouteUnavailable, "MissingFact: " + fact),
                Assert.Single(actual.GetIssues()), "Physical.Issue"));
        }

        /// <summary>CtrlRAM's declaration-only metadata consumer still resolves without capturing reference bytes.</summary>
        [Theory]
        [InlineData("NT51925")]
        [InlineData("NT51929")]
        public void CtrlRamDeclaredEndFlagWithoutCaptureStillMatchesV2(string icId)
        {
            ArgumentNullException.ThrowIfNull(icId);
            V2BuiltInFirmwareSource v2 = new();
            BuiltInFirmwareSourceResult<FirmwareNvtEndFlagResolution> expected = v2.ReadCtrlRamBaseNvtEndFlag(icId);

            BuiltInFirmwareSourceResult<FirmwareNvtEndFlagResolution> actual =
                Comparison.Products.DynamicSource.ReadCtrlRamBaseNvtEndFlag(icId);

            _ = Assert.IsType<BuiltInFirmwareSourceResult<FirmwareNvtEndFlagResolution>.Available>(expected);
            _ = Assert.IsType<BuiltInFirmwareSourceResult<FirmwareNvtEndFlagResolution>.Available>(actual);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected, actual, "CtrlRam.BaseNvtEndFlag"));
        }

        /// <summary>The fixed NT51926 declaration coexists with the successful retained V2 compatibility read.</summary>
        [Fact]
        public void Nt51926DeclaredEndFlagRetainsV2CompatibilityRead()
        {
            FirmwareNvtEndFlagResolution retained = new V2BuiltInFirmwareSource().ReadCtrlRamBaseNvtEndFlag("NT51926").Require();
            FirmwareNvtEndFlagResolution current = Comparison.Products.DynamicSource.ReadCtrlRamBaseNvtEndFlag("NT51926").Require();

            Assert.True(retained.UsesLegacyCompatibilityRead);
            FirmwareNvtEndFlag flag = Assert.IsType<FirmwareNvtEndFlag>(current.EndFlag);
            Assert.Equal(new FirmwareAddressedRange("flash", new ByteRange(0x3BFFC, 4)), flag.Position);
            Assert.Equal(new FirmwareAddressedRange("flash", new ByteRange(0, 0x3C000)), flag.TouchRange);
        }
    }
}
