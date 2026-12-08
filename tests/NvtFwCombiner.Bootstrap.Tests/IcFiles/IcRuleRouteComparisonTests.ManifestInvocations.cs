// Copyright (c) 2026 MSP/FW3. All rights reserved.

using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Requires complete AB plan equality with independently resolved manifest commands.</summary>
public sealed partial class IcRuleRouteComparisonTests
{
    /// <summary>Gets all six partial-family Merge selections from the canonical route inventory.</summary>
    public static TheoryData<string, string> PartialAbMergeRows()
    {
        TheoryData<string, string> rows = [];
        foreach (IcRuleInventoryRoute route in ManifestRoutes().Where(static route =>
            route.Workflow.StartsWith("ab-merge", StringComparison.Ordinal)))
        {
            foreach (IcRuleInventorySelection selection in route.Selections.Where(static selection =>
                selection.Facts.ContainsKey("dp-ab-input") && !selection.Facts.ContainsKey("ldc-input")))
            {
                rows.Add(route.RouteId, selection.Binding);
            }
        }

        Assert.Equal(6, rows.Count);
        return rows;
    }

    /// <summary>Gets each partial-family Replace route with A, B and Both selected.</summary>
    public static TheoryData<string, string, string> PartialAbReplaceRows()
    {
        TheoryData<string, string, string> rows = [];
        string[] banks = ["a", "b", "both"];
        foreach (IcRuleInventoryRoute route in ManifestRoutes().Where(static route =>
            route.Workflow.Contains("AB Replace", StringComparison.Ordinal)))
        {
            string binding = Assert.Single(route.Selections.Select(static row => row.Binding).Distinct(StringComparer.Ordinal));
            foreach (string bank in banks)
            {
                rows.Add(route.RouteId, binding, bank);
            }
        }

        Assert.Equal(12, rows.Count);
        return rows;
    }

    /// <summary>Runs a duration-balanced comparison group in its own xUnit collection.</summary>
    public sealed partial class Group05
    {
        /// <summary>Compares initializations, spaces, ordered operations, scalars, processor contracts and naming.</summary>
        [Theory]
        [MemberData(nameof(PartialAbMergeRows), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void PartialAbMergeEqualsProductPlan(string routeId, string binding)
        {
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            (IcRuleInventoryRoute route, IcRuleInventorySelection inventory) = ManifestRow(routeId, binding);
            IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
                IcRuleSelector.Select(catalog, route.IcId, binding, inventory.Facts)).Value;

            IcRuleRouteComparisonResult result = Comparison.CompareAbMerge(catalog, Comparison.RouteIdentity(routeId), rule);

            Assert.True(result.Compared && result.Status == "PASS", result.Detail);
        }

        /// <summary>Compares the full captured-reference plan for every bank selection without executing a tool.</summary>
        [Theory]
        [MemberData(nameof(PartialAbReplaceRows), MemberType = typeof(IcRuleRouteComparisonTests))]
        public void PartialAbReplaceEqualsProductPlan(string routeId, string binding, string banks)
        {
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            (IcRuleInventoryRoute route, IcRuleInventorySelection inventory) = ManifestRow(routeId, binding);
            IcRuleSelection rule = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
                catalog, route.IcId, binding, inventory.Facts.SetItem("setting.banks", IcFactValue.String(banks)))).Value;

            IcRuleRouteComparisonResult result = Comparison.CompareBankReplace(catalog, Comparison.RouteIdentity(routeId), rule);

            // No direct AB Replace Golden exists for these four routes. Complete
            // plan equality and synthetic preservation tests do not certify bytes.
            Assert.True(result.Compared && result.Status == "PASS", result.Detail);
        }

        /// <summary>An unknown command has no closed-catalog resolution and yields the exact typed reason.</summary>
        [Fact]
        public void UnknownManifestInvocationFailsResolution()
        {
            IcRuleCatalog catalog = Comparison.Products.Catalog;
            IcRuleInventoryRoute route = ManifestRoutes().First(static row => row.Workflow.StartsWith("ab-merge", StringComparison.Ordinal));
            IcRuleInventorySelection inventory = route.Selections[0];
            IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
                IcRuleSelector.Select(catalog, route.IcId, inventory.Binding, inventory.Facts)).Value;
            IcStep step = Assert.Single(selection.Plan.Steps, static step => step.Kind == IcStepKind.Integrity);
            IcExternalInvocation declaration = Assert.IsType<IcExternalInvocation>(catalog.Invocations[step.Run!]);

            IcBindingException error = Assert.Throws<IcBindingException>(() =>
                IcRuleRouteComparisonFixture.ResolveManifestProcessor(declaration with { InvocationId = "unknown-invocation" }));

            Assert.Equal(IcFileErrorCode.DanglingReference, error.Error.Code);
            Assert.Equal("manifest.invocation", error.Error.Subject);
        }
    }

    private static IcRuleInventoryRoute[] ManifestRoutes()
    {
        return [.. IcRuleRouteComparisonFixture.LoadRoutes().Where(static route => route.IcId is "NT51950" or "NT51951")];
    }

    private static (IcRuleInventoryRoute Route, IcRuleInventorySelection Selection) ManifestRow(string routeId, string binding)
    {
        IcRuleInventoryRoute route = Assert.Single(ManifestRoutes(), row => row.RouteId == routeId);
        return (route, SeedSelection(route, binding));
    }

    // A bank route declares one selection per bank choice. The "both" selection is the seed whose facts a caller overrides.
    private static IcRuleInventorySelection SeedSelection(IcRuleInventoryRoute route, string binding)
    {
        return Assert.Single(route.Selections, row => row.Binding == binding &&
            (!route.Workflow.StartsWith("ab-merge", StringComparison.Ordinal) ||
             (row.Facts.ContainsKey("dp-ab-input") && !row.Facts.ContainsKey("ldc-input"))) &&
            (!row.Facts.TryGetValue("setting.banks", out IcFactValue? banks) || banks.Text == "both"));
    }
}
