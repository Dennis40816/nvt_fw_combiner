// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exhausts all declared source-envelope layouts, independent of handpicked examples.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Gets every envelope layout and every A, B or Both bank selection.</summary>
    public static TheoryData<string, string, string, string> SourceEnvelopeLayouts()
    {
        TheoryData<string, string, string, string> rows = [];
        foreach ((string routeId, string binding, string layout, string banks) in SourceEnvelopeCases())
        {
            rows.Add(routeId, binding, layout, banks);
        }
        Assert.Equal(21, rows.Count);
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group01
    {
        /// <summary>The first byte over each layout capacity compares against its product owner.</summary>
        [Theory]
        [MemberData(nameof(SourceEnvelopeLayouts), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void EverySourceEnvelopeOverCapacityMatchesProduct(string routeId, string binding, string layout, string banks)
        {
            (IcRuleInventoryRoute route, IcRuleSelection rule, IcRuleCatalog catalog) = Comparison.SelectCascade(routeId, binding,
                banks: banks == "none" ? null : banks);
            Assert.Equal(layout, rule.Layout.Id);
            int length = checked((int)rule.Layout.Size.Length!.Value + 1);

            Comparison.AssertOverCapacityEnvelope(catalog, route, rule, length);
        }
    }

    private static (string RouteId, string Binding, string Layout, string Banks)[] SourceEnvelopeCases()
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        List<(string RouteId, string Binding, string Layout, string Banks)> rows = [];
        HashSet<string> states = new(StringComparer.Ordinal);
        HashSet<string> layouts = new(StringComparer.Ordinal);
        foreach (IcRuleInventoryRoute route in IcRuleRouteComparisonFixture.LoadRoutes())
        {
            foreach (IcRuleInventorySelection seed in route.Selections)
            {
                string[] choices = route.Workflow.Contains("AB Replace", StringComparison.Ordinal) ? ["a", "b", "both"] : ["none"];
                foreach (string banks in choices)
                {
                    System.Collections.Immutable.ImmutableDictionary<string, IcFactValue> facts = banks == "none"
                        ? seed.Facts : seed.Facts.SetItem("setting.banks", IcFactValue.String(banks));
                    IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
                        catalog, route.IcId, seed.Binding, facts)).Value;
                    string key = rule.Ic.SourcePath + "|" + rule.Layout.Id;
                    if (rule.Layout.SourceEnvelope is not null && states.Add(key + "|" + banks))
                    {
                        _ = layouts.Add(key);
                        rows.Add((route.RouteId, seed.Binding, rule.Layout.Id, banks));
                    }
                }
            }
        }
        string[] declared = [.. catalog.Ics.Values.SelectMany(static ic => ic.Layouts.Values
            .Where(static layout => layout.SourceEnvelope is not null).Select(layout => ic.SourcePath + "|" + layout.Id)).Order(StringComparer.Ordinal)];
        Assert.Equal(17, layouts.Count);
        Assert.Equal(declared, layouts.Order(StringComparer.Ordinal));
        return [.. rows];
    }

    private void AssertOverCapacityEnvelope(IcRuleCatalog catalog, IcRuleInventoryRoute route, IcRuleSelection rule, int length)
    {
        if (route.Workflow.StartsWith("standard-merge", StringComparison.Ordinal))
        {
            CompareStandardEnvelope(route.IcId, length, rule.Layout.Id);
            return;
        }
        if (route.Workflow.StartsWith("ab-merge", StringComparison.Ordinal))
        {
            NvtFwCombiner.Domain.Composition.CompiledComposition product = CompileSelectedAb(RouteIdentity(route.RouteId), rule, length);
            IcRuleRouteComparisonResult comparison = CompareCompiled(product, rule, IcRuleCompiler.Compile(catalog, rule, AbEnvelopeRequest(catalog, rule, length)));
            Assert.True(comparison.Compared && comparison.Status == "PASS", $"{route.RouteId} | {rule.Binding.Id} | {rule.Layout.Id} | {comparison.Detail}");
            return;
        }
        rule = rule with { Facts = rule.Facts.SetItem("reference-base.length", IcFactValue.Integer(length)) };
        IcRuleRouteComparisonResult result = rule.Layout.Banks.IsEmpty
            ? CompareCtrlRam(catalog, RouteIdentity(route.RouteId), route, rule)
            : CompareBankReplace(catalog, RouteIdentity(route.RouteId), rule, extraLength: 1);
        Assert.True(result.Compared && result.Status == "PASS", $"{route.RouteId} | {rule.Binding.Id} | {rule.Layout.Id} | {result.Detail}");
    }
}
