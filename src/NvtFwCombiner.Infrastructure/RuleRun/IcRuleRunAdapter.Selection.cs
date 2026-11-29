// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.RuleRun;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.RuleRun;

internal sealed partial class IcRuleRunAdapter
{
    private RuleRunStageResult<ResolvedRunRule> ResolveBuiltIn(RuleRunContext context, RuleReference.BuiltIn reference)
    {
        IcFacts? ic = catalog.Ics.Values.FirstOrDefault(item => item.IcIds.Contains(reference.IcId, StringComparer.Ordinal));
        if (ic is null || !ic.Bindings.TryGetValue(reference.Name, out IcRuleBinding? binding))
        {
            return Block<ResolvedRunRule>(context, "rule.select.failed", reference.Name);
        }
        IcRule rule = catalog.Rules[binding.RuleId];
        ImmutableHashSet<string> declared = IcRuleSelector.DeclaredFacts(binding, rule);
        ImmutableDictionary<string, IcFactValue>.Builder facts = reference.Selectors.ToImmutableDictionary(
            static pair => pair.Key, static pair => Fact(pair.Value), StringComparer.Ordinal).ToBuilder();
        if (facts.Keys.FirstOrDefault(key => !declared.Contains(key)) is { } unknown)
        {
            return Block<ResolvedRunRule>(context, "rule.selector.undeclared", unknown);
        }
        foreach (string slot in context.Request.Inputs.Keys)
        {
            if (!declared.Contains(slot)) { return Block<ResolvedRunRule>(context, "rule.input.undeclared", slot); }
            facts[slot] = IcFactValue.String("present");
        }
        IcRulePlan[] plans = [.. binding.Plans.Select(link => rule.Plans[link.PlanId])];
        foreach ((string id, RuleValue value) in context.Request.Options)
        {
            bool setting = plans.Any(plan => plan.Settings.Any(item => item.Id == id));
            bool option = plans.Any(plan => plan.OptionDefaults.Any(item => item.Id == id));
            if (setting && option) { return Block<ResolvedRunRule>(context, "rule.option.ambiguous", id); }
            string key = setting ? "setting." + id : option ? "option." + id : id;
            if (!declared.Contains(key)) { return Block<ResolvedRunRule>(context, "rule.option.undeclared", id); }
            facts[key] = Fact(value);
        }
        IcFileResult<IcRuleSelection> selected = IcRuleSelector.Select(catalog, reference.IcId, reference.Name, facts.ToImmutable());
        return selected is IcFileResult<IcRuleSelection>.Success success
            ? Ok<ResolvedRunRule>(context, new ResolvedIcRunRule(success.Value, null, null, []))
            : Block<ResolvedRunRule>(context, "rule.select.failed", ((IcFileResult<IcRuleSelection>.Failure)selected).Error.Subject ?? reference.Name);
    }
}
