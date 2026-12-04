// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises AB envelope admission through the real map-bound dynamic adapter.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {
        /// <summary>Exact and longer DP captures retain the complete V2 plan, capacity and addressed writes.</summary>
        [Theory]
        [InlineData("NT51950", "nt51950-ab-merge-512k-ab-merge-banks", 0x80000)]
        [InlineData("NT51950", "nt51950-ab-merge-512k-ab-merge-banks", 0x80001)]
        [InlineData("NT51950", "nt51950-ab-merge-512k-ab-merge-banks", 0x100001)]
        [InlineData("NT51950", "nt51950-ab-merge-1024k-ab-merge-banks", 0x100000)]
        [InlineData("NT51950", "nt51950-ab-merge-1024k-ab-merge-banks", 0x100001)]
        [InlineData("NT51951", "nt51951-ab-merge-1024k-ab-merge-ic-count1-banks", 0x100000)]
        [InlineData("NT51951", "nt51951-ab-merge-1024k-ab-merge-ic-count1-banks", 0x100001)]
        public void MapBoundAbSourceEnvelopeMatchesV2Plan(string ic, string layout, int length)
        {
            ArgumentNullException.ThrowIfNull(ic);
            ArgumentNullException.ThrowIfNull(layout);
            (IcRuleCatalog _, IcRuleSelection rule) = Comparison.EnvelopeSelection(ic, layout);
            (IcRuleInventoryRoute route, IcRuleInventorySelection _) = InventorySelection(ic, layout);
            CapabilityRouteIdentity identity = Comparison.RouteIdentity(route.RouteId);
            CompiledComposition expected = Comparison.CompileSelectedAb(identity, rule, length);
            FirmwareArtifactPayload[] captures = [new FirmwareArtifactPayload("dp-ab-input", new byte[length])];
            string[] slots = [.. rule.Plan.UsesInputs.Where(rule.Facts.ContainsKey)];
            ICanonicalDynamicCompilationAdapter compiler = Comparison.Products.DynamicSource.CreateDynamicCompiler().Require();

            compiler.Compile(identity, length, captures, slots,
                out CompiledComposition? actual, out MetadataPlanDefinition? metadata,
                out IReadOnlyList<CompositionIssue> issues, expected.V2Details.Provenance.ResolvedMap.TopologySelection);

            Assert.Empty(issues);
            Assert.NotNull(actual);
            Assert.NotNull(metadata);
            // The shared comparer includes every operation's exact declared write ranges.
            Assert.Empty(NeutralPlanComparison.Compare(expected.Plan, actual.Plan));
            Assert.Equal(expected.Plan.OrderedOperations.Select(static operation => operation.Reason),
                actual.Plan.OrderedOperations.Select(static operation => operation.Reason));
            Assert.Equal(CompiledComposition.FingerprintRulePlan(expected.Plan), CompiledComposition.FingerprintRulePlan(actual.Plan));
            Assert.Equal(length, actual.Plan.OutputInitialization.Capacity);
            Comparison.Products.DynamicSource.ReadDynamicRoute(identity).Require().CompilationContract.ValidateCompilation(identity, actual, metadata, null);
        }

        /// <summary>Short sources and incomplete bank transport preserve the V2 rejection codes.</summary>
        [Theory]
        [InlineData("NT51950", "nt51950-ab-merge-512k-ab-merge-banks", 1)]
        [InlineData("NT51950", "nt51950-ab-merge-512k-ab-merge-banks", 0x7FFFF)]
        [InlineData("NT51950", "nt51950-ab-merge-1024k-ab-merge-banks", 1)]
        [InlineData("NT51950", "nt51950-ab-merge-1024k-ab-merge-banks", 0x80001)]
        [InlineData("NT51950", "nt51950-ab-merge-1024k-ab-merge-banks", 0xFFFFF)]
        [InlineData("NT51951", "nt51951-ab-merge-1024k-ab-merge-ic-count1-banks", 1)]
        [InlineData("NT51951", "nt51951-ab-merge-1024k-ab-merge-ic-count1-banks", 0xFFFFF)]
        public void MapBoundAbSourceEnvelopeRefusalMatchesV2(string ic, string layout, int length)
        {
            (IcRuleCatalog _, IcRuleSelection rule) = Comparison.EnvelopeSelection(ic, layout);
            (IcRuleInventoryRoute route, IcRuleInventorySelection _) = InventorySelection(ic, layout);
            CapabilityRouteIdentity identity = Comparison.RouteIdentity(route.RouteId);
            TopologySelection? topology = Comparison.CompileSelectedAb(identity, rule).V2Details.Provenance.ResolvedMap.TopologySelection;
            FirmwareArtifactPayload[] captures = [new FirmwareArtifactPayload("dp-ab-input", new byte[length])];
            string[] slots = [.. rule.Plan.UsesInputs.Where(rule.Facts.ContainsKey)];
            BuiltInV2DynamicCompilationAdapter expectedCompiler = new();
            ICanonicalDynamicCompilationAdapter actualCompiler = Comparison.Products.DynamicSource.CreateDynamicCompiler().Require();

            expectedCompiler.Compile(identity, length, captures, slots,
                out CompiledComposition? expected, out MetadataPlanDefinition? expectedMetadata,
                out IReadOnlyList<CompositionIssue> expectedIssues, topology);
            actualCompiler.Compile(identity, length, captures, slots,
                out CompiledComposition? actual, out MetadataPlanDefinition? actualMetadata,
                out IReadOnlyList<CompositionIssue> actualIssues, topology);

            Assert.Null(expected);
            Assert.Null(expectedMetadata);
            Assert.Null(actual);
            Assert.Null(actualMetadata);
            Assert.NotEmpty(expectedIssues);
            Assert.Equal(expectedIssues.Select(static issue => issue.Code).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal),
                actualIssues.Select(static issue => issue.Code).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
        }

        /// <summary>Envelope compilation retains the complete runtime hash after verifying the declared pin.</summary>
        [Theory]
        [InlineData("NT51950", "nt51950-ab-merge-512k-ab-merge-banks", 0x80001)]
        [InlineData("NT51950", "nt51950-ab-merge-1024k-ab-merge-banks", 0x100001)]
        [InlineData("NT51951", "nt51951-ab-merge-1024k-ab-merge-ic-count1-banks", 0x100001)]
        public void MapBoundAbSourceEnvelopeBindingRetainsRuntimeFingerprint(string ic, string layout, int length)
        {
            (IcRuleCatalog catalog, IcRuleSelection rule) = Comparison.EnvelopeSelection(ic, layout);
            (IcRuleInventoryRoute route, IcRuleInventorySelection _) = InventorySelection(ic, layout);
            IcPublishedRoute row = catalog.PublishedRoutes.First(candidate => candidate.RouteId == route.RouteId);
            IcCatalogSelectionDeclaration declaration = row.Publication.Selections.First(candidate => candidate.BindingId == rule.Binding.Id);

            (IcCompiledRulePlan plan, IcPublishedPlanAdmission admission) = Assert.IsType<
                IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Success>(
                IcPublishedPlanBinding.CompileMapBound(row, declaration, catalog, rule, AbEnvelopeRequest(catalog, rule, length))).Value;

            Assert.Null(admission.Refusal);
            IcPublishedPlanBinding binding = Assert.IsType<IcPublishedPlanBinding>(admission.Binding);
            Assert.Equal(CompiledComposition.FingerprintRulePlan(plan.Plan), binding.PlanFingerprint);
            Assert.NotEqual(declaration.V2PlanFingerprint, binding.PlanFingerprint);
            Assert.Equal(IcPublishedPlanBindingKind.Runtime, binding.Kind);
            Assert.Equal(length, plan.Plan.OutputInitialization.Capacity);
        }

        /// <summary>A missing, wrong or runtime-only pin cannot authorize the source-envelope template.</summary>
        [Theory]
        [InlineData("NT51950", "nt51950-ab-merge-512k-ab-merge-banks", 0x80001, "missing")]
        [InlineData("NT51950", "nt51950-ab-merge-512k-ab-merge-banks", 0x80001, "wrong")]
        [InlineData("NT51950", "nt51950-ab-merge-512k-ab-merge-banks", 0x80001, "runtime")]
        [InlineData("NT51950", "nt51950-ab-merge-1024k-ab-merge-banks", 0x100001, "wrong")]
        [InlineData("NT51951", "nt51951-ab-merge-1024k-ab-merge-ic-count1-banks", 0x100001, "wrong")]
        public void MapBoundAbSourceEnvelopeRejectsWrongPlanPin(string ic, string layout, int length, string pin)
        {
            (IcRuleCatalog catalog, IcRuleSelection rule) = Comparison.EnvelopeSelection(ic, layout);
            (IcRuleInventoryRoute route, IcRuleInventorySelection _) = InventorySelection(ic, layout);
            IcPublishedRoute row = catalog.PublishedRoutes.First(candidate => candidate.RouteId == route.RouteId);
            IcCatalogSelectionDeclaration original = row.Publication.Selections.First(candidate => candidate.BindingId == rule.Binding.Id);
            IcRuleCompileRequest request = AbEnvelopeRequest(catalog, rule, length);
            IcCompiledRulePlan runtime = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
                IcRuleCompiler.Compile(catalog, rule, request)).Value;
            IcCatalogSelectionDeclaration declaration = original with
            {
                V2PlanFingerprint = pin switch
                {
                    "missing" => string.Empty,
                    "runtime" => CompiledComposition.FingerprintRulePlan(runtime.Plan),
                    _ => new string('0', 64),
                },
            };
            row = row with { Publication = row.Publication with { Selections = [declaration] } };
            IcCompiledRulePlan template = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(IcRuleCompiler.Compile(catalog,
                rule, AbEnvelopeRequest(catalog, rule, checked((int)rule.Layout.Size.Length!.Value)))).Value;
            IcPublishedPlanRefusal? expected = IcPublishedPlanBinding.Admit(row, declaration, template.Plan, rule.Facts, catalog).Refusal;

            (IcCompiledRulePlan _, IcPublishedPlanAdmission admission) = Assert.IsType<
                IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Success>(
                IcPublishedPlanBinding.CompileMapBound(row, declaration, catalog, rule, request)).Value;

            Assert.NotNull(expected);
            Assert.Null(admission.Binding);
            Assert.Equal(expected, admission.Refusal);
        }
    }
}
