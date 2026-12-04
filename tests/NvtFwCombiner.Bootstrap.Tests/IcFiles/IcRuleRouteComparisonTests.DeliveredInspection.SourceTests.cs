// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using Xunit.Sdk;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Guards complete source-owned inspection shapes without normalizing identities.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {
        /// <summary>An IC report plan compares with its own source while its family-only accessor refuses authority.</summary>
        [Fact]
        public void DeliveredInspectionMetadataComparesTheCompleteIcSource()
        {
            CanonicalCtrlRamDefinition definition = Assert.IsType<CanonicalCtrlRamDefinition>(
                Comparison.Products.FindCtrlRamDefinition(Comparison.DeliveredReportMetadataIdentity("NT51926")));
            MetadataPlanDefinition metadata = Comparison.Products.DynamicSource.ReadCtrlRamRoute(
                Comparison.Products.DynamicSource.ReadPostbuildProfile(definition.Route.Key.PostbuildProcessorId)
                    .Require().ResolvePlan(definition.Selector, 1), definition.Map.CapacityBytes).Require().ReportMetadataPlan;
            Assert.NotEmpty(metadata.Entries);
            _ = Assert.Throws<CompilationContextRefusalException>(() => metadata.Entries[0].FamilyDefinition);

            AssertSourceOwnedInspectionMetadata(metadata, metadata);

            MetadataPlanDefinition changed = new([], metadata.SourceIdentity);
            _ = Assert.ThrowsAny<XunitException>(() => AssertSourceOwnedInspectionMetadata(metadata, changed));
        }

        /// <summary>Ordinary and composite publications retain both complete owner-produced contracts.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void DeliveredInspectionContractsMatchEachCompleteSource(bool bank)
        {
            CapabilityRouteIdentity identity = Comparison.Products.Policy.Routes.First(route =>
                route.Identity.WorkflowId == ExperienceIds.CtrlRamReplace && route.Identity.IcId == "NT51950" &&
                (Comparison.Products.FindBankDefinition(route.Identity.RouteId) is not null) == bank).Identity;
            CanonicalCapabilityCompilationContract v2 = Comparison.Products.LoadDynamicPublication(identity).CompilationContract;
            CanonicalCapabilityCompilationContract ic = Comparison.Products.DynamicSource.ReadDynamicRoute(identity).Require().CompilationContract;

            Comparison.AssertInspectionCompilationContracts(identity, v2, ic);
        }

        /// <summary>Neither source may substitute, lose or add a semantic binding in delivered inspection.</summary>
        [Theory]
        [InlineData("report-metadata-bundle:", false)]
        [InlineData("report-metadata-bundle:", true)]
        [InlineData("report-metadata-profile:", false)]
        [InlineData("report-metadata-profile:", true)]
        [InlineData("report-metadata-slot:", false)]
        [InlineData("report-metadata-slot:", true)]
        [InlineData("report-metadata-map:", false)]
        [InlineData("report-metadata-map:", true)]
        [InlineData("postbuild-plan:", false)]
        [InlineData("postbuild-plan:", true)]
        [InlineData("postbuild-selector:", false)]
        [InlineData("postbuild-selector:", true)]
        [InlineData("runtime-source-tree:", true)]
        [InlineData("missing", false)]
        [InlineData("missing", true)]
        [InlineData("additional", false)]
        [InlineData("additional", true)]
        public void DeliveredInspectionContractsRejectChangedBindings(string change, bool changeIc)
        {
            ArgumentNullException.ThrowIfNull(change);
            CapabilityRouteIdentity identity = Comparison.DeliveredReportMetadataIdentity("NT51926");
            CanonicalCapabilityCompilationContract v2 = Comparison.Products.LoadDynamicPublication(identity).CompilationContract;
            CanonicalCapabilityCompilationContract ic = Comparison.Products.DynamicSource.ReadDynamicRoute(identity).Require().CompilationContract;
            CanonicalCapabilityCompilationContract original = changeIc ? ic : v2;
            Comparison.AssertInspectionCompilationContracts(identity, v2, ic);
            string[] bindings = change switch
            {
                "missing" => [.. original.SemanticBindingIds.Skip(1)],
                "additional" => [.. original.SemanticBindingIds, "unexpected-binding"],
                _ => [.. original.SemanticBindingIds.Select(binding => binding.StartsWith(change, StringComparison.Ordinal)
                    ? binding + "-changed" : binding)],
            };
            Assert.NotEqual(original.SemanticBindingIds, bindings);
            CanonicalCapabilityCompilationContract changed = WithBankPublicationBindings(original, bindings);

            _ = Assert.ThrowsAny<XunitException>(() => Comparison.AssertInspectionCompilationContracts(identity,
                changeIc ? v2 : changed, changeIc ? changed : ic));
        }

        /// <summary>Empty metadata is valid only as the complete empty owner shape; no source field is ignored.</summary>
        [Theory]
        [InlineData("foreign-source")]
        [InlineData("missing-entries")]
        [InlineData("missing-source")]
        [InlineData("unexpected-plan")]
        [InlineData("unexpected-source")]
        public void DeliveredInspectionMetadataRejectsChangedShape(string change)
        {
            ArgumentNullException.ThrowIfNull(change);
            MetadataPlanDefinition declared = Assert.IsType<CanonicalCtrlRamDefinition>(
                Comparison.Products.FindCtrlRamDefinition(Comparison.DeliveredReportMetadataIdentity("NT51926"))).Route.ReportMetadataPlan;
            MetadataPlanDefinition foreign = Assert.IsType<CanonicalCtrlRamDefinition>(
                Comparison.Products.FindCtrlRamDefinition(Comparison.DeliveredReportMetadataIdentity("NT51923"))).Route.ReportMetadataPlan;
            Assert.NotEmpty(declared.Entries);
            Assert.NotEqual(declared.SourceIdentity, foreign.SourceIdentity);
            MetadataPlanDefinition expected = change.StartsWith("unexpected", StringComparison.Ordinal)
                ? MetadataPlanDefinition.Empty : declared;
            MetadataPlanDefinition changed = change switch
            {
                "foreign-source" => new MetadataPlanDefinition(declared.Entries, foreign.SourceIdentity),
                "missing-entries" or "unexpected-source" => new MetadataPlanDefinition([], declared.SourceIdentity),
                "missing-source" => MetadataPlanDefinition.Empty,
                "unexpected-plan" => declared,
                _ => throw new ArgumentOutOfRangeException(nameof(change)),
            };
            AssertSourceOwnedInspectionMetadata(expected, expected);

            _ = Assert.ThrowsAny<XunitException>(() => AssertSourceOwnedInspectionMetadata(expected, changed));
        }
    }

    private CapabilityRouteIdentity DeliveredReportMetadataIdentity(string icId)
    {
        return products.Policy.Routes.First(route => route.Identity.IcId == icId &&
            route.Identity.WorkflowId == ExperienceIds.CtrlRamReplace && route.Identity.IcCountVariant == "1-ic" &&
            products.FindCtrlRamDefinition(route.Identity)?.Route.ReportMetadataMapId is not null).Identity;
    }
}
