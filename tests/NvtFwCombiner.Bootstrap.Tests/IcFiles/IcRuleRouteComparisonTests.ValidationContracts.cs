// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks independent input-load and per-bank validation obligations.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group07
    {
        /// <summary>Deleting a check from the IC plan leaves the product obligation visible.</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void IcNonuniformMutationIsDetectedAgainstProduct(bool changeRange)
        {
            (IcRuleInventoryRoute route, IcRuleInventorySelection seed) = InventorySelection("NT51929", "nt51929-standard-merge-256k");
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcRuleSelection rule = SelectInventoryRule(catalog, route, seed);
            CompiledComposition product = Comparison.CompileSelectedStandard(Comparison.RouteIdentity(route.RouteId), rule);
            IcStep check = rule.Plan.Pre.Concat(rule.Plan.Steps).Concat(rule.Plan.Post)
                .First(static step => step.Kind == IcStepKind.CheckNonUniform);
            IcAddressedRange original = IcRuleRanges.Resolve(rule.Layout, check.From!);
            IcStep changed = check with
            {
                From = new IcEndpoint.Absolute(original.Space, new ByteRange(original.Range.Start, original.Range.Length - 1), check.Mark),
            };
            rule = rule with
            {
                Plan = rule.Plan with
                {
                    Pre = Mutate(rule.Plan.Pre),
                    Steps = Mutate(rule.Plan.Steps),
                    Post = Mutate(rule.Plan.Post),
                },
            };
            IcRuleCompileRequest request = new([.. product.Plan.AddressSpaces
                .Where(static space => space.Mutability == AddressSpaceMutability.Immutable)
                .Select(static space => new IcResolvedInput(space.AddressSpaceId, space.AddressSpaceId, space.Length))], [], []);
            IcCompiledRulePlan candidate = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(IcRuleCompiler.Compile(catalog, rule, request)).Value;

            Assert.NotEmpty(NeutralPlanComparison.CompareValidations(product.V2Details.Provenance.ValidationRequirements, candidate.Validations));

            ImmutableArray<IcStep> Mutate(ImmutableArray<IcStep> steps)
            {
                return changeRange ? [.. steps.Select(step => step == check ? changed : step)] : [.. steps.Where(step => step != check)];
            }
        }
    }

    private ImmutableArray<PlanDifference> CompareBankValidations(V2RuntimeReferenceBankReplacePlan product, IcCompiledRulePlan candidate)
    {
        CompiledComposition assembled = products.AssembleBankProduct(product);
        List<PlanDifference> differences = [.. NeutralPlanComparison.CompareValidations(
            [.. assembled.V2Details.Provenance.ValidationRequirements.Where(static validation => validation is not CompiledBankScopedValidation)],
            candidate.Validations)];
        string[] expected = [.. product.Banks.Select(static bank => bank.BankInstanceId).Order(StringComparer.Ordinal)];
        string[] actual = [.. candidate.BankValidations.Keys.Order(StringComparer.Ordinal)];
        differences.AddRange(NeutralPlanComparison.CompareContractValues(
            [new NeutralValue("bankValidations.banks", string.Join(",", expected))],
            [new NeutralValue("bankValidations.banks", string.Join(",", actual))]));
        foreach (V2RuntimeReferenceBankReplaceBinding bank in product.Banks)
        {
            ImmutableArray<CompiledValidationRequirement> validations = candidate.BankValidations.GetValueOrDefault(bank.BankInstanceId, []);
            differences.AddRange(NeutralPlanComparison.CompareValidations(bank.LocalComposition.V2Details.Provenance.ValidationRequirements,
                validations, "bankValidations." + bank.BankInstanceId));
        }

        return [.. differences];
    }
}
