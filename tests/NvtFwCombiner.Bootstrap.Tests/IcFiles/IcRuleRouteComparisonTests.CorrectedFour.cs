// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Retains typed current IC required-input and relocation refusals.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Gets the exact route selections owned by this correction.</summary>
    public static TheoryData<string, string> CorrectedFourCases => new()
    {
        { "NT51919", "nt51919-ab-merge-512k-ab-merge-ic-count1" },
        { "NT51929", "nt51929-ab-merge-512k-ab-merge-ic-count1" },
        { "NT51932", "nt51932-ab-merge-512k-ab-merge-ic-count1" },
    };

    /// <summary>Runs required-input safety cases through the shared fixture.</summary>
    public sealed partial class Group04
    {
        /// <summary>Removing a required input fact fails closed with the typed MissingFact result on every route.</summary>
        [Theory]
        [MemberData(nameof(CorrectedFourCases), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void CorrectedFourRouteRejectsMissingRequiredInput(string icId, string layoutId)
        {
            (IcRuleInventoryRoute route, IcRuleInventorySelection seed) = InventorySelection(icId, layoutId);
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcRuleSelection rule = SelectInventoryRule(catalog, route, seed);
            IcRuleCompileRequest request = AbEnvelopeRequest(catalog, rule, checked((int)rule.Layout.Size.Length!.Value));
            string slot = rule.Plan.UsesInputs.First(slot => rule.Layout.Inputs[slot].Required);
            request = request with { Inputs = [.. request.Inputs.Where(input => input.SlotId != slot)] };

            IcFileError error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(
                IcRuleCompiler.Compile(catalog, rule, request)).Error;

            Assert.Equal(IcFileErrorCode.MissingFact, error.Code);
            Assert.Equal(slot, error.Subject);
        }

        /// <summary>AB bank transforms cannot lose the source fact and silently become a fixed addend.</summary>
        [Theory]
        [InlineData("NT51919")]
        [InlineData("NT51929")]
        [InlineData("NT51932")]
        public void AbMergeRejectsMissingAddendAuthority(string icId)
        {
            ArgumentNullException.ThrowIfNull(icId);
            (IcRuleInventoryRoute route, IcRuleInventorySelection seed) =
                InventorySelection(icId, icId.ToLowerInvariant() + "-ab-merge-512k-ab-merge-ic-count1");
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcRuleSelection rule = SelectInventoryRule(catalog, route, seed);
            IcRuleCompileRequest request = AbEnvelopeRequest(catalog, rule, checked((int)rule.Layout.Size.Length!.Value));
            IcStep transform = rule.Plan.Steps.First(static step => step.Kind == IcStepKind.Transform);
            rule = rule with { Plan = rule.Plan with { Steps = rule.Plan.Steps.Replace(transform, transform with { AddendSource = null }) } };

            IcFileError error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(
                IcRuleCompiler.Compile(catalog, rule, request)).Error;

            Assert.Equal(IcFileErrorCode.MissingFact, error.Code);
            Assert.Equal("transform.addend-source", error.Subject);
        }

        /// <summary>Exact AB DP container acceptance rejects an input one byte beyond the declared size.</summary>
        [Theory]
        [InlineData("NT51919")]
        [InlineData("NT51929")]
        [InlineData("NT51932")]
        public void AbMergeRejectsOversizedDpContainer(string icId)
        {
            ArgumentNullException.ThrowIfNull(icId);
            (IcRuleInventoryRoute route, IcRuleInventorySelection seed) =
                InventorySelection(icId, icId.ToLowerInvariant() + "-ab-merge-512k-ab-merge-ic-count1");
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcRuleSelection rule = SelectInventoryRule(catalog, route, seed);
            IcRuleCompileRequest request = AbEnvelopeRequest(catalog, rule, checked((int)rule.Layout.Size.Length!.Value));
            IcResolvedInput dp = request.Inputs.First(static input => input.SlotId == "dp-ab-input");
            request = request with { Inputs = request.Inputs.Replace(dp, dp with { Length = dp.Length + 1 }) };

            IcFileError error = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(
                IcRuleCompiler.Compile(catalog, rule, request)).Error;

            Assert.Equal(IcFileErrorCode.InvalidField, error.Code);
            Assert.Equal(dp.BindingId, error.Subject);
        }
    }
    private static IcRuleSelection SelectInventoryRule(IcRuleCatalog catalog, IcRuleInventoryRoute route, IcRuleInventorySelection seed)
    {
        return Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(catalog, route.IcId, seed.Binding, seed.Facts)).Value;
    }
}
