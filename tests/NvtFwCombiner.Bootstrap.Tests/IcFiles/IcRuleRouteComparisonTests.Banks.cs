// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares the AB declaration path against the existing typed compiler and host invocation catalog.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Perfect-family AB routes reach both real compilers, even when their contracts differ.</summary>
    [Theory]
    [InlineData("NT51919")]
    [InlineData("NT51929")]
    [InlineData("NT51932")]
    public void PerfectAbRouteReachesBothCompilers(string ic)
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcRuleInventoryRoute route = Assert.Single(IcRuleRouteComparisonFixture.LoadRoutes(),
            route => route.IcId == ic && route.Workflow.StartsWith("ab-merge", StringComparison.Ordinal));
        IcRuleInventorySelection inventory = Assert.Single(route.Selections);
        IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(catalog, ic, inventory.Binding, inventory.Facts)).Value;
        CapabilityRouteIdentity identity = Assert.Single(BuiltInCanonicalCapabilityPolicy.Load().Routes,
            candidate => candidate.Identity.RouteId == route.RouteId).Identity;

        IcRuleRouteComparisonResult result = CompareAbMerge(catalog, identity, rule);

        Assert.True(result.Compared, result.Detail);
        string[] comparedStatuses = ["PASS", "DIFF"];
        Assert.Contains(result.Status, comparedStatuses);
    }

    /// <summary>Matching capacity cannot override a mismatched declared bank locator.</summary>
    [Fact]
    public void AbFixtureRejectsMismatchedBankGeometry()
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcRuleInventoryRoute route = Assert.Single(IcRuleRouteComparisonFixture.LoadRoutes(),
            static route => route.IcId == "NT51929" && route.Workflow.StartsWith("ab-merge", StringComparison.Ordinal));
        IcRuleInventorySelection inventory = Assert.Single(route.Selections);
        IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(catalog, "NT51929", inventory.Binding, inventory.Facts)).Value;
        rule = rule with { Layout = rule.Layout with { Banks = [new IcBank("a-bank", 0), new IcBank("b-bank", 0x40001)] } };
        CapabilityRouteIdentity identity = Assert.Single(BuiltInCanonicalCapabilityPolicy.Load().Routes,
            candidate => candidate.Identity.RouteId == route.RouteId).Identity;

        _ = Assert.Throws<InvalidDataException>(() => IcRuleRouteComparisonFixture.CompileAb(identity, rule));
    }

    private static IcRuleRouteComparisonResult CompareAbMerge(
        IcRuleCatalog catalog, CapabilityRouteIdentity identity, IcRuleSelection rule)
    {
        CompiledComposition existing = IcRuleRouteComparisonFixture.CompileAb(identity, rule);
        ImmutableDictionary<string, IcResolvedProcessor>.Builder processors =
            ImmutableDictionary.CreateBuilder<string, IcResolvedProcessor>(StringComparer.Ordinal);
        foreach (IcStep step in rule.Plan.Pre.Concat(rule.Plan.Steps).Concat(rule.Plan.Post)
            .Where(step => step.Kind == IcStepKind.Integrity && IcRuleSelector.Matches(step.When, rule.Facts, step.Mark)))
        {
            IcExternalInvocation declaration = catalog.Invocations[step.Run!] as IcExternalInvocation
                ?? throw new InvalidDataException("AB integrity invocation is not an external processor.");
            processors.Add(step.Run!, IcRuleRouteComparisonFixture.ResolveManifestProcessor(
                declaration, step.Overlap ?? OverlapPolicy.ReplaceExisting));
        }

        IcResolvedInput[] inputs = [.. existing.Plan.AddressSpaces.Where(static space => space.Mutability == AddressSpaceMutability.Immutable)
            .Select(static space => new IcResolvedInput(space.AddressSpaceId, space.AddressSpaceId, space.Length))];
        IcFileResult<IcCompiledRulePlan> candidate = IcRuleCompiler.Compile(catalog, rule,
            new IcRuleCompileRequest([.. inputs], [], processors.ToImmutable()));
        if (candidate is IcFileResult<IcCompiledRulePlan>.Failure failure)
        {
            return Block("IC-rule AB compile", failure.Error);
        }

        IcCompiledRulePlan compiled = ((IcFileResult<IcCompiledRulePlan>.Success)candidate).Value;
        ImmutableArray<PlanDifference> differences = [
            .. NeutralPlanComparison.Compare(existing.Plan, compiled.Plan),
            .. CompareNeutralExecution(existing.Plan, compiled.Plan),
            .. NeutralPlanComparison.CompareNaming(existing.V2Details.OutputNamingRequirement.FileNameTemplate,
                existing.V2Details.OutputNamingRequirement.AllowOverride, compiled.Naming.Template, !compiled.Naming.Locked)];
        return new IcRuleRouteComparisonResult(differences.IsEmpty ? "PASS" : "DIFF", true,
            differences.IsEmpty ? "AB operation/address-space, naming and host argument contracts equal; complete synthetic output bytes compared when no external processor exists" :
                string.Join("; ", differences.Select(static difference =>
                    $"{difference.Path}: expected={difference.Expected ?? "<null>"}, actual={difference.Actual ?? "<null>"}")))
        {
            Projection = CompareContractProjection(existing, rule, compiled, [.. inputs]),
        };
    }
}
