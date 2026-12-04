// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Profiles.SavedRules;

internal static partial class SavedRuleBinder
{
    private static (IcLayout Layout, ImmutableHashSet<string> Preserved) SharedRuleIntegrity(
        IcRuleCatalog catalog, IcFacts ic, string icId, string? baseId, IcLayout layout,
        SavedRuleScope scope, List<SavedRuleDiagnostic> diagnostics)
    {
        if (baseId is null || !catalog.Rules.TryGetValue(baseId, out IcRule? rule) || rule.Integrity.IsEmpty)
        {
            return (layout, []);
        }

        IcRuleBinding[] bindings = [.. ic.Bindings.Values.Where(candidate => candidate.RuleId == baseId &&
            candidate.IcRefs.Contains(icId, StringComparer.Ordinal) && rule.IcRefs.Contains(icId, StringComparer.Ordinal) &&
            candidate.Plans.Any(candidateLink => candidateLink.LayoutId == layout.Id))];
        if (bindings is not [IcRuleBinding binding])
        {
            diagnostics.Add(new SavedRuleDiagnostic(SavedRuleDiagnosticCode.MissingRule, baseId, layout.Mark, scope));
            return (layout, []);
        }

        IcPlanBinding link = binding.Plans.First(item => item.LayoutId == layout.Id);
        try
        {
            IcLayout effective = IcRuleBinder.IntegrityLayout(layout, link, rule, ic);
            return (effective, rule.Integrity.Select(static item => item.Id).ToImmutableHashSet(StringComparer.Ordinal));
        }
        catch (IcBindingException error)
        {
            diagnostics.Add(SavedRuleDiagnostic.FromIc(error.Error, scope));
            return (layout, []);
        }
    }
}
