// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks reference lower boundaries and resolved-map initialization without optional DP.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {
        /// <summary>A reference-only short input retains the complete V2 binding refusal before capacity admission.</summary>
        [Theory]
        [InlineData("NT51950", "nt51950-ctrlram-fw1x-cascade-full-flash-ctrlram-replace", 0x3FFFF)]
        [InlineData("NT51950", "nt51950-ctrlram-fw200-single-full-flash-ctrlram-replace", 0x3FFFF)]
        [InlineData("NT51951", "nt51951-ctrlram-fw1x-cascade-full-flash-ctrlram-replace", 0x7FFFF)]
        [InlineData("NT51951", "nt51951-ctrlram-fw200-single-full-flash-ctrlram-replace", 0x7FFFF)]
        [InlineData("NT51951", "nt51951-ctrlram-fw1x-cascade-full-flash-ctrlram-replace", 0x40000)]
        public void CtrlRamReferenceBelowTemplateIsRefusedByBothOwners(string ic, string layout, int length)
        {
            (IcRuleCatalog catalog, IcRuleSelection rule) = Comparison.EnvelopeSelection(ic, layout);
            (IcRuleInventoryRoute route, IcRuleInventorySelection _) = InventorySelection(ic, layout);
            rule = rule with { Facts = rule.Facts.SetItem("reference-base.length", IcFactValue.Integer(length)) };

            IcRuleRouteComparisonResult product = Comparison.CompareCtrlRam(catalog, Comparison.RouteIdentity(route.RouteId), route, rule);
            IcRuleCompileRequest request = new([new IcResolvedInput("reference-base", "reference-base", length)], [], []);
            V2RuntimeReferenceReplaceCompileRequest replace = new(
                request.Inputs.Select(static input => new V2ExplicitMappingInputBinding(input.BindingId, input.SlotId, input.Length)), []);
            List<CompositionIssue> issues = [];
            _ = RuntimeReferenceMappingAdmission.ValidateRuntimeReferenceReplaceBindings(rule.Plan.Initial.Input!,
                rule.Plan.UserMappings[0].Input, CompositionAddressSpaceIds.OutputImage, replace, issues);
            IReadOnlyList<CompositionIssue> expected = V2CompositionPlanCompileResult.Failed(issues).Issues;
            IcFileError candidate = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(IcRuleCompiler.Compile(catalog, rule, request)).Error;

            Assert.Equal("BLOCKED", product.Status);
            Assert.StartsWith("existing CtrlRAM compiler:", product.Detail, StringComparison.Ordinal);
            Assert.Equal("profile.v2.runtime-reference-replace.binding-invalid", Assert.Single(expected).Code);
            Assert.Equal(expected[0].Code, candidate.Subject);
            Assert.Empty(IcContractStructuralComparer.AllDifferences(expected, candidate.CompilationIssues, "Reference.Issues"));
        }
    }

    /// <summary>Gets every AB source envelope whose absent source uses the resolved map.</summary>
    public static TheoryData<string, string, bool> AbMergeWithoutDpSelections()
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        TheoryData<string, string, bool> rows = [];
        foreach (IcRuleInventoryRoute route in IcRuleRouteComparisonFixture.LoadRoutes().Where(static route => route.Workflow.StartsWith("ab-merge", StringComparison.Ordinal)))
        {
            foreach (IcRuleInventorySelection selection in route.Selections.Where(selection =>
                selection.Facts.ContainsKey("dp-ab-input") &&
                catalog.Ics[selection.File].Layouts[selection.Layout].SourceEnvelope is { Binding.AllowsAbsentSource: true }))
            {
                rows.Add(route.RouteId, selection.Binding, selection.Facts.ContainsKey("ldc-input"));
            }
        }
        Assert.Equal(7, rows.Count);
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {
        /// <summary>With no DP source, both paths retain resolved-map capacity and the same selected TP operations.</summary>
        [Theory]
        [MemberData(nameof(AbMergeWithoutDpSelections), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void AbMergeWithoutDpMatchesProduct(string routeId, string binding, bool includeLdc)
        {
            (IcRuleInventoryRoute route, IcRuleSelection rule, IcRuleCatalog catalog) = Comparison.SelectCascade(routeId, binding);
            rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(catalog, route.IcId, binding,
                (includeLdc ? rule.Facts.SetItem("ldc-input", IcFactValue.String("selected")).SetItem("tp-ic-count", IcFactValue.Integer(1)) : rule.Facts).Remove("dp-ab-input"))).Value;
            CompiledComposition product = Comparison.CompileSelectedAb(Comparison.RouteIdentity(routeId), rule);
            IcRuleCompileRequest request = AbEnvelopeRequest(catalog, rule, checked((int)rule.Layout.Size.Length!.Value));
            request = request with { Inputs = [.. request.Inputs.Where(static input => input.SlotId != "dp-ab-input")] };

            IcRuleRouteComparisonResult comparison = CompareCompiled(product, rule, IcRuleCompiler.Compile(catalog, rule, request), inputs: request.Inputs);

            Assert.True(comparison.Compared && comparison.Status == "PASS", $"{routeId} | {binding} | without DP | {comparison.Detail}");
        }
    }
}
