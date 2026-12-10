// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using Xunit.Sdk;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Proves that the cross-source comparison rejects differences without its own-source checks.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group07
    {
        /// <summary>Accepted LDC offers remain exact for all Standard maps and the native AB route.</summary>
        [Theory]
        [InlineData(ExperienceIds.StandardMerge, "nt51951-standard-merge-256k")]
        [InlineData(ExperienceIds.StandardMerge, "nt51951-standard-merge-512k")]
        [InlineData(ExperienceIds.StandardMerge, "nt51951-standard-merge-1024k")]
        [InlineData(ExperienceIds.AbMerge, "nt51951-ab-merge-1024k")]
        public void DeliveredInspectionLdcOffersRejectChangedMembership(string workflow, string map)
        {
            ArgumentNullException.ThrowIfNull(workflow);
            ArgumentNullException.ThrowIfNull(map);
            CapabilityRouteIdentity identity = new("NT51951", workflow, "selector-free", map);
            CanonicalCapabilityCompilationContract v2 = Comparison.Products.LoadDynamicPublication(identity).CompilationContract;
            CanonicalCapabilityCompilationContract ic = Comparison.Products.DynamicSource.ReadDynamicRoute(identity).Require().CompilationContract;
            if (workflow == ExperienceIds.AbMerge)
            {
                // ADR 0090, 2026-12-09: DP AB plus the optional native LDC AB image are public offers.
                Assert.Equal<string>(["dp-ab-input", "ldc-input"], ic.OfferedSelectionGroupMemberSlotIds.Order(StringComparer.Ordinal));
            }
            string[] unoffered = [.. ic.SemanticBindingIds.Except(ic.OfferedSelectionGroupMemberSlotIds, StringComparer.Ordinal)];
            string[] changedUnoffered = unoffered.Contains("ldc-input", StringComparer.Ordinal)
                ? [.. unoffered.Except(["ldc-input"], StringComparer.Ordinal)] : [.. unoffered, "ldc-input"];
            CanonicalCapabilityCompilationContract changed = new(ic.ProfileId, ic.ProfileVersion,
                ic.TrustedDefinitionSha256, ic.AllowedMapVariantIds, ic.CompilerSemanticId, ic.SemanticBindingIds,
                ic.AllowsLogicalOutput, ic.DeclaredLogicalFamilyId, changedUnoffered)
            {
                IcSourceTree = ic.IcSourceTree,
            };
            Comparison.AssertInspectionCompilationContracts(identity, v2, ic);

            _ = Assert.ThrowsAny<XunitException>(() => Comparison.AssertInspectionCompilationContracts(identity, v2, changed));
        }

        /// <summary>Every source-independent contract field and binding remains part of parity.</summary>
        [Theory]
        [InlineData("profile", false)]
        [InlineData("profile", true)]
        [InlineData("version", false)]
        [InlineData("version", true)]
        [InlineData("maps", false)]
        [InlineData("maps", true)]
        [InlineData("compiler", false)]
        [InlineData("compiler", true)]
        [InlineData("offered", false)]
        [InlineData("offered", true)]
        [InlineData("logical-output", false)]
        [InlineData("logical-output", true)]
        [InlineData("declared-family", false)]
        [InlineData("declared-family", true)]
        [InlineData("missing-binding", false)]
        [InlineData("missing-binding", true)]
        [InlineData("extra-binding", false)]
        [InlineData("extra-binding", true)]
        [InlineData("postbuild-binding", false)]
        [InlineData("postbuild-binding", true)]
        [InlineData("report-binding", false)]
        [InlineData("report-binding", true)]
        public void DeliveredInspectionParityRejectsIndependentContractChanges(string change, bool changeIc)
        {
            ArgumentNullException.ThrowIfNull(change);
            CapabilityRouteIdentity identity = Comparison.DeliveredReportMetadataIdentity("NT51926");
            CanonicalCapabilityCompilationContract v2 = Comparison.Products.LoadDynamicPublication(identity).CompilationContract;
            CanonicalCapabilityCompilationContract ic = Comparison.Products.DynamicSource.ReadDynamicRoute(identity).Require().CompilationContract;
            CanonicalCapabilityCompilationContract changed = ChangeInspectionContract(changeIc ? ic : v2, change);
            Comparison.AssertInspectionContractParity(identity, v2, ic);

            _ = Assert.ThrowsAny<XunitException>(() => Comparison.AssertInspectionContractParity(identity,
                changeIc ? v2 : changed, changeIc ? changed : ic));
        }

        /// <summary>Source-dependent bindings also fail when their complete values disagree with their owners.</summary>
        [Theory]
        [InlineData("report-metadata-bundle:", false)]
        [InlineData("report-metadata-bundle:", true)]
        [InlineData("runtime-source-tree:", true)]
        public void DeliveredInspectionParityRejectsChangedSourceBindings(string prefix, bool changeIc)
        {
            ArgumentNullException.ThrowIfNull(prefix);
            CapabilityRouteIdentity identity = Comparison.DeliveredReportMetadataIdentity("NT51926");
            CanonicalCapabilityCompilationContract v2 = Comparison.Products.LoadDynamicPublication(identity).CompilationContract;
            CanonicalCapabilityCompilationContract ic = Comparison.Products.DynamicSource.ReadDynamicRoute(identity).Require().CompilationContract;
            CanonicalCapabilityCompilationContract original = changeIc ? ic : v2;
            string binding = Assert.Single(original.SemanticBindingIds, value => value.StartsWith(prefix, StringComparison.Ordinal));
            CanonicalCapabilityCompilationContract changed = original.WithSemanticBindings(
                [.. original.SemanticBindingIds.Except([binding], StringComparer.Ordinal), binding + "-changed"]);

            _ = Assert.ThrowsAny<XunitException>(() => Comparison.AssertInspectionContractParity(identity,
                changeIc ? v2 : changed, changeIc ? changed : ic));
        }

        /// <summary>IC-only composite tuples are required in full by cross-source inspection parity.</summary>
        [Theory]
        [InlineData("bank-definition:")]
        [InlineData("bank-variant:")]
        [InlineData("memory-layout-context-bundle:")]
        public void DeliveredInspectionParityRejectsChangedBankBindings(string prefix)
        {
            ArgumentNullException.ThrowIfNull(prefix);
            CapabilityRouteIdentity identity = Comparison.Products.Policy.Routes.First(route =>
                route.Identity.IcId == "NT51950" && Comparison.Products.FindBankDefinition(route.Identity.RouteId) is not null).Identity;
            CanonicalCapabilityCompilationContract v2 = Comparison.Products.LoadDynamicPublication(identity).CompilationContract;
            CanonicalCapabilityCompilationContract ic = Comparison.Products.DynamicSource.ReadDynamicRoute(identity).Require().CompilationContract;
            string binding = ic.SemanticBindingIds.First(value => value.StartsWith(prefix, StringComparison.Ordinal));
            CanonicalCapabilityCompilationContract changed = ic.WithSemanticBindings(
                [.. ic.SemanticBindingIds.Except([binding], StringComparer.Ordinal), binding + "-changed"]);
            Comparison.AssertInspectionContractParity(identity, v2, ic);

            _ = Assert.ThrowsAny<XunitException>(() => Comparison.AssertInspectionContractParity(identity, v2, changed));
        }

        /// <summary>CtrlRAM metadata with a V2 source requires both the IC unit hash and an IC identity.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void DeliveredCtrlRamMetadataRejectsWrongHashOrMissingIcIdentity(bool wrongHash)
        {
            CapabilityRouteIdentity identity = Comparison.DeliveredReportMetadataIdentity("NT51926");
            MetadataPlanSourceIdentity source = Assert.IsType<MetadataPlanSourceIdentity>(
                Comparison.Products.FindCtrlRamDefinition(identity)?.Route.ReportMetadataPlan.SourceIdentity);
            string profile = Assert.IsType<string>(source.ProfileId);
            string version = Assert.IsType<string>(source.ProfileVersion);
            string unitHash = Comparison.Products.LoadIcUnitHash(identity.IcId);
            IcCompilationIdentity foreign = Assert.IsType<IcCompilationIdentity>(Comparison.Products.DynamicSource.ReadCompiledRoute(
                new CapabilityRouteIdentity("NT51923", ExperienceIds.StandardMerge, "selector-free", "nt51923-standard-merge-256k"))
                .Require().Composition.V2Details.Provenance.IcIdentity);
            Assert.NotEqual(unitHash, foreign.UnitH3);
            MetadataPlanSourceIdentity actualSource = wrongHash
                ? MetadataPlanSourceIdentity.ForIcSource(profile, version, foreign)
                : new MetadataPlanSourceIdentity(profile, version, unitHash);
            MetadataPlanDefinition expected = new([], source);
            MetadataPlanDefinition actual = new([], actualSource);

            _ = Assert.ThrowsAny<XunitException>(() => Comparison.AssertRouteMetadataEqual(identity, expected, actual));
        }
    }

    private static CanonicalCapabilityCompilationContract ChangeInspectionContract(
        CanonicalCapabilityCompilationContract original, string change)
    {
        string[] bindings = change switch
        {
            "missing-binding" => [.. original.SemanticBindingIds.Skip(1)],
            "extra-binding" => [.. original.SemanticBindingIds, "unexpected-binding"],
            "postbuild-binding" => [.. original.SemanticBindingIds.Select(static binding =>
                binding.StartsWith("postbuild-selector:", StringComparison.Ordinal) ? binding + "-changed" : binding)],
            "report-binding" => [.. original.SemanticBindingIds.Select(static binding =>
                binding.StartsWith("report-metadata-map:", StringComparison.Ordinal) ? binding + "-changed" : binding)],
            "declared-family" => [.. original.SemanticBindingIds, "family:unexpected-family"],
            _ => [.. original.SemanticBindingIds],
        };
        bool logical = change is "logical-output" or "declared-family";
        string compiler = logical ? CapabilityDefinitionFingerprint.LogicalOutputCompilerSemanticId
            : change == "compiler" ? CapabilityDefinitionFingerprint.MapBoundCompilerSemanticId : original.CompilerSemanticId;
        return new CanonicalCapabilityCompilationContract(
            change == "profile" ? original.ProfileId + "-changed" : original.ProfileId,
            change == "version" ? original.ProfileVersion + "-changed" : original.ProfileVersion,
            original.TrustedDefinitionSha256, change == "maps" ? ["unexpected-map"] : original.AllowedMapVariantIds,
            compiler, bindings, logical, change == "declared-family" ? "unexpected-family" : original.DeclaredLogicalFamilyId,
            change == "offered" ? [bindings[0]] : original.SemanticBindingIds.Except(original.OfferedSelectionGroupMemberSlotIds, StringComparer.Ordinal))
        {
            IcSourceTree = original.IcSourceTree,
        };
    }
}
