// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Preserves complete AB sources around fixed canonical bank geometry.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group03
    {
        /// <summary>AB exact and longer envelopes produce the same complete operation and input contracts.</summary>
        [Theory]
        [InlineData("NT51950", "nt51950-ab-merge-512k-ab-merge-banks", 0x80000)]
        [InlineData("NT51950", "nt51950-ab-merge-512k-ab-merge-banks", 0x80001)]
        [InlineData("NT51950", "nt51950-ab-merge-512k-ab-merge-banks", 0x100001)]
        [InlineData("NT51950", "nt51950-ab-merge-1024k-ab-merge-banks", 0x100000)]
        [InlineData("NT51950", "nt51950-ab-merge-1024k-ab-merge-banks", 0x100001)]
        [InlineData("NT51951", "nt51951-ab-merge-1024k-ab-merge-ic-count1-banks", 0x100000)]
        [InlineData("NT51951", "nt51951-ab-merge-1024k-ab-merge-ic-count1-banks", 0x100001)]
        public void AbSourceEnvelopeMatchesProductPlan(string ic, string layout, int length)
        {
            (IcRuleCatalog catalog, IcRuleSelection rule) = Comparison.EnvelopeSelection(ic, layout);
            (IcRuleInventoryRoute route, IcRuleInventorySelection _) = InventorySelection(ic, layout);
            CompiledComposition existing = Comparison.CompileSelectedAb(Comparison.RouteIdentity(route.RouteId), rule, length);

            IcCompiledRulePlan candidate = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
                IcRuleCompiler.Compile(catalog, rule, AbEnvelopeRequest(catalog, rule, length))).Value;

            Assert.Empty(NeutralPlanComparison.Compare(existing.Plan, candidate.Plan));
            Assert.Empty(NeutralPlanComparison.CompareValidations(existing.V2Details.Provenance.ValidationRequirements, candidate.Validations));
            AssertEnvelopeMetadata(existing, candidate);
            Assert.Equal(length, candidate.Plan.OutputInitialization.Capacity);
            Assert.Equal(existing.Plan.AddressSpaces.First(static space => space.AddressSpaceId == "dp-ab-input").UnexpectedInputLengthIssueCode,
                candidate.Plan.AddressSpaces.First(static space => space.AddressSpaceId == "dp-ab-input").UnexpectedInputLengthIssueCode);
        }

        /// <summary>With both TP banks active, the first byte before complete bank transport is refused on both paths.</summary>
        [Theory]
        [InlineData("NT51950", "nt51950-ab-merge-512k-ab-merge-banks", 0x7FFFF)]
        [InlineData("NT51950", "nt51950-ab-merge-1024k-ab-merge-banks", 0xFFFFF)]
        [InlineData("NT51951", "nt51951-ab-merge-1024k-ab-merge-ic-count1-banks", 0xFFFFF)]
        public void AbSourceEnvelopeRefusesIncompleteBankTransport(string ic, string layout, int length)
        {
            (IcRuleCatalog catalog, IcRuleSelection rule) = Comparison.EnvelopeSelection(ic, layout);
            (IcRuleInventoryRoute route, IcRuleInventorySelection _) = InventorySelection(ic, layout);

            InvalidDataException product = Assert.Throws<InvalidDataException>(() =>
                Comparison.CompileSelectedAb(Comparison.RouteIdentity(route.RouteId), rule, length));
            IcFileError refusal = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Failure>(
                IcRuleCompiler.Compile(catalog, rule, AbEnvelopeRequest(catalog, rule, length))).Error;
            Assert.Equal("profile.v2.plan.invalid-view", refusal.Subject);
            Assert.Contains(" escapes ", product.Message, StringComparison.Ordinal);
        }

        /// <summary>AB Replace keeps the complete reference tail while retaining fixed bank-local operations.</summary>
        [Theory]
        [InlineData("NT51950", "nt51950-ab-merge-512k-ab-replace-banks-b-and-both", "a", 1)]
        [InlineData("NT51950", "nt51950-ab-merge-512k-ab-replace-banks-b-and-both", "both", 1)]
        [InlineData("NT51950", "nt51950-ab-merge-1024k-ab-replace-banks-b-and-both", "a", 1)]
        [InlineData("NT51951", "nt51951-ab-merge-1024k-ab-replace-ic-count1-banks-b-and-both", "a", 1)]
        public void AbReplaceEnvelopeMatchesProductPlan(string ic, string layout, string banks, int extraLength)
        {
            (IcRuleCatalog catalog, IcRuleSelection rule) = Comparison.EnvelopeSelection(ic, layout);
            (IcRuleInventoryRoute route, IcRuleInventorySelection _) = InventorySelection(ic, layout);

            rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(catalog, ic,
                rule.Binding.Id, rule.Facts.SetItem("setting.banks", IcFactValue.String(banks)))).Value;

            IcRuleRouteComparisonResult result = Comparison.CompareBankReplace(catalog, Comparison.RouteIdentity(route.RouteId), rule, extraLength);

            Assert.True(result.Status == "PASS", result.Detail);
            Assert.True(result.Compared, result.Detail);
        }
    }

    private static IcRuleCompileRequest AbEnvelopeRequest(IcRuleCatalog catalog, IcRuleSelection rule, int length)
    {
        // A selection without a view contract has no input groups, so every input of the plan is active.
        IEnumerable<string> slots = rule.Contract is { } contract
            ? rule.Plan.UsesInputs.Where(IcContractProjector.ProjectActiveInputSlotIds(rule, contract).Contains)
            : rule.Plan.UsesInputs;
        ImmutableArray<IcResolvedInput> inputs = [.. slots.Select(slot =>
        {
            IcInput input = rule.Layout.Inputs[slot];
            return new IcResolvedInput(slot, slot, slot == "dp-ab-input" ? length : input.MinimumLength ?? input.Sizes.Min());
        })];
        ImmutableDictionary<string, IcResolvedProcessor> processors = rule.Plan.Steps
            .Where(step => step.Kind == IcStepKind.Integrity && IcRuleSelector.Matches(step.When, rule.Facts, step.Mark))
            .ToImmutableDictionary(static step => step.Run!, step => IcRuleRouteComparisonFixture.ResolveManifestProcessor(
                (IcExternalInvocation)catalog.Invocations[step.Run!]), StringComparer.Ordinal);
        return new IcRuleCompileRequest(inputs, [], processors);
    }
}
