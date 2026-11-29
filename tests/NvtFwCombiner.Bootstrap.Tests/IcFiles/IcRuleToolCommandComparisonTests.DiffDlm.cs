// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks every affected count declaration against the product's resolved DiffDLM commands.</summary>
public sealed partial class IcRuleToolCommandComparisonTests
{
    /// <summary>Active scatter records and the independent NF block match without changing preservation masks.</summary>
    [Theory]
    [InlineData("NT51932", "nt51932-ctrlram-replace-fw200-cascade@nt51932-ctrlram-fw200-cascade-full-flash", 2)]
    [InlineData("NT51932", "nt51932-ctrlram-replace-fw200-cascade@nt51932-ctrlram-fw200-cascade-full-flash", 3)]
    [InlineData("NT51932", "nt51932-ctrlram-replace-fw200-cascade@nt51932-ctrlram-fw200-cascade-full-flash", 4)]
    [InlineData("NT51932", "nt51932-ctrlram-replace-fw200-cascade@nt51932-ctrlram-fw200-cascade-full-flash", 5)]
    [InlineData("NT51932", "nt51932-ctrlram-replace-fw200-cascade@nt51932-ctrlram-fw200-cascade-full-flash", 6)]
    [InlineData("NT51932", "nt51932-ctrlram-replace-fw200-cascade@nt51932-ctrlram-fw200-cascade-full-flash", 7)]
    [InlineData("NT51932", "nt51932-ctrlram-replace-fw200-cascade@nt51932-ctrlram-fw200-cascade-full-flash", 8)]
    [InlineData("NT51951", "nt51951-ctrlram-replace-fw1x-cascade@nt51951-ctrlram-fw1x-cascade-full-flash", 2)]
    public void DeclaredScatterAndIndependentNfMatchProductCommands(string ic, string binding, int count)
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcRuleInventorySelection seed = Assert.Single(IcRuleRouteComparisonFixture.LoadRoutes()
            .SelectMany(static route => route.Selections), seed => seed.Binding == binding);
        IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            catalog, ic, binding, seed.Facts.SetItem("ic-count", IcFactValue.Integer(count)))).Value;
        IcStep step = Assert.Single(rule.Plan.Steps, static step => step.Kind == IcStepKind.Integrity);
        IcExternalInvocation declaration = Assert.IsType<IcExternalInvocation>(catalog.Invocations[step.Run!]);
        LegacyCombinerPostbuildProfile profile = Assert.Single(BuiltInPostbuildProfileCatalog.GetProfiles(ic),
            profile => profile.ProcessorId == declaration.InvocationId);
        LegacyCombinerPostbuildPlanSelector selector = Assert.Single(profile.PlanSelectors,
            selector => selector.MatchesReportedChipCount(count));
        LegacyCombinerPostbuildCommandPlan command = profile.ResolvePlan(selector, count);

        ImmutableArray<PlanDifference> differences = IcRuleRouteComparisonTests.CompareToolCommandFacts(
            rule.Layout, declaration, command.Commands, profile.ProcessorId);

        Assert.Empty(differences);
    }
}
