// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks the approved optional AB template against the independent byte oracle.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs the published optional LDC cases through the shared fixture.</summary>
    public sealed partial class Group06
    {
        /// <summary>Both published LDC selections pin the complete plan checked by the independent byte oracle.</summary>
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void LdcPublishedSelectionMatchesIndependentFullOutput(bool includeDp)
        {
            IcPublishedRoute route = Assert.Single(Comparison.Products.Catalog.PublishedRoutes,
                static route => route.Publication.Axes.IcId == "NT51951" && route.Publication.Axes.WorkflowId == "ab-merge");
            IcCatalogSelectionDeclaration declaration = Assert.Single(route.Publication.Selections, selection =>
                selection.Facts.ContainsKey("ldc-input") && selection.Facts.ContainsKey("dp-ab-input") == includeDp);
            IcRuleSelection selected = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
                Comparison.Products.Catalog, "NT51951", declaration.BindingId, declaration.Facts)).Value;

            IcRuleRouteComparisonResult result = Comparison.ComparePublishedLdcAbTemplate(selected);

            Assert.Equal("PASS", result.Status);
            Assert.Equal(declaration.V2PlanFingerprint, result.V2PlanFingerprint);
        }
    }

    internal IcRuleRouteComparisonResult ComparePublishedLdcAbTemplate(IcRuleSelection rule)
    {
        IcRuleCompileRequest request = AbEnvelopeRequest(products.Catalog, rule, 0x100000);
        IcCompiledRulePlan compiled = CompileLdcCase(rule, request);
        Dictionary<string, byte[]> inputs = LdcAbInputs(rule, request);
        CompositionExecutionResult execution = ExecuteLdcAbBeforeProcessor(compiled.Plan, inputs);
        Assert.Equal(CompositionExecutionStatus.Succeeded, execution.Status);
        Assert.Equal(LdcAbOracle(rule, inputs), execution.OutputBytes.ToArray());
        AssertLdcAbWriteAudit(compiled.Plan, rule.Facts.ContainsKey("dp-ab-input"), inputs["ldc-input"].Length);
        return new IcRuleRouteComparisonResult("PASS", true,
            "Approved optional AB LDC template and exact writes checked against the synthetic byte oracle. No V2 or certified Golden parity claim.")
        {
            V2PlanFingerprint = CompiledComposition.FingerprintRulePlan(compiled.Plan),
        };
    }

    private static CompositionExecutionResult ExecuteLdcAbBeforeProcessor(CompositionPlan plan, Dictionary<string, byte[]> inputs)
    {
        CompositionPlan beforeProcessor = new(plan.Initializations, plan.OutputSpaceId,
            plan.AddressSpaces, plan.OrderedOperations.TakeWhile(static operation =>
                operation.Kind != CompositionOperationKind.RunExternalProcessor));
        return CompositionEngine.Execute(beforeProcessor, new CompositionExecutionInput(inputs));
    }
}
