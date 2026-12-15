// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises the source producer rather than treating plan equality as complete composition parity.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    // ADR 0087/0088 permit actual IC source identity, never receipt-as-compilation
    // identity or a normalized-away semantic contract difference.
    private static readonly ImmutableArray<string> DynamicIdentityDifferences =
    [
        "CompilationFingerprint", "Provenance.Bundle", "Provenance.ProfileEntry", "Provenance.IcIdentity",
        "Provenance.DefinitionContentHash", "Context.FamilyId", "Context.FamilyVersion", "Context.FamilyContentHash",
        "Physical.BankReference.DefinitionContentHash", // Requires the positive bank identity check in the shared physical traversal.
        "Publication.CompilationContract.TrustedDefinitionSha256",
        "Publication.SemanticBindingIds.report-metadata-bundle", "Publication.SemanticBindingIds.memory-layout-context-bundle",
        "Publication.SemanticBindingIds.bank-definition", "Publication.MemoryLayoutContext.TrustedDefinitionSha256",
    ];

    /// <summary>Enumerates every declared General Merge route from the existing canonical inventory.</summary>
    public static TheoryData<string> CanonicalGeneralMergeRoutes()
    {
        TheoryData<string> cases = [];
        foreach (IcRuleInventoryRoute route in IcRuleRouteComparisonFixture.LoadRoutes()
            .Where(static route => route.Workflow == ExperienceIds.GeneralMerge))
        {
            cases.Add(route.RouteId);
        }
        return cases;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group06
    {
        /// <summary>The complete logical composition equals V2 apart from the pinned source identities.</summary>
        [Theory]
        [MemberData(nameof(CanonicalGeneralMergeRoutes), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void CanonicalGeneralMergeProducesCompleteComposition(string routeId)
        {
            CapabilityRouteIdentity identity = Comparison.Products.Policy.Routes.First(route => route.Identity.RouteId == routeId).Identity;
            IcPublishedRoute row = Comparison.Products.Catalog.PublishedRoutes.First(route => route.RouteId == routeId);
            IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);
            long capacity = checked((long)Assert.IsType<IcFileResult<ulong>.Success>(HexRangeParser.ParseUnsigned(
                declaration.Facts["setting.requested-output-length"].Text, new SourceMark(1, 1))).Value);
            ExplicitMapping mapping = GeneralMapping(ExplicitMappingOperationKind.CopyRange, new ByteRange(0, 2));
            V2LogicalOutputCompileRequest request = new(new GeneralMergeOutputInitializer(capacity),
                [new V2ExplicitMappingInputBinding("source-1", "source", 2)], [mapping]);
            CompiledComposition expected = Assert.IsType<CompiledComposition>(Comparison.CompileGeneralMergeProduct(identity.IcId, capacity, mapping).CompiledComposition);

            CompiledComposition actual = Comparison.Products.DynamicSource.Compilation.CompileLogicalOutput(identity, declaration, request).Require();

            List<PlanDifference> differences = [.. NeutralPlanComparison.Compare(expected.Plan, actual.Plan)];
            AddGeneralCompositionDifferences(expected, actual, differences);
            Assert.True(differences.Count == 0, routeId + " | " + string.Join("; ", differences.Select(static difference =>
                difference.Path + ": expected=" + difference.Expected + ", actual=" + difference.Actual)));
            Assert.NotEqual(expected.CompilationFingerprint, actual.CompilationFingerprint);
            BuiltInIcTreeCapture capture = BuiltInIcTreeSource.Instance.Capture().Capture ?? throw new InvalidOperationException("No admitted capture.");
            Assert.Equal(capture.UnitHashes[identity.IcId], actual.V2Details.Provenance.DefinitionContentHash);
            Assert.NotNull(actual.V2Details.Provenance.IcIdentity);
            Assert.Null(expected.V2Details.Provenance.IcIdentity);
            _ = Assert.Throws<InvalidOperationException>(() => actual.V2Details.Provenance.ResolvedMap);
            _ = Assert.Throws<CompilationContextRefusalException>(() => actual.V2Details.Provenance.PhysicalContext);
            Comparison.CapturedOutput.WriteLine("Allowed source identity differences: " + string.Join(", ", DynamicIdentityDifferences));
        }

        /// <summary>Changing a request-owned initializer cannot reuse the canonical executable-plan pin.</summary>
        [Theory]
        [InlineData(8, 0x00)]
        [InlineData(4, 0xA5)]
        [InlineData(4, 0xFF)]
        public void ChangedLogicalPlanCannotReuseCanonicalBinding(int capacity, byte fillByte)
        {
            IcPublishedRoute row = Comparison.Products.Catalog.PublishedRoutes.First(static route => route.Publication.Axes.WorkflowId == ExperienceIds.GeneralMerge);
            CapabilityRouteIdentity identity = Comparison.Products.Policy.Routes.First(route => route.Identity.RouteId == row.RouteId).Identity;
            IcCatalogSelectionDeclaration declaration = Assert.Single(row.Publication.Selections);
            ExplicitMapping mapping = GeneralMapping(ExplicitMappingOperationKind.CopyRange, new ByteRange(0, 2));
            V2LogicalOutputCompileRequest request = new(new GeneralMergeOutputInitializer(capacity, fillByte),
                [new V2ExplicitMappingInputBinding("source-1", "source", 2)], [mapping]);

            BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(
                Comparison.Products.DynamicSource.Compilation.CompileLogicalOutput(identity, declaration, request)).Refusal;

            Assert.Equal(IcPublishedPlanRefusalKind.FingerprintMismatch,
                Assert.IsType<IcPublishedPlanRefusal>(refusal.PlanBindingRefusal).Kind);
        }

        /// <summary>A declaration from another source cannot be admitted through a matching route name.</summary>
        [Fact]
        public void ForeignLogicalDeclarationIsRefusedBeforeCompilation()
        {
            IcPublishedRoute row = Comparison.Products.Catalog.PublishedRoutes.First(static route => route.Publication.Axes.WorkflowId == ExperienceIds.GeneralMerge);
            CapabilityRouteIdentity identity = Comparison.Products.Policy.Routes.First(route => route.Identity.RouteId == row.RouteId).Identity;
            IcCatalogSelectionDeclaration foreign = Assert.Single(row.Publication.Selections) with { SourcePath = "ic/foreign.yaml" };
            V2LogicalOutputCompileRequest request = new(new GeneralMergeOutputInitializer(4),
                [new V2ExplicitMappingInputBinding("source-1", "source", 2)],
                [GeneralMapping(ExplicitMappingOperationKind.CopyRange, new ByteRange(0, 2))]);

            BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CompiledComposition>.Refused>(
                Comparison.Products.DynamicSource.Compilation.CompileLogicalOutput(identity, foreign, request)).Refusal;

            Assert.Equal("Dynamic.ExactPublishedSelection", refusal.Fact);
        }
    }

    private static void AddGeneralCompositionDifferences(CompiledComposition expected, CompiledComposition actual,
        List<PlanDifference> differences)
    {
        V2CompiledCompositionDetails left = expected.V2Details;
        V2CompiledCompositionDetails right = actual.V2Details;
        (string Field, object? Expected, object? Actual)[] fields =
        [
            ("Eligibility", expected.Eligibility, actual.Eligibility),
            ("CapabilityFingerprint", expected.CapabilityFingerprint, actual.CapabilityFingerprint),
            ("ProfileId", left.ProfileId, right.ProfileId), ("ProfileVersion", left.ProfileVersion, right.ProfileVersion),
            ("ExperienceId", left.ExperienceId, right.ExperienceId), ("CompositionKind", left.CompositionKind, right.CompositionKind),
            ("InputContract", left.InputContract, right.InputContract),
            ("RegionAccessContract", left.RegionAccessContract, right.RegionAccessContract),
            ("OutputNamingRequirement", left.OutputNamingRequirement, right.OutputNamingRequirement),
            ("IcNumberInputMode", left.IcNumberInputMode, right.IcNumberInputMode),
            ("AdditionalDeliveries", left.AdditionalDeliveries, right.AdditionalDeliveries), ("Ab", left.Ab, right.Ab),
            ("Context.ContractFacts", left.Provenance.Context.ContractFacts, right.Provenance.Context.ContractFacts),
            ("Promotion", left.Provenance.Promotion, right.Provenance.Promotion),
            ("ProfileEvidenceRefs", left.Provenance.ProfileEvidenceRefs, right.Provenance.ProfileEvidenceRefs),
            ("Validations", left.Provenance.ValidationRequirements, right.Provenance.ValidationRequirements),
            ("RequiredCapabilities", left.Provenance.RequiredCapabilities, right.Provenance.RequiredCapabilities),
        ];
        foreach ((string field, object? expectedValue, object? actualValue) in fields)
        {
            differences.AddRange(IcContractStructuralComparer.AllDifferences(expectedValue, actualValue, field));
        }
    }
}
