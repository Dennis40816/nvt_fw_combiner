// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

internal static partial class IcRuleRouteComparisonFixture
{
    internal static string SelectionKey(IcRuleInventoryRoute route, IcRuleInventorySelection selection)
    {
        string key = string.Join("|", route.RouteId, selection.Binding, selection.Layout, selection.Plan);
        key += route.Workflow.StartsWith("ab-merge", StringComparison.Ordinal) && selection.Facts.ContainsKey("ldc-input")
            ? "|with=ldc-input" : string.Empty;
        const string optionalInput = "dp-ab-input";
        if (!selection.Facts.ContainsKey(optionalInput) && route.Selections.Any(other =>
            other.Binding == selection.Binding && other.Layout == selection.Layout && other.Plan == selection.Plan &&
            other.Facts.ContainsKey(optionalInput)))
        {
            return key + "|without=" + optionalInput;
        }
        // B-only rows share their layout and plan with the original both-bank rows. Preserve every legacy key.
        return selection.Facts.TryGetValue("setting.banks", out IcFactValue? banks) && banks.Text == "b"
            ? key + "|setting.banks=b" : key;
    }

    internal static bool MatchesSelection(IcCatalogSelectionDeclaration declaration,
        string bindingId, string layoutId, string planId, ImmutableDictionary<string, IcFactValue> facts)
    {
        return declaration.BindingId == bindingId && declaration.LayoutId == layoutId && declaration.PlanId == planId &&
            declaration.Facts.ContainsKey("dp-ab-input") == facts.ContainsKey("dp-ab-input") &&
            (declaration.Facts.ContainsKey("ldc-input") == facts.ContainsKey("ldc-input") ||
             !bindingId.StartsWith("nt51951-ab-merge@", StringComparison.Ordinal)) &&
            declaration.Facts.All(pair => facts.TryGetValue(pair.Key, out IcFactValue? value) && pair.Value == value);
    }
}
