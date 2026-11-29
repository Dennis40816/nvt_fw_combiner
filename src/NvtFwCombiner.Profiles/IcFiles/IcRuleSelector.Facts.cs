// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleSelector
{
    // A projection of declared selectors, not another condition evaluator.
    internal static ImmutableHashSet<string> DeclaredFacts(IcRuleBinding binding, IcRule rule)
    {
        IcRulePlan[] plans = [.. binding.Plans.Select(link => rule.Plans[link.PlanId])];
        return binding.Variants.SelectMany(static variant => variant.Cases)
            .SelectMany(static item => item.When.Conditions).SelectMany(FactIds)
            .Concat(plans.SelectMany(static plan => plan.Pre.Concat(plan.Steps).Concat(plan.Post))
                .SelectMany(static step => step.When.Conditions).SelectMany(FactIds))
            .Concat(plans.SelectMany(static plan => plan.UsesInputs))
            .Concat(plans.SelectMany(static plan => plan.UsesInputs).Select(static id => id + ".length"))
            .Concat(plans.SelectMany(static plan => plan.Settings).Select(static setting => "setting." + setting.Id))
            .Concat(plans.SelectMany(static plan => plan.OptionDefaults).Select(static option => "option." + option.Id))
            .ToImmutableHashSet(StringComparer.Ordinal);
    }

    private static IEnumerable<string> FactIds(WhenCondition<IcFactValue> condition)
    {
        return condition is WhenCondition<IcFactValue>.All all
            ? all.Conditions.SelectMany(FactIds) : [condition.FactId];
    }
}
