// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Globalization;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks IC-sourced comparison cases against the independent JSON inventory in both directions.</summary>
public sealed partial class IcRuleRouteInventoryTests
{
    /// <summary>Every published route, selection identity and typed fact must match independent evidence.</summary>
    [Fact]
    public void PublishedRoutesRetainExactIndependentInventoryIdentityAndFacts()
    {
        ImmutableArray<IcRuleInventoryRoute> expected = IcRuleRouteComparisonFixture.LoadIndependentRoutes();
        ImmutableArray<IcRuleInventoryRoute> actual = IcRuleRouteComparisonFixture.LoadRoutes();

        ImmutableArray<PlanDifference> differences = NeutralPlanComparison.CompareContractValues(
            InventoryValues(expected), InventoryValues(actual));

        Assert.True(differences.IsEmpty, string.Join(Environment.NewLine, differences));
    }

    /// <summary>Added, removed, renamed and changed declarations cannot define their own expectation.</summary>
    [Theory]
    [InlineData("added-route")]
    [InlineData("removed-route")]
    [InlineData("added-selection")]
    [InlineData("removed-selection")]
    [InlineData("identity")]
    [InlineData("fact-value")]
    [InlineData("fact-kind")]
    [InlineData("added-fact")]
    [InlineData("removed-fact")]
    public void IndependentInventoryComparisonDetectsDeclarationDrift(string change)
    {
        ArgumentNullException.ThrowIfNull(change);
        ImmutableArray<IcRuleInventoryRoute> expected = IcRuleRouteComparisonFixture.LoadIndependentRoutes();
        IcRuleInventoryRoute route = expected[0];
        IcRuleInventorySelection selection = route.Selections[0];
        ImmutableArray<IcRuleInventoryRoute> changed = change switch
        {
            "added-route" => expected.Add(route with { RouteId = "unexpected-route" }),
            "removed-route" => expected.RemoveAt(0),
            "added-selection" => expected.SetItem(0, route with
            {
                Selections = route.Selections.Add(selection with { Binding = "unexpected-binding" }),
            }),
            "removed-selection" => expected.SetItem(0, route with { Selections = route.Selections.RemoveAt(0) }),
            "identity" => expected.SetItem(0, route with
            {
                Selections = route.Selections.SetItem(0, selection with { File = "ic/other.yaml" }),
            }),
            "fact-value" => expected.SetItem(0, route with
            {
                Selections = route.Selections.SetItem(0, selection with
                {
                    Facts = selection.Facts.SetItem("ic-count", IcFactValue.Integer(99)),
                }),
            }),
            "fact-kind" => expected.SetItem(0, route with
            {
                Selections = route.Selections.SetItem(0, selection with
                {
                    Facts = selection.Facts.SetItem("ic-count", IcFactValue.String(selection.Facts["ic-count"].Text)),
                }),
            }),
            "added-fact" => expected.SetItem(0, route with
            {
                Selections = route.Selections.SetItem(0, selection with
                {
                    Facts = selection.Facts.Add("unexpected-fact", IcFactValue.Boolean(true)),
                }),
            }),
            "removed-fact" => expected.SetItem(0, route with
            {
                Selections = route.Selections.SetItem(0, selection with { Facts = selection.Facts.Remove("ic-count") }),
            }),
            _ => throw new ArgumentOutOfRangeException(nameof(change)),
        };

        ImmutableArray<PlanDifference> differences = NeutralPlanComparison.CompareContractValues(
            InventoryValues(expected), InventoryValues(changed));

        Assert.NotEmpty(differences);
    }

    private static List<NeutralValue> InventoryValues(ImmutableArray<IcRuleInventoryRoute> routes)
    {
        List<NeutralValue> values =
        [
            new("Routes.Count", routes.Length.ToString(CultureInfo.InvariantCulture)),
            new("Selections.Count", routes.Sum(static route => route.Selections.Length).ToString(CultureInfo.InvariantCulture)),
        ];
        foreach (IcRuleInventoryRoute route in routes)
        {
            string path = $"Routes[{route.RouteId}]";
            values.Add(new NeutralValue(path + ".IcId", route.IcId));
            values.Add(new NeutralValue(path + ".Workflow", route.Workflow));
            values.Add(new NeutralValue(path + ".Selections.Count", route.Selections.Length.ToString(CultureInfo.InvariantCulture)));
            foreach (IcRuleInventorySelection selection in route.Selections)
            {
                string selectionPath = $"{path}.Selections[{IcRuleRouteComparisonFixture.SelectionKey(route, selection)}]";
                values.Add(new NeutralValue(selectionPath + ".File", selection.File));
                values.Add(new NeutralValue(selectionPath + ".Binding", selection.Binding));
                values.Add(new NeutralValue(selectionPath + ".Layout", selection.Layout));
                values.Add(new NeutralValue(selectionPath + ".Plan", selection.Plan));
                values.Add(new NeutralValue(selectionPath + ".Facts.Count", selection.Facts.Count.ToString(CultureInfo.InvariantCulture)));
                foreach ((string key, IcFactValue fact) in selection.Facts)
                {
                    values.Add(new NeutralValue($"{selectionPath}.Facts[{key}].Kind", fact.Kind.ToString()));
                    values.Add(new NeutralValue($"{selectionPath}.Facts[{key}].Text", fact.Text));
                }
            }
        }

        return values;
    }
}
