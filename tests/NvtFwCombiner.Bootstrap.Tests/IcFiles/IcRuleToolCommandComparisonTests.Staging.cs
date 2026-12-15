// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Guards product-owned cascade staging independently of optional artifact identifiers.</summary>
public sealed partial class IcRuleToolCommandComparisonTests
{
    /// <summary>Every supported cascade count on the seven affected product routes.</summary>
    public static TheoryData<string, string, int> CascadeCounts => CreateCascadeCounts();

    private static TheoryData<string, string, int> CreateCascadeCounts()
    {
        (string Ic, string Binding, int MaximumCount)[] bindings =
        [
            ("NT51919", "nt51919-ctrlram-replace-fw1x-cascade@nt51929-ctrlram-fw1x-cascade-full-flash", 8),
            ("NT51929", "nt51929-ctrlram-replace-fw1x-cascade@nt51929-ctrlram-fw1x-cascade-full-flash", 8),
            ("NT51932", "nt51932-ctrlram-replace-fw200-cascade@nt51932-ctrlram-fw200-cascade-full-flash", 8),
            ("NT51950", "nt51950-ctrlram-replace-fw1x-cascade@nt51950-ctrlram-fw1x-cascade-full-flash", 2),
            ("NT51950", "nt51950-ctrlram-replace-fw1x-cascade@nt51950-ctrlram-fw1x-cascade-tp-work", 2),
            ("NT51951", "nt51951-ctrlram-replace-fw1x-cascade@nt51951-ctrlram-fw1x-cascade-full-flash", 2),
            ("NT51951", "nt51951-ctrlram-replace-fw1x-cascade@nt51951-ctrlram-fw1x-cascade-tp-work", 2),
        ];
        TheoryData<string, string, int> cases = [];
        foreach ((string ic, string binding, int maximumCount) in bindings)
        {
            for (int count = 2; count <= maximumCount; count++)
            {
                cases.Add(ic, binding, count);
            }
        }

        return cases;
    }

    private static (IcRuleCatalog Catalog, IcRuleSelection Rule, IcExternalInvocation Declaration,
        LegacyCombinerPostbuildCommandPlan Command) ResolveCascade(string ic, string binding, int count)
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
        return (catalog, rule, declaration, profile.ResolvePlan(selector, count));
    }
}
