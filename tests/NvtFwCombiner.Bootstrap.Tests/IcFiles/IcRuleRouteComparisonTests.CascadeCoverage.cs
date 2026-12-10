// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises full product-selected sources and all supported Perfect cascade counts.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Gets every nonbank cascade selection, using live runtime bindings.</summary>
    public static TheoryData<string, string> FullCascadeSelections()
    {
        TheoryData<string, string> rows = [];
        foreach (IcRuleInventoryRoute route in IcRuleRouteComparisonFixture.LoadRoutes().Where(static route =>
            route.Workflow.StartsWith("ctrlram-replace", StringComparison.Ordinal) && !route.Workflow.Contains("AB Replace", StringComparison.Ordinal)))
        {
            foreach (IcRuleInventorySelection selection in route.Selections.Where(static selection =>
                selection.Facts.TryGetValue("ic-count", out IcFactValue? count) && IcRuleSelector.ParseInteger(count) > 1))
            {
                rows.Add(route.RouteId, selection.Binding);
            }
        }
        Assert.NotEmpty(rows);
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {
        /// <summary>Both compilers receive every block and the selected DiffDLM source.</summary>
        [Theory]
        [MemberData(nameof(FullCascadeSelections), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void CascadeFullSourcesMatchIndependentProduct(string routeId, string binding)
        {
            (IcRuleInventoryRoute route, IcRuleSelection rule, IcRuleCatalog catalog) = Comparison.SelectCascade(routeId, binding);

            IcRuleRouteComparisonResult comparison = Comparison.CompareCtrlRam(catalog, Comparison.RouteIdentity(routeId), route, rule, fullSources: true);

            Assert.True(comparison.Compared && comparison.Status == "PASS", $"{routeId} | {binding} | full sources | {comparison.Detail}");
        }
    }

    /// <summary>Gets counts three through eight for every Perfect CtrlRAM cascade route.</summary>
    public static TheoryData<string, string, int> PerfectCtrlRamCounts()
    {
        TheoryData<string, string, int> rows = [];
        foreach (IcRuleInventoryRoute route in PerfectCascadeRoutes(false))
        {
            foreach (IcRuleInventorySelection selection in route.Selections)
            {
                for (int count = 3; count <= 8; count++)
                {
                    rows.Add(route.RouteId, selection.Binding, count);
                }
            }
        }
        Assert.Equal(18, rows.Count);
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {
        /// <summary>Full source mappings and validation ranges remain equal at each active record count.</summary>
        [Theory]
        [MemberData(nameof(PerfectCtrlRamCounts), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void PerfectCtrlRamCountMatchesProduct(string routeId, string binding, int count)
        {
            (IcRuleInventoryRoute route, IcRuleSelection rule, IcRuleCatalog catalog) = Comparison.SelectCascade(routeId, binding, count);

            IcRuleRouteComparisonResult comparison = Comparison.CompareCtrlRam(catalog, Comparison.RouteIdentity(routeId), route, rule, fullSources: true);

            Assert.True(comparison.Compared && comparison.Status == "PASS", $"{routeId} | {binding} | count={count} | {comparison.Detail}");
        }
    }

    /// <summary>Gets A, B and Both for counts three through eight on every Perfect AB Replace route.</summary>
    public static TheoryData<string, string, int, string> PerfectBankCounts()
    {
        TheoryData<string, string, int, string> rows = [];
        string[] banks = ["a", "b", "both"];
        foreach (IcRuleInventoryRoute route in PerfectCascadeRoutes(true))
        {
            foreach (IcRuleInventorySelection selection in route.Selections)
            {
                for (int count = 3; count <= 8; count++)
                {
                    foreach (string bank in banks)
                    {
                        rows.Add(route.RouteId, selection.Binding, count, bank);
                    }
                }
            }
        }
        Assert.Equal(54, rows.Count);
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {
        /// <summary>Each selected bank retains its independent local plan and validation obligations.</summary>
        [Theory]
        [MemberData(nameof(PerfectBankCounts), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void PerfectBankCountMatchesProduct(string routeId, string binding, int count, string banks)
        {
            (IcRuleInventoryRoute _, IcRuleSelection rule, IcRuleCatalog catalog) = Comparison.SelectCascade(routeId, binding, count, banks);

            IcRuleRouteComparisonResult comparison = Comparison.CompareBankReplace(catalog, Comparison.RouteIdentity(routeId), rule);

            Assert.True(comparison.Compared && comparison.Status == "PASS", $"{routeId} | {binding} | count={count} | banks={banks} | {comparison.Detail}");
        }
    }

    /// <summary>Gets length-plus-one and longer sources on all seven dynamic DiffDLM selections.</summary>
    public static TheoryData<string, string, int> LongerDiffDlmSelections()
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        TheoryData<string, string, int> rows = [];
        int[] extras = [1, 0x1000];
        foreach (IcRuleInventoryRoute route in IcRuleRouteComparisonFixture.LoadRoutes().Where(static route =>
            route.Workflow.StartsWith("ctrlram-replace", StringComparison.Ordinal) && !route.Workflow.Contains("AB Replace", StringComparison.Ordinal)))
        {
            foreach (IcRuleInventorySelection selection in route.Selections.Where(selection =>
                !catalog.Ics[selection.File].Layouts[selection.Layout].SourceChecks.IsEmpty))
            {
                foreach (int extra in extras)
                {
                    rows.Add(route.RouteId, selection.Binding, extra);
                }
            }
        }
        Assert.Equal(14, rows.Count);
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group08
    {
        /// <summary>Full DiffDLM blocks accept longer supplied sources without changing active ranges.</summary>
        [Theory]
        [MemberData(nameof(LongerDiffDlmSelections), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void LongerDiffDlmSourceMatchesProduct(string routeId, string binding, int extraLength)
        {
            (IcRuleInventoryRoute route, IcRuleSelection rule, IcRuleCatalog catalog) = Comparison.SelectCascade(routeId, binding);

            IcRuleRouteComparisonResult comparison = Comparison.CompareCtrlRam(catalog, Comparison.RouteIdentity(routeId), route, rule,
                fullSources: true, extraSourceLength: extraLength);

            Assert.True(comparison.Compared && comparison.Status == "PASS", $"{routeId} | {binding} | source+{extraLength} | {comparison.Detail}");
        }
    }

    private static IcRuleInventoryRoute[] PerfectCascadeRoutes(bool banks)
    {
        return [.. IcRuleRouteComparisonFixture.LoadRoutes().Where(route =>
            (route.IcId is "NT51919" or "NT51929" or "NT51932") &&
            route.Workflow.StartsWith("ctrlram-replace", StringComparison.Ordinal) &&
            route.Workflow.Contains("AB Replace", StringComparison.Ordinal) == banks &&
            route.Selections.Any(static selection => selection.Facts.TryGetValue("ic-count", out IcFactValue? count) && IcRuleSelector.ParseInteger(count) == 2))];
    }

    private (IcRuleInventoryRoute Route, IcRuleSelection Rule, IcRuleCatalog Catalog) SelectCascade(
        string routeId, string binding, int? count = null, string? banks = null)
    {
        IcRuleInventoryRoute route = Assert.Single(IcRuleRouteComparisonFixture.LoadRoutes(), route => route.RouteId == routeId);
        IcRuleInventorySelection seed = SeedSelection(route, binding);
        IcRuleCatalog catalog = products.Catalog;
        System.Collections.Immutable.ImmutableDictionary<string, IcFactValue> facts = seed.Facts;
        facts = count is { } selectedCount ? facts.SetItem("ic-count", IcFactValue.Integer(selectedCount)) : facts;
        facts = banks is not null ? facts.SetItem("setting.banks", IcFactValue.String(banks)) : facts;
        IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(catalog, route.IcId, binding, facts)).Value;
        return (route, rule, catalog);
    }
}
